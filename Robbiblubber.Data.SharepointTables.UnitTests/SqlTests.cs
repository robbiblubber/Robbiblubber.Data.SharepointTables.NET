namespace Robbiblubber.Data.SharepointTables.UnitTests;

using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests the SQL lexer, parser and evaluator.</summary>
[TestFixture]
public class SqlTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Evaluates a condition on a row.</summary>
	/// <param name="condition">Condition.</param>
	/// <param name="row">Column values.</param>
	/// <returns>Returns the result.</returns>
	private static bool? _Test(string condition, Dictionary<string, object?> row)
	{
		_SqlSelect s = (_SqlSelect) _SqlParser.Parse("SELECT * FROM t WHERE " + condition);
		return _SqlEvaluator.Test(s.Where!, m => _SqlEvaluator.Normalize(row[m.Name]), new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["p"] = 5m });
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tokens: quotes, comments, numbers, parameters and symbols.</summary>
	[Test]
	public void Lexer_Tokens()
	{
		List<_SqlToken> t = _SqlLexer.Tokenize("SELECT [a b], \"c\"\"d\", `e` -- comment\n FROM t /* x */ WHERE x >= 1.5e3 AND y != 'it''s' AND z = @p1");
		Assert.That(t.Select(m => m.Kind.ToString() + ":" + m.Text), Is.EqualTo(new[]
		{
			"WORD:SELECT", "QUOTED:a b", "SYMBOL:,", "QUOTED:c\"d", "SYMBOL:,", "QUOTED:e", "WORD:FROM", "WORD:t", "WORD:WHERE", "WORD:x", "SYMBOL:>=",
			"NUMBER:1.5e3", "WORD:AND", "WORD:y", "SYMBOL:!=", "STRING:it's", "WORD:AND", "WORD:z", "SYMBOL:=", "PARAMETER:p1", "END:"
		}));
		Assert.That(t[1].Position, Is.EqualTo(7));
	}


	/// <summary>A complete statement is parsed.</summary>
	[Test]
	public void Parse_Select()
	{
		_SqlSelect s = (_SqlSelect) _SqlParser.Parse("select top 5 a, b as x, t.c y, * from site.[My List] t where a = 1 order by 2 desc, a asc offset @o;");

		Assert.That(s.Items.Select(m => (m.Column?.Name, m.Alias)), Is.EqualTo(new (string?, string?)[] { ("a", null), ("b", "x"), ("c", "y"), (null, null) }));
		Assert.That(s.Items[2].Column!.Qualifier, Is.EqualTo("t"));
		Assert.That(s.Table, Is.EqualTo("My List"));
		Assert.That(s.Alias, Is.EqualTo("t"));
		Assert.That(s.Where, Is.TypeOf<_SqlExpression._Binary>());
		Assert.That(s.OrderBy.Select(m => (m.Column?.Name, m.Ordinal, m.Descending)), Is.EqualTo(new (string?, int, bool)[] { (null, 2, true), ("a", 0, false) }));
		Assert.That(((_SqlExpression._Literal) s.Limit!).Value, Is.EqualTo(5m));
		Assert.That(((_SqlExpression._Parameter) s.Offset!).Name, Is.EqualTo("o"));
	}


	/// <summary>Operator precedence: NOT before AND before OR; predicates.</summary>
	[Test]
	public void Parse_Precedence()
	{
		_SqlSelect s = (_SqlSelect) _SqlParser.Parse("SELECT * FROM t WHERE NOT a = 1 OR b IS NOT NULL AND c NOT IN (1, 2) AND d BETWEEN 1 AND 3 AND e NOT LIKE 'x%'");

		_SqlExpression._Binary or = (_SqlExpression._Binary) s.Where!;
		Assert.That(or.Operator, Is.EqualTo("OR"));
		Assert.That(or.Left, Is.TypeOf<_SqlExpression._Not>());

		List<_SqlExpression> and = _GraphFilter.Conjuncts(or.Right).ToList();
		Assert.That(and.Cast<_SqlExpression._Predicate>().Select(m => (m.Kind, m.Negated, m.Arguments.Count)),
					Is.EqualTo(new[] { ("NULL", true, 0), ("IN", true, 2), ("BETWEEN", false, 2), ("LIKE", true, 1) }));
	}


	/// <summary>Invalid and unsupported statements.</summary>
	[TestCase("", 0)]
	[TestCase("SELECT a FROM", 13)]
	[TestCase("SELECT COUNT(*) FROM t", 7)]
	[TestCase("SELECT a + 1 FROM t", 7)]
	[TestCase("SELECT DISTINCT a FROM t", 7)]
	[TestCase("SELECT a FROM t JOIN u ON a = b", 16)]
	[TestCase("SELECT a FROM t, u", 15)]
	[TestCase("SELECT a FROM t GROUP BY a", 16)]
	[TestCase("SELECT a FROM t WHERE a = 'x", 26)]
	[TestCase("SELECT a FROM t WHERE a NOT = 1", 28)]
	[TestCase("SELECT TOP 1 a FROM t LIMIT 2", 22)]
	[TestCase("SELECT a FROM t ORDER BY 0", 25)]
	[TestCase("SELECT a FROM t x y", 18)]
	[TestCase("TRUNCATE TABLE t", 0)]
	[TestCase("DROP TABLE", 10)]
	[TestCase("CREATE TABLE t ()", 16)]
	[TestCase("CREATE TABLE t (a TEXT) x", 24)]
	[TestCase("ALTER TABLE t ADD", 17)]
	[TestCase("ALTER TABLE t ALTER COLUMN a SET", 32)]
	[TestCase("SELECT a FROM t WHERE a = #", 26)]
	public void Parse_Errors(string sql, int position)
	{
		SharepointException ex = Assert.Throws<SharepointException>(() => _SqlParser.Parse(sql))!;
		Assert.That(ex.Code, Is.EqualTo("syntaxError"));
		Assert.That(ex.Position, Is.EqualTo(position), ex.Message);
	}


	/// <summary>Definitions are parsed into their parts.</summary>
	[Test]
	public void Parse_Ddl()
	{
		_SqlDdl._CreateTable c = (_SqlDdl._CreateTable) _SqlParser.Parse("CREATE TABLE IF NOT EXISTS site.[My List] (a VARCHAR(50) NOT NULL UNIQUE DISPLAY 'A', " +
																		"b MULTI_LOOKUP(Other.Name), c DOUBLE PRECISION DEFAULT @d) DESCRIPTION 'x'");
		Assert.That(c.IfNotExists, Is.True);
		Assert.That(c.Table, Is.EqualTo("My List"));
		Assert.That(c.Description, Is.EqualTo("x"));
		Assert.That(c.Columns.Select(m => (m.Name, m.Type)), Is.EqualTo(new[] { ("a", SharepointColumnType.TEXT), ("b", SharepointColumnType.MULTI_LOOKUP), ("c", SharepointColumnType.NUMBER) }));
		Assert.That((c.Columns[0].MaxLength, c.Columns[0].Required, c.Columns[0].Unique, c.Columns[0].DisplayName), Is.EqualTo(((int?) 50, (bool?) true, (bool?) true, "A")));
		Assert.That((c.Columns[1].LookupList, c.Columns[1].LookupColumn), Is.EqualTo(("Other", "Name")));
		Assert.That(c.Columns[2].Default, Is.InstanceOf<_SqlExpression._Parameter>());

		_SqlDdl._AlterTable a = (_SqlDdl._AlterTable) _SqlParser.Parse("ALTER TABLE t ALTER COLUMN x DROP NOT NULL, DROP DEFAULT, SET INDEXED");
		Assert.That((a.Action, a.Column!.Name, a.Definition!.Required, a.DropDefault, a.Definition.Indexed),
					Is.EqualTo((_SqlDdl._Action.ALTER_COLUMN, "x", (bool?) false, true, (bool?) true)));

		_SqlDdl._DropTable d = (_SqlDdl._DropTable) _SqlParser.Parse("DROP TABLE IF EXISTS t");
		Assert.That((d.Table, d.IfExists), Is.EqualTo(("t", true)));
	}


	/// <summary><c>INSERT</c> with several rows.</summary>
	[Test]
	public void Parse_Insert()
	{
		_SqlChange s = (_SqlChange) _SqlParser.Parse("INSERT INTO site.[My List] (a, \"b c\") VALUES (1, 'x'), (@p, NULL);");

		Assert.That(s.Kind, Is.EqualTo(_SqlChange._Kind.INSERT));
		Assert.That(s.Table, Is.EqualTo("My List"));
		Assert.That(s.Columns.Select(m => m.Name), Is.EqualTo(new[] { "a", "b c" }));
		Assert.That(s.Rows, Has.Count.EqualTo(2));
		Assert.That(((_SqlExpression._Literal) s.Rows[0][1]).Value, Is.EqualTo("x"));
		Assert.That(((_SqlExpression._Parameter) s.Rows[1][0]).Name, Is.EqualTo("p"));
		Assert.That(((_SqlExpression._Literal) s.Rows[1][1]).Value, Is.Null);
	}


	/// <summary><c>UPDATE</c> with alias and condition, <c>DELETE</c> with and without <c>FROM</c>.</summary>
	[Test]
	public void Parse_UpdateDelete()
	{
		_SqlChange u = (_SqlChange) _SqlParser.Parse("update Tasks t set Title = 'x', t.Amount = -1.5 where ID = @id");
		Assert.That(u.Kind, Is.EqualTo(_SqlChange._Kind.UPDATE));
		Assert.That(u.Alias, Is.EqualTo("t"));
		Assert.That(u.Columns.Select(m => m.Name), Is.EqualTo(new[] { "Title", "Amount" }));
		Assert.That(((_SqlExpression._Literal) u.Rows[0][1]).Value, Is.EqualTo(-1.5m));
		Assert.That(u.Where, Is.TypeOf<_SqlExpression._Binary>());

		_SqlChange d = (_SqlChange) _SqlParser.Parse("DELETE FROM Tasks WHERE Done");
		Assert.That(d.Kind, Is.EqualTo(_SqlChange._Kind.DELETE));
		Assert.That(d.Where, Is.TypeOf<_SqlExpression._Column>());

		_SqlChange all = (_SqlChange) _SqlParser.Parse("DELETE Tasks");
		Assert.That(all.Table, Is.EqualTo("Tasks"));
		Assert.That(all.Where, Is.Null);
	}


	/// <summary>Invalid changes.</summary>
	[TestCase("INSERT INTO t VALUES (1)", 14)]
	[TestCase("INSERT INTO t (a, b) VALUES (1)", 28)]
	[TestCase("INSERT INTO t (a) VALUES (b)", 26)]
	[TestCase("INSERT INTO t (a) SELECT a FROM u", 18)]
	[TestCase("INSERT INTO t (a) VALUES (1 + 2)", 28)]
	[TestCase("UPDATE t SET a = b", 17)]
	[TestCase("UPDATE t SET a = 1 FROM u", 19)]
	[TestCase("UPDATE t a = 1", 11)]
	[TestCase("DELETE FROM t WHERE", 19)]
	[TestCase("DELETE FROM t x y", 16)]
	public void Parse_ChangeErrors(string sql, int position)
	{
		SharepointException ex = Assert.Throws<SharepointException>(() => _SqlParser.Parse(sql))!;
		Assert.That(ex.Code, Is.EqualTo("syntaxError"));
		Assert.That(ex.Position, Is.EqualTo(position), ex.Message);
	}


	/// <summary>Comparisons convert text to the type of the other operand; text is compared case-insensitive.</summary>
	[TestCase("abc", "ABC", 0)]
	[TestCase("a", "b", -1)]
	[TestCase(10.0, "9", 1)]
	[TestCase(2, 2.0, 0)]
	[TestCase(true, "yes", 0)]
	[TestCase(true, 0, 1)]
	[TestCase("10", "9", -1)]
	public void Compare(object a, object b, int expected)
	{
		Assert.That(Math.Sign(_SqlEvaluator.Compare(_SqlEvaluator.Normalize(a), _SqlEvaluator.Normalize(b))!.Value), Is.EqualTo(expected));
	}


	/// <summary>Dates are compared with text dates (UTC); NULL is unknown.</summary>
	[Test]
	public void Compare_DatesAndNull()
	{
		DateTime d = new(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc);
		Assert.That(_SqlEvaluator.Compare(d, "2026-03-01T08:00:00Z"), Is.Zero);
		Assert.That(_SqlEvaluator.Compare(d, "2026-03-01"), Is.Positive);
		Assert.That(_SqlEvaluator.Compare(_SqlEvaluator.Normalize(new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.FromHours(1))), d), Is.Zero);
		Assert.That(_SqlEvaluator.Compare(null, 1m), Is.Null);
		Assert.That(_SqlEvaluator.Normalize(DBNull.Value), Is.Null);
	}


	/// <summary>Conditions use three-valued logic.</summary>
	[TestCase("a = 1", null)]
	[TestCase("NOT a = 1", null)]
	[TestCase("a = 1 OR b = 2", true)]
	[TestCase("a = 1 AND b = 2", null)]
	[TestCase("a = 1 AND b = 3", false)]
	[TestCase("a IS NULL", true)]
	[TestCase("b IS NOT NULL", true)]
	[TestCase("b IN (1, a)", null)]
	[TestCase("b IN (1, a, 2)", true)]
	[TestCase("b NOT IN (1, 3)", true)]
	[TestCase("b BETWEEN 1 AND 3", true)]
	[TestCase("b NOT BETWEEN 1 AND 3", false)]
	[TestCase("b BETWEEN 3 AND a", false)]
	[TestCase("c LIKE 'he_lo%'", true)]
	[TestCase("c LIKE 'HELLO'", false)]
	[TestCase("c LIKE '%WORLD'", true)]
	[TestCase("c NOT LIKE 'x%'", true)]
	[TestCase("c LIKE 'a.b'", false)]
	[TestCase("d", true)]
	[TestCase("NOT d", false)]
	[TestCase("b < @p AND b >= -2", true)]
	[TestCase("b <> 2", false)]
	public void Test(string condition, bool? expected)
	{
		Dictionary<string, object?> row = new() { ["a"] = null, ["b"] = 2, ["c"] = "Hello World", ["d"] = true };
		Assert.That(_Test(condition, row), Is.EqualTo(expected));
	}


	/// <summary>Missing parameters throw.</summary>
	[Test]
	public void Test_MissingParameter()
	{
		SharepointException ex = Assert.Throws<SharepointException>(() => _Test("a = @nothing", new Dictionary<string, object?> { ["a"] = 1 }))!;
		Assert.That(ex.Position, Is.EqualTo(26));
	}
}
