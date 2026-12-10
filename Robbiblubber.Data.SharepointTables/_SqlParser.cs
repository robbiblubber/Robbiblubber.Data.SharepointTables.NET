namespace Robbiblubber.Data.SharepointTables;

using System.Globalization;



/// <summary>This class parses the SQL subset of the driver.</summary>
/// <remarks><para>Statements: <c>SELECT [TOP n] * | columns FROM list [[AS] alias] [WHERE …] [ORDER BY …] [LIMIT n [OFFSET m]]</c>,
///          <c>INSERT INTO list (columns) VALUES (values)[, (values) …]</c>, <c>UPDATE list [[AS] alias] SET column = value[, …]
///          [WHERE …]</c> and <c>DELETE FROM list [[AS] alias] [WHERE …]</c>; values are literals and parameters.</para>
///          <para>Definitions: <c>CREATE TABLE [IF NOT EXISTS] list (column type [options][, …]) [DESCRIPTION 'text']</c>,
///          <c>ALTER TABLE list ADD [COLUMN] column type [options]</c>, <c>ALTER TABLE list DROP [COLUMN] [IF EXISTS] column</c>,
///          <c>ALTER TABLE list ALTER [COLUMN] column change[, …]</c> and <c>DROP TABLE [IF EXISTS] list</c>. Types are the column
///          types of the driver (<c>TEXT[(n)]</c>, <c>NOTE</c>, <c>NUMBER</c>, <c>CURRENCY</c>, <c>DATE_TIME</c>, <c>DATE</c>,
///          <c>BOOLEAN</c>, <c>CHOICE('a', …)</c>, <c>MULTI_CHOICE('a', …)</c>, <c>LOOKUP(list[.column])</c>,
///          <c>MULTI_LOOKUP(…)</c>, <c>PERSON</c>, <c>MULTI_PERSON</c>, <c>HYPERLINK</c>, <c>PICTURE</c>) and common SQL types
///          (<c>VARCHAR(n)</c>, <c>INTEGER</c>, <c>DECIMAL</c>, <c>BIT</c>, <c>TIMESTAMP</c>, …); options are <c>[NOT] NULL</c>,
///          <c>DEFAULT value</c>, <c>UNIQUE</c>, <c>INDEXED</c>, <c>DISPLAY 'name'</c> and <c>DESCRIPTION 'text'</c>. Changes are
///          <c>SET|DROP NOT NULL</c>, <c>SET DEFAULT value</c>, <c>DROP DEFAULT</c>, <c>SET|DROP UNIQUE</c>,
///          <c>SET|DROP INDEXED</c>, <c>SET DISPLAY 'name'</c>, <c>SET DESCRIPTION 'text'</c> and
///          <c>SET CHOICES ('a', …)</c>.</para>
///          <para>Conditions: <c>= &lt;&gt; != &lt; &gt; &lt;= &gt;=</c>, <c>AND OR NOT</c>, parentheses, <c>IS [NOT] NULL</c>,
///          <c>[NOT] LIKE</c>, <c>[NOT] IN (…)</c>, <c>[NOT] BETWEEN … AND …</c>; operands are columns, literals and parameters.</para></remarks>
internal sealed class _SqlParser
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved keywords that cannot be unquoted names.</summary>
	private static readonly HashSet<string> _Reserved = new(StringComparer.OrdinalIgnoreCase)
	{
		"SELECT", "FROM", "WHERE", "ORDER", "BY", "GROUP", "HAVING", "LIMIT", "OFFSET", "TOP", "AND", "OR", "NOT", "IS", "NULL", "LIKE", "IN",
		"BETWEEN", "AS", "ASC", "DESC", "JOIN", "INNER", "LEFT", "RIGHT", "CROSS", "ON", "TRUE", "FALSE", "DISTINCT", "INSERT", "UPDATE", "DELETE",
		"INTO", "VALUES", "SET", "UNION"
	};



	/// <summary>Column types by type name, with the type parameters they take: none, a length, choices or a lookup.</summary>
	private static readonly Dictionary<string, (SharepointColumnType Type, bool DateOnly, char Parameters)> _ColumnTypes = new(StringComparer.OrdinalIgnoreCase)
	{
		["TEXT"] = (SharepointColumnType.TEXT, false, 'n'), ["VARCHAR"] = (SharepointColumnType.TEXT, false, 'n'),
		["NVARCHAR"] = (SharepointColumnType.TEXT, false, 'n'), ["CHAR"] = (SharepointColumnType.TEXT, false, 'n'),
		["NCHAR"] = (SharepointColumnType.TEXT, false, 'n'), ["STRING"] = (SharepointColumnType.TEXT, false, 'n'),
		["NOTE"] = (SharepointColumnType.NOTE, false, ' '), ["CLOB"] = (SharepointColumnType.NOTE, false, ' '),
		["MEMO"] = (SharepointColumnType.NOTE, false, ' '), ["NTEXT"] = (SharepointColumnType.NOTE, false, ' '),
		["NUMBER"] = (SharepointColumnType.NUMBER, false, 'p'), ["INT"] = (SharepointColumnType.NUMBER, false, ' '),
		["INTEGER"] = (SharepointColumnType.NUMBER, false, ' '), ["BIGINT"] = (SharepointColumnType.NUMBER, false, ' '),
		["SMALLINT"] = (SharepointColumnType.NUMBER, false, ' '), ["FLOAT"] = (SharepointColumnType.NUMBER, false, 'p'),
		["DOUBLE"] = (SharepointColumnType.NUMBER, false, ' '), ["REAL"] = (SharepointColumnType.NUMBER, false, ' '),
		["DECIMAL"] = (SharepointColumnType.NUMBER, false, 'p'), ["NUMERIC"] = (SharepointColumnType.NUMBER, false, 'p'),
		["CURRENCY"] = (SharepointColumnType.CURRENCY, false, ' '), ["MONEY"] = (SharepointColumnType.CURRENCY, false, ' '),
		["BOOLEAN"] = (SharepointColumnType.BOOLEAN, false, ' '), ["BOOL"] = (SharepointColumnType.BOOLEAN, false, ' '),
		["BIT"] = (SharepointColumnType.BOOLEAN, false, ' '), ["DATE_TIME"] = (SharepointColumnType.DATE_TIME, false, ' '),
		["DATETIME"] = (SharepointColumnType.DATE_TIME, false, ' '), ["TIMESTAMP"] = (SharepointColumnType.DATE_TIME, false, ' '),
		["DATE"] = (SharepointColumnType.DATE_TIME, true, ' '), ["CHOICE"] = (SharepointColumnType.CHOICE, false, 'c'),
		["MULTI_CHOICE"] = (SharepointColumnType.MULTI_CHOICE, false, 'c'), ["LOOKUP"] = (SharepointColumnType.LOOKUP, false, 'l'),
		["MULTI_LOOKUP"] = (SharepointColumnType.MULTI_LOOKUP, false, 'l'), ["PERSON"] = (SharepointColumnType.PERSON, false, ' '),
		["MULTI_PERSON"] = (SharepointColumnType.MULTI_PERSON, false, ' '), ["HYPERLINK"] = (SharepointColumnType.HYPERLINK, false, ' '),
		["URL"] = (SharepointColumnType.HYPERLINK, false, ' '), ["PICTURE"] = (SharepointColumnType.PICTURE, false, ' ')
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tokens.</summary>
	private readonly List<_SqlToken> _Tokens;

	/// <summary>Current position in the tokens.</summary>
	private int _Index;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Statement.</param>
	private _SqlParser(string text)
	{
		_Tokens = _SqlLexer.Tokenize(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current token.</summary>
	private _SqlToken _Current
	{
		get { return _Tokens[_Index]; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parses a statement.</summary>
	/// <param name="text">Statement.</param>
	/// <returns>Returns the parsed statement.</returns>
	/// <exception cref="SharepointException">Thrown when the statement is invalid.</exception>
	internal static _SqlStatement Parse(string text)
	{
		_SqlParser p = new(text);
		_SqlToken first = p._Current;

		if(first.Kind == _SqlToken._Kind.END) { throw _SqlLexer._Error("The statement is empty.", 0); }

		_SqlStatement rval;
		if(first.Is("SELECT")) { rval = p._Select(); }
		else if(first.Is("INSERT")) { rval = p._Insert(); }
		else if(first.Is("UPDATE")) { rval = p._Update(); }
		else if(first.Is("DELETE")) { rval = p._Delete(); }
		else if(first.Is("CREATE")) { rval = p._Create(); }
		else if(first.Is("ALTER")) { rval = p._Alter(); }
		else if(first.Is("DROP")) { rval = p._Drop(); }
		else { throw _SqlLexer._Error($"Unknown statement: {first}", first.Position); }

		p._AcceptSymbol(";");
		if(p._Current.Kind != _SqlToken._Kind.END) { throw p._Expected("End of statement"); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parses a number token.</summary>
	/// <param name="t">Token.</param>
	/// <returns>Returns a decimal or, when it does not fit, a double.</returns>
	private static object _ParseNumber(_SqlToken t)
	{
		if(decimal.TryParse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal d)) { return d; }
		if(double.TryParse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double f)) { return f; }
		throw _SqlLexer._Error($"Invalid number: {t.Text}", t.Position);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a syntax error at the current token.</summary>
	/// <param name="expected">Description of what was expected.</param>
	/// <returns>Returns the exception.</returns>
	private SharepointException _Expected(string expected)
	{
		return _SqlLexer._Error($"{expected} expected, found {_Current}.", _Current.Position);
	}


	/// <summary>Moves to the next token.</summary>
	/// <returns>Returns the token that was current.</returns>
	private _SqlToken _Next()
	{
		_SqlToken rval = _Current;
		if(_Index < (_Tokens.Count - 1)) { _Index++; }
		return rval;
	}


	/// <summary>Consumes a keyword if it is the current token.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns TRUE if the keyword was consumed, otherwise returns FALSE.</returns>
	private bool _Accept(string keyword)
	{
		if(!_Current.Is(keyword)) { return false; }
		_Next();
		return true;
	}


	/// <summary>Consumes a symbol if it is the current token.</summary>
	/// <param name="symbol">Symbol.</param>
	/// <returns>Returns TRUE if the symbol was consumed, otherwise returns FALSE.</returns>
	private bool _AcceptSymbol(string symbol)
	{
		if(!_Current.IsSymbol(symbol)) { return false; }
		_Next();
		return true;
	}


	/// <summary>Consumes a keyword or throws.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <exception cref="SharepointException">Thrown when the keyword is missing.</exception>
	private void _Expect(string keyword)
	{
		if(!_Accept(keyword)) { throw _Expected(keyword); }
	}


	/// <summary>Consumes a symbol or throws.</summary>
	/// <param name="symbol">Symbol.</param>
	/// <exception cref="SharepointException">Thrown when the symbol is missing.</exception>
	private void _ExpectSymbol(string symbol)
	{
		if(!_AcceptSymbol(symbol)) { throw _Expected("'" + symbol + "'"); }
	}


	/// <summary>Checks if the current token is an identifier (unquoted word that is no reserved keyword, or quoted).</summary>
	/// <returns>Returns TRUE if it is an identifier, otherwise returns FALSE.</returns>
	private bool _IsIdentifier()
	{
		return ((_Current.Kind == _SqlToken._Kind.QUOTED) || ((_Current.Kind == _SqlToken._Kind.WORD) && (!_Reserved.Contains(_Current.Text))));
	}


	/// <summary>Reads an identifier.</summary>
	/// <returns>Returns the identifier.</returns>
	/// <exception cref="SharepointException">Thrown when there is no identifier.</exception>
	private _SqlToken _Identifier()
	{
		if(!_IsIdentifier()) { throw _Expected("Name"); }
		return _Next();
	}


	/// <summary>Reads a column reference (<c>name</c> or <c>qualifier.name</c>).</summary>
	/// <returns>Returns the reference.</returns>
	private _SqlExpression._Column _ColumnRef()
	{
		_SqlToken first = _Identifier();
		if(_AcceptSymbol(".")) { return new _SqlExpression._Column(first.Text, _Identifier().Text, first.Position); }
		return new _SqlExpression._Column(null, first.Text, first.Position);
	}


	/// <summary>Reads a number or parameter (for <c>TOP</c>, <c>LIMIT</c>, <c>OFFSET</c>).</summary>
	/// <returns>Returns the expression.</returns>
	private _SqlExpression _Count()
	{
		if(_Current.Kind == _SqlToken._Kind.PARAMETER) { _SqlToken p = _Next(); return new _SqlExpression._Parameter(p.Text, p.Position); }
		if((_Current.Kind == _SqlToken._Kind.NUMBER) && int.TryParse(_Current.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int n))
		{
			_SqlToken t = _Next();
			return new _SqlExpression._Literal((decimal) n, t.Position);
		}
		throw _Expected("Number");
	}


	/// <summary>Reads a <c>SELECT</c> statement.</summary>
	/// <returns>Returns the statement.</returns>
	private _SqlSelect _Select()
	{
		_SqlSelect rval = new();
		_Expect("SELECT");
		if(_Accept("DISTINCT")) { throw _SqlLexer._Error("DISTINCT is not supported.", _Tokens[_Index - 1].Position); }
		if(_Accept("TOP")) { rval.Limit = _Count(); }

		do
		{
			if(_AcceptSymbol("*")) { rval.Items.Add((null, null)); continue; }

			if(_IsIdentifier() && _Tokens[_Index + 1].IsSymbol(".") && _Tokens[_Index + 2].IsSymbol("*"))
			{
				_Next(); _Next(); _Next();
				rval.Items.Add((null, null));
				continue;
			}

			if(!_IsIdentifier()) { throw _SqlLexer._Error("Only columns and * can be selected.", _Current.Position); }
			if(_Tokens[_Index + 1].IsSymbol("(")) { throw _SqlLexer._Error($"Functions are not supported: {_Current.Text}", _Current.Position); }
			_SqlExpression._Column c = _ColumnRef();
			string? alias = null;
			if(_Accept("AS")) { alias = _Identifier().Text; }
			else if(_IsIdentifier()) { alias = _Next().Text; }
			if(_Current.IsSymbol("(") || ((_Current.Kind == _SqlToken._Kind.SYMBOL) && (!_Current.IsSymbol(","))))
			{
				throw _SqlLexer._Error("Only columns and * can be selected.", c.Position);
			}
			rval.Items.Add((c, alias));
		}
		while(_AcceptSymbol(","));

		_Expect("FROM");
		_TableRef(rval, true);

		if(_Current.IsSymbol(",") || _Current.Is("JOIN") || _Current.Is("INNER") || _Current.Is("LEFT") || _Current.Is("RIGHT") || _Current.Is("CROSS"))
		{
			throw _SqlLexer._Error("Joins are not supported.", _Current.Position);
		}

		if(_Accept("WHERE")) { rval.Where = _Or(); }
		if(_Current.Is("GROUP") || _Current.Is("HAVING")) { throw _SqlLexer._Error("GROUP BY is not supported.", _Current.Position); }

		if(_Accept("ORDER"))
		{
			_Expect("BY");
			do
			{
				_SqlExpression._Column? c = null;
				int ordinal = 0;
				if(_Current.Kind == _SqlToken._Kind.NUMBER)
				{
					_SqlToken n = _Next();
					if((!int.TryParse(n.Text, NumberStyles.None, CultureInfo.InvariantCulture, out ordinal)) || (ordinal < 1)) { throw _SqlLexer._Error("Invalid column number.", n.Position); }
				}
				else { c = _ColumnRef(); }

				bool desc = false;
				if(_Accept("DESC")) { desc = true; }
				else { _Accept("ASC"); }
				rval.OrderBy.Add((c, ordinal, desc));
			}
			while(_AcceptSymbol(","));
		}

		if(_Accept("LIMIT"))
		{
			if(rval.Limit is not null) { throw _SqlLexer._Error("TOP and LIMIT cannot be combined.", _Tokens[_Index - 1].Position); }
			rval.Limit = _Count();
		}
		if(_Accept("OFFSET")) { rval.Offset = _Count(); }
		return rval;
	}


	/// <summary>Reads a table name (optionally qualified) and, if allowed, an alias.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="alias">Determines if an alias is allowed.</param>
	private void _TableRef(_SqlStatement statement, bool alias)
	{
		_SqlToken table = _Identifier();
		if(_AcceptSymbol(".")) { table = _Identifier(); }
		statement.Table = table.Text;
		statement.TablePosition = table.Position;

		if(!alias) { return; }
		if(_Accept("AS")) { statement.Alias = _Identifier().Text; }
		else if(_IsIdentifier()) { statement.Alias = _Next().Text; }
	}


	/// <summary>Reads a value (literal or parameter).</summary>
	/// <returns>Returns the value.</returns>
	/// <exception cref="SharepointException">Thrown when the operand is no literal or parameter.</exception>
	private _SqlExpression _Value()
	{
		int pos = _Current.Position;
		_SqlExpression rval = _Operand();
		if((rval is not _SqlExpression._Literal) && (rval is not _SqlExpression._Parameter)) { throw _SqlLexer._Error("Only values and parameters can be assigned.", pos); }
		return rval;
	}


	/// <summary>Reads an <c>INSERT</c> statement.</summary>
	/// <returns>Returns the statement.</returns>
	private _SqlChange _Insert()
	{
		_SqlChange rval = new(_SqlChange._Kind.INSERT, _Next().Position);
		_Expect("INTO");
		_TableRef(rval, false);

		if(!_Current.IsSymbol("(")) { throw _SqlLexer._Error("The column list is missing.", _Current.Position); }
		_ExpectSymbol("(");
		do { rval.Columns.Add(_ColumnRef()); } while(_AcceptSymbol(","));
		_ExpectSymbol(")");

		if(_Current.Is("SELECT")) { throw _SqlLexer._Error("INSERT … SELECT is not supported.", _Current.Position); }
		_Expect("VALUES");
		do
		{
			int pos = _Current.Position;
			_ExpectSymbol("(");
			List<_SqlExpression> row = [];
			do { row.Add(_Value()); } while(_AcceptSymbol(","));
			_ExpectSymbol(")");
			if(row.Count != rval.Columns.Count) { throw _SqlLexer._Error($"{rval.Columns.Count} values expected, found {row.Count}.", pos); }
			rval.Rows.Add(row);
		}
		while(_AcceptSymbol(","));
		return rval;
	}


	/// <summary>Reads an <c>UPDATE</c> statement.</summary>
	/// <returns>Returns the statement.</returns>
	private _SqlChange _Update()
	{
		_SqlChange rval = new(_SqlChange._Kind.UPDATE, _Next().Position);
		_TableRef(rval, true);
		_Expect("SET");

		List<_SqlExpression> values = [];
		do
		{
			rval.Columns.Add(_ColumnRef());
			_ExpectSymbol("=");
			values.Add(_Value());
		}
		while(_AcceptSymbol(","));
		rval.Rows.Add(values);

		if(_Current.Is("FROM")) { throw _SqlLexer._Error("UPDATE … FROM is not supported.", _Current.Position); }
		if(_Accept("WHERE")) { rval.Where = _Or(); }
		return rval;
	}


	/// <summary>Reads a <c>DELETE</c> statement.</summary>
	/// <returns>Returns the statement.</returns>
	private _SqlChange _Delete()
	{
		_SqlChange rval = new(_SqlChange._Kind.DELETE, _Next().Position);
		_Accept("FROM");
		_TableRef(rval, true);
		if(_Accept("WHERE")) { rval.Where = _Or(); }
		return rval;
	}


	/// <summary>Reads a string literal.</summary>
	/// <param name="what">Description of the expected text for the error message.</param>
	/// <returns>Returns the text.</returns>
	/// <exception cref="SharepointException">Thrown when there is no string literal.</exception>
	private string _String(string what)
	{
		if(_Current.Kind != _SqlToken._Kind.STRING) { throw _Expected(what); }
		return _Next().Text;
	}


	/// <summary>Reads a positive integer.</summary>
	/// <returns>Returns the number.</returns>
	/// <exception cref="SharepointException">Thrown when there is no positive integer.</exception>
	private int _Integer()
	{
		if((_Current.Kind != _SqlToken._Kind.NUMBER) || (!int.TryParse(_Current.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int rval)) || (rval < 1))
		{
			throw _Expected("Positive integer");
		}
		_Next();
		return rval;
	}


	/// <summary>Reads a list of choices: <c>('a', 'b', …)</c>.</summary>
	/// <param name="choices">Choices.</param>
	/// <exception cref="SharepointException">Thrown when the list is invalid or a choice appears twice.</exception>
	private void _Choices(List<string> choices)
	{
		_ExpectSymbol("(");
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		do
		{
			int pos = _Current.Position;
			string c = _String("Choice (text)");
			if(!seen.Add(c)) { throw _SqlLexer._Error($"The choice '{c}' appears twice.", pos); }
			choices.Add(c);
		}
		while(_AcceptSymbol(","));
		_ExpectSymbol(")");
	}


	/// <summary>Reads the type of a column definition with its parameters.</summary>
	/// <param name="definition">Column definition.</param>
	/// <exception cref="SharepointException">Thrown when the type is unknown or its parameters are invalid.</exception>
	private void _ColumnType(_SqlDdl._ColumnDefinition definition)
	{
		_SqlToken t = _Current;
		if((t.Kind != _SqlToken._Kind.WORD) || (!_ColumnTypes.TryGetValue(t.Text, out (SharepointColumnType Type, bool DateOnly, char Parameters) type)))
		{
			if(t.Kind == _SqlToken._Kind.WORD) { throw _SqlLexer._Error($"Unknown or unsupported column type: {t.Text}", t.Position); }
			throw _Expected("Column type");
		}
		_Next();

		definition.Type = type.Type;
		definition.TypePosition = t.Position;
		definition.DateOnly = type.DateOnly;

		switch(type.Parameters)
		{
			case 'n':
				if(_AcceptSymbol("("))
				{
					int pos = _Current.Position;
					int n = _Integer();
					if(n > 255) { throw _SqlLexer._Error("A text column has at most 255 characters; use NOTE for longer texts.", pos); }
					definition.MaxLength = n;
					_ExpectSymbol(")");
				}
				break;
			case 'p':
				if(_AcceptSymbol("("))
				{
					do
					{
						if(_Current.Kind != _SqlToken._Kind.NUMBER) { throw _Expected("Number"); }
						_Next();
					}
					while(_AcceptSymbol(","));
					_ExpectSymbol(")");
				}
				break;
			case 'c':
				if(!_Current.IsSymbol("(")) { throw _SqlLexer._Error($"{t.Text} needs a list of choices, for example {t.Text}('A', 'B').", _Current.Position); }
				_Choices(definition.Choices);
				break;
			case 'l':
				if(!_Current.IsSymbol("(")) { throw _SqlLexer._Error($"{t.Text} needs a list, for example {t.Text}(Customers) or {t.Text}(Customers.Title).", _Current.Position); }
				_ExpectSymbol("(");
				definition.LookupList = _Identifier().Text;
				if(_AcceptSymbol(".")) { definition.LookupColumn = _Identifier().Text; }
				_ExpectSymbol(")");
				break;
		}
		if(_Current.Is("PRECISION") && t.Text.Equals("DOUBLE", StringComparison.OrdinalIgnoreCase)) { _Next(); }
	}


	/// <summary>Reads a column definition: <c>name type [options]</c>.</summary>
	/// <returns>Returns the definition.</returns>
	/// <exception cref="SharepointException">Thrown when the definition is invalid.</exception>
	private _SqlDdl._ColumnDefinition _ColumnDefinition()
	{
		_SqlToken name = _Identifier();
		_SqlDdl._ColumnDefinition rval = new(name.Text, name.Position);
		_ColumnType(rval);

		while(true)
		{
			_SqlToken t = _Current;
			if(_Accept("NOT")) { _Expect("NULL"); rval.Required = true; }
			else if(_Accept("NULL")) { rval.Required = false; }
			else if(_Accept("DEFAULT")) { rval.Default = _Value(); }
			else if(_Accept("UNIQUE")) { rval.Unique = true; }
			else if(_Accept("INDEXED")) { rval.Indexed = true; }
			else if(_Accept("DISPLAY")) { rval.DisplayName = _String("Display name (text)"); }
			else if(_Accept("DESCRIPTION")) { rval.Description = _String("Description (text)"); }
			else if(t.Is("PRIMARY")) { throw _SqlLexer._Error("Every list has the key column ID; PRIMARY KEY is not supported.", t.Position); }
			else if(t.Is("REFERENCES")) { throw _SqlLexer._Error("References are written as lookup columns, for example LOOKUP(Customers).", t.Position); }
			else if(t.Is("CHECK")) { throw _SqlLexer._Error("CHECK is not supported.", t.Position); }
			else { break; }
		}
		return rval;
	}


	/// <summary>Reads <c>IF EXISTS</c> or <c>IF NOT EXISTS</c>.</summary>
	/// <param name="not">Determines if <c>NOT</c> is expected.</param>
	/// <returns>Returns TRUE if the clause was read, otherwise returns FALSE.</returns>
	private bool _IfExists(bool not)
	{
		if(!_Accept("IF")) { return false; }
		if(not) { _Expect("NOT"); }
		_Expect("EXISTS");
		return true;
	}


	/// <summary>Reads a <c>CREATE TABLE</c> statement.</summary>
	/// <returns>Returns the statement.</returns>
	private _SqlDdl._CreateTable _Create()
	{
		_SqlDdl._CreateTable rval = new(_Next().Position);
		if(!_Current.Is("TABLE")) { throw _SqlLexer._Error("Only CREATE TABLE is supported.", _Current.Position); }
		_Next();
		rval.IfNotExists = _IfExists(true);
		_TableRef(rval, false);

		_ExpectSymbol("(");
		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		do
		{
			_SqlDdl._ColumnDefinition c = _ColumnDefinition();
			if(!names.Add(c.Name)) { throw _SqlLexer._Error($"The column {c.Name} appears twice.", c.Position); }
			rval.Columns.Add(c);
		}
		while(_AcceptSymbol(","));
		_ExpectSymbol(")");

		if(_Accept("DESCRIPTION")) { rval.Description = _String("Description (text)"); }
		return rval;
	}


	/// <summary>Reads a change of <c>ALTER TABLE … ALTER COLUMN</c> into a definition.</summary>
	/// <param name="alter">Statement.</param>
	/// <exception cref="SharepointException">Thrown when the change is invalid.</exception>
	private void _ColumnChange(_SqlDdl._AlterTable alter)
	{
		_SqlDdl._ColumnDefinition d = alter.Definition!;
		if(_Accept("SET"))
		{
			if(_Accept("NOT")) { _Expect("NULL"); d.Required = true; }
			else if(_Accept("DEFAULT")) { d.Default = _Value(); }
			else if(_Accept("UNIQUE")) { d.Unique = true; }
			else if(_Accept("INDEXED")) { d.Indexed = true; }
			else if(_Accept("DISPLAY")) { d.DisplayName = _String("Display name (text)"); }
			else if(_Accept("DESCRIPTION")) { d.Description = _String("Description (text)"); }
			else if(_Accept("CHOICES")) { _Choices(d.Choices); }
			else if(_Current.Is("DATA") || _Current.Is("TYPE")) { throw _SqlLexer._Error("The type of a column cannot be changed.", _Current.Position); }
			else { throw _Expected("NOT NULL, DEFAULT, UNIQUE, INDEXED, DISPLAY, DESCRIPTION or CHOICES"); }
		}
		else if(_Accept("DROP"))
		{
			if(_Accept("NOT")) { _Expect("NULL"); d.Required = false; }
			else if(_Accept("DEFAULT")) { alter.DropDefault = true; }
			else if(_Accept("UNIQUE")) { d.Unique = false; }
			else if(_Accept("INDEXED")) { d.Indexed = false; }
			else { throw _Expected("NOT NULL, DEFAULT, UNIQUE or INDEXED"); }
		}
		else if(_Current.Is("TYPE")) { throw _SqlLexer._Error("The type of a column cannot be changed.", _Current.Position); }
		else { throw _Expected("SET or DROP"); }
	}


	/// <summary>Reads an <c>ALTER TABLE</c> statement.</summary>
	/// <returns>Returns the statement.</returns>
	private _SqlDdl._AlterTable _Alter()
	{
		int pos = _Next().Position;
		if(!_Current.Is("TABLE")) { throw _SqlLexer._Error("Only ALTER TABLE is supported.", _Current.Position); }
		_Next();

		_SqlDdl._AlterTable rval;
		_SqlToken table = _Identifier();
		if(_AcceptSymbol(".")) { table = _Identifier(); }

		if(_Accept("ADD"))
		{
			_Accept("COLUMN");
			rval = new _SqlDdl._AlterTable(pos, _SqlDdl._Action.ADD_COLUMN) { Definition = _ColumnDefinition() };
		}
		else if(_Accept("DROP"))
		{
			_Accept("COLUMN");
			rval = new _SqlDdl._AlterTable(pos, _SqlDdl._Action.DROP_COLUMN);
			rval.IfExists = _IfExists(false);
			rval.Column = _ColumnRef();
		}
		else if(_Accept("ALTER"))
		{
			_Accept("COLUMN");
			rval = new _SqlDdl._AlterTable(pos, _SqlDdl._Action.ALTER_COLUMN);
			rval.Column = _ColumnRef();
			rval.Definition = new _SqlDdl._ColumnDefinition(rval.Column.Name, rval.Column.Position);
			do { _ColumnChange(rval); } while(_AcceptSymbol(","));
		}
		else if(_Current.Is("RENAME"))
		{
			throw _SqlLexer._Error("Lists and columns cannot be renamed; change the display name with ALTER COLUMN … SET DISPLAY 'name'.", _Current.Position);
		}
		else { throw _Expected("ADD, DROP or ALTER"); }

		rval.Table = table.Text;
		rval.TablePosition = table.Position;
		return rval;
	}


	/// <summary>Reads a <c>DROP TABLE</c> statement.</summary>
	/// <returns>Returns the statement.</returns>
	private _SqlDdl._DropTable _Drop()
	{
		_SqlDdl._DropTable rval = new(_Next().Position);
		if(!_Current.Is("TABLE")) { throw _SqlLexer._Error("Only DROP TABLE is supported.", _Current.Position); }
		_Next();
		rval.IfExists = _IfExists(false);
		_TableRef(rval, false);
		return rval;
	}


	/// <summary>Reads an <c>OR</c> expression.</summary>
	/// <returns>Returns the expression.</returns>
	private _SqlExpression _Or()
	{
		_SqlExpression rval = _And();
		while(_Current.Is("OR"))
		{
			int pos = _Next().Position;
			rval = new _SqlExpression._Binary("OR", rval, _And(), pos);
		}
		return rval;
	}


	/// <summary>Reads an <c>AND</c> expression.</summary>
	/// <returns>Returns the expression.</returns>
	private _SqlExpression _And()
	{
		_SqlExpression rval = _NotExpression();
		while(_Current.Is("AND"))
		{
			int pos = _Next().Position;
			rval = new _SqlExpression._Binary("AND", rval, _NotExpression(), pos);
		}
		return rval;
	}


	/// <summary>Reads a <c>NOT</c> expression.</summary>
	/// <returns>Returns the expression.</returns>
	private _SqlExpression _NotExpression()
	{
		if(_Current.Is("NOT"))
		{
			int pos = _Next().Position;
			return new _SqlExpression._Not(_NotExpression(), pos);
		}
		return _Predicate();
	}


	/// <summary>Reads a predicate: an operand, optionally followed by a comparison or <c>IS</c>/<c>LIKE</c>/<c>IN</c>/<c>BETWEEN</c>.</summary>
	/// <returns>Returns the expression.</returns>
	private _SqlExpression _Predicate()
	{
		_SqlExpression left = _Operand();
		_SqlToken t = _Current;

		if((t.Kind == _SqlToken._Kind.SYMBOL) && (t.Text is "=" or "<>" or "!=" or "<" or ">" or "<=" or ">="))
		{
			_Next();
			return new _SqlExpression._Binary(((t.Text == "!=") ? "<>" : t.Text), left, _Operand(), t.Position);
		}

		if(_Accept("IS"))
		{
			bool not = _Accept("NOT");
			_Expect("NULL");
			return new _SqlExpression._Predicate("NULL", left, [], not, t.Position);
		}

		bool negated = _Accept("NOT");
		if(_Accept("LIKE")) { return new _SqlExpression._Predicate("LIKE", left, [_Operand()], negated, t.Position); }
		if(_Accept("BETWEEN"))
		{
			_SqlExpression low = _Operand();
			_Expect("AND");
			return new _SqlExpression._Predicate("BETWEEN", left, [low, _Operand()], negated, t.Position);
		}
		if(_Accept("IN"))
		{
			_ExpectSymbol("(");
			List<_SqlExpression> list = [];
			do { list.Add(_Operand()); } while(_AcceptSymbol(","));
			_ExpectSymbol(")");
			return new _SqlExpression._Predicate("IN", left, list, negated, t.Position);
		}
		if(negated) { throw _Expected("LIKE, IN or BETWEEN"); }

		return left;
	}


	/// <summary>Reads an operand: column, literal, parameter or parenthesized expression.</summary>
	/// <returns>Returns the expression.</returns>
	private _SqlExpression _Operand()
	{
		_SqlToken t = _Current;
		switch(t.Kind)
		{
			case _SqlToken._Kind.STRING: _Next(); return new _SqlExpression._Literal(t.Text, t.Position);
			case _SqlToken._Kind.NUMBER: _Next(); return new _SqlExpression._Literal(_ParseNumber(t), t.Position);
			case _SqlToken._Kind.PARAMETER: _Next(); return new _SqlExpression._Parameter(t.Text, t.Position);
		}

		if(t.IsSymbol("-") && (_Tokens[_Index + 1].Kind == _SqlToken._Kind.NUMBER))
		{
			_Next();
			object v = _ParseNumber(_Next());
			return new _SqlExpression._Literal(((v is decimal d) ? (object) (-d) : (-(double) v)), t.Position);
		}
		if(_AcceptSymbol("("))
		{
			_SqlExpression rval = _Or();
			_ExpectSymbol(")");
			return rval;
		}
		if(t.Is("NULL")) { _Next(); return new _SqlExpression._Literal(null, t.Position); }
		if(t.Is("TRUE")) { _Next(); return new _SqlExpression._Literal(true, t.Position); }
		if(t.Is("FALSE")) { _Next(); return new _SqlExpression._Literal(false, t.Position); }
		if(_IsIdentifier())
		{
			if(_Tokens[_Index + 1].IsSymbol("(")) { throw _SqlLexer._Error($"Functions are not supported: {t.Text}", t.Position); }
			return _ColumnRef();
		}
		throw _Expected("Value or column");
	}
}
