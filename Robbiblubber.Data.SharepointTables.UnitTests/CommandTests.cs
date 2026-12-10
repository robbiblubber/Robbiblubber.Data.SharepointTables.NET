namespace Robbiblubber.Data.SharepointTables.UnitTests;

using System.Data;
using System.Data.Common;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests <see cref="SharepointCommand"/> and <see cref="SharepointDataReader"/>.</summary>
[TestFixture]
public class CommandTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a connection with the task items.</summary>
	/// <param name="handler">Handler, or NULL for the item handler.</param>
	/// <returns>Returns the connection.</returns>
	private static async Task<SharepointConnection> _OpenAsync(_FakeGraphHandler? handler = null)
	{
		SharepointConnection rval = _GraphData.CreateConnection(handler ?? _GraphData.CreateItemHandler());
		await rval.OpenAsync();
		return rval;
	}


	/// <summary>Reads the first column of all rows.</summary>
	/// <param name="c">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="parameters">Parameters as name/value pairs.</param>
	/// <returns>Returns the values.</returns>
	private static async Task<List<object>> _ReadAsync(SharepointConnection c, string sql, params object[] parameters)
	{
		SharepointCommand cmd = new(sql, c);
		for(int i = 0; (i + 1) < parameters.Length; i += 2) { cmd.Parameters.AddWithValue((string) parameters[i], parameters[i + 1]); }

		List<object> rval = [];
		await using DbDataReader r = await cmd.ExecuteReaderAsync();
		while(await r.ReadAsync()) { rval.Add(r.GetValue(0)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary><c>SELECT *</c> reads all pages; values are converted to the column types.</summary>
	[Test]
	public async Task Select_Star()
	{
		_FakeGraphHandler h = _GraphData.CreateItemHandler();
		await using SharepointConnection c = await _OpenAsync(h);
		await using SharepointDataReader r = await new SharepointCommand("SELECT * FROM Tasks", c).ExecuteReaderAsync();

		List<string> names = Enumerable.Range(0, r.FieldCount).Select(r.GetName).ToList();
		Assert.That(names, Is.EqualTo(new[] { "ID", "Title", "Notes", "Amount", "Price", "Due", "Done", "Status", "Tags", "Customer", "Related", "AssignedTo", "Link", "Photo", "Total", "Mystery" }));
		Assert.That(r.HasRows, Is.True);

		Assert.That(await r.ReadAsync(), Is.True);
		Assert.Multiple(() =>
		{
			Assert.That(r["ID"], Is.EqualTo(1));
			Assert.That(r.GetString(1), Is.EqualTo("Alpha"));
			Assert.That(r["Amount"], Is.EqualTo(10.0));
			Assert.That(r["Price"], Is.EqualTo(1.5m));
			Assert.That(r["Due"], Is.EqualTo(new DateTime(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc)));
			Assert.That(r.GetDateTime(r.GetOrdinal("due")).Kind, Is.EqualTo(DateTimeKind.Utc));
			Assert.That(r["Done"], Is.EqualTo(true));
			Assert.That(r["Tags"], Is.EqualTo("A; B"));
			Assert.That(r["Customer"], Is.EqualTo(3));
			Assert.That(r["Related"], Is.EqualTo("1; 2"));
			Assert.That(r["AssignedTo"], Is.EqualTo(6));
			Assert.That(r["Link"], Is.EqualTo("https://example.com"));
			Assert.That(r["Photo"], Is.EqualTo(DBNull.Value));
			Assert.That(r["Total"], Is.EqualTo(20.0));
			Assert.That(r["Mystery"], Is.EqualTo("https://example.org/x"));
			Assert.That(r.GetDataTypeName(15), Is.EqualTo("hyperlink"));
		});

		Assert.That(await r.ReadAsync(), Is.True);
		Assert.Multiple(() =>
		{
			Assert.That(r["ID"], Is.EqualTo(2));
			Assert.That(r["Price"], Is.EqualTo(2.25m));
			Assert.That(r["Tags"], Is.EqualTo(DBNull.Value));
			Assert.That(r.IsDBNull(r.GetOrdinal("Notes")), Is.True);
			Assert.That(r["Total"], Is.EqualTo(11.0));
		});

		Assert.That(await r.ReadAsync(), Is.True);
		Assert.That(r["Done"], Is.EqualTo(true));
		Assert.That(await r.ReadAsync(), Is.False);

		string first = h.Requests.First(m => m.PathAndQuery.Contains("/items?")).PathAndQuery;
		Assert.That(first, Does.Contain("$expand=fields($select=Title,Notes,Amount,Price,Due,Done,Status,Tags,CustomerLookupId,Related,AssignedToLookupId,Link,Photo,Total,Mystery)"));
		Assert.That(first, Does.Contain("$top=500"));
		Assert.That(h.Requests.Count(m => m.PathAndQuery.Contains("/items?")), Is.EqualTo(2));
	}


	/// <summary>Named columns, aliases, display names and duplicate columns.</summary>
	[Test]
	public async Task Select_Columns()
	{
		await using SharepointConnection c = await _OpenAsync();
		await using SharepointDataReader r = await new SharepointCommand("SELECT ID, *, t.Title AS Name, [Due date], _ModerationStatus FROM Tasks t", c).ExecuteReaderAsync();

		Assert.That(r.GetName(0), Is.EqualTo("ID"));
		Assert.That(r.GetName(1), Is.EqualTo("ID"));
		Assert.That(r.GetOrdinal("id"), Is.Zero);
		Assert.That(r.GetName(r.FieldCount - 3), Is.EqualTo("Name"));
		Assert.That(r.GetName(r.FieldCount - 2), Is.EqualTo("Due"));
		Assert.That(r.GetName(r.FieldCount - 1), Is.EqualTo("_ModerationStatus"));
		Assert.That(() => r.GetOrdinal("nothing"), Throws.TypeOf<IndexOutOfRangeException>());

		Assert.That(await r.ReadAsync(), Is.True);
		Assert.That(r["Name"], Is.EqualTo("Alpha"));
		Assert.That(r[r.FieldCount - 1], Is.EqualTo("0"));
	}


	/// <summary>The column schema describes the list for editing.</summary>
	[Test]
	public async Task ColumnSchema()
	{
		await using SharepointConnection c = await _OpenAsync();
		await using SharepointDataReader r = await new SharepointCommand("SELECT ID, Title AS T, Notes, Total, Customer FROM Tasks", c).ExecuteReaderAsync(CommandBehavior.SchemaOnly);

		Assert.That(r.HasRows, Is.False);
		Assert.That(await r.ReadAsync(), Is.False);

		IReadOnlyList<DbColumn> s = r.GetColumnSchema();
		Assert.Multiple(() =>
		{
			Assert.That(s.Select(m => m.BaseTableName).Distinct(), Is.EqualTo(new[] { "Tasks" }));
			Assert.That(s.Select(m => m.BaseColumnName), Is.EqualTo(new[] { "ID", "Title", "Notes", "Total", "Customer" }));
			Assert.That(s.Select(m => m.ColumnName), Is.EqualTo(new[] { "ID", "T", "Notes", "Total", "Customer" }));
			Assert.That(s.Select(m => m.IsKey == true), Is.EqualTo(new[] { true, false, false, false, false }));
			Assert.That(s.Select(m => m.IsReadOnly == true), Is.EqualTo(new[] { true, false, false, true, false }));
			Assert.That(s.Select(m => m.AllowDBNull == true), Is.EqualTo(new[] { false, false, true, true, true }));
			Assert.That(s[1].IsAliased, Is.True);
			Assert.That(s[1].ColumnSize, Is.EqualTo(255));
			Assert.That(s[2].IsLong, Is.True);
			Assert.That(s[4].DataType, Is.EqualTo(typeof(int)));
			Assert.That(s[4]["SharepointType"], Is.EqualTo(SharepointColumnType.LOOKUP));
			Assert.That(s[0]["DisplayName"], Is.EqualTo("ID"));
		});

		DataTable t = r.GetSchemaTable();
		Assert.That(t.Rows.Count, Is.EqualTo(5));
		Assert.That(t.Rows[0][SchemaTableColumn.IsKey], Is.EqualTo(true));
		Assert.That(t.Rows[1][SchemaTableColumn.BaseColumnName], Is.EqualTo("Title"));
		Assert.That(t.Rows[1]["DisplayName"], Is.EqualTo("Title"));
		Assert.That(r.GetSharepointColumn(3).Formula, Is.EqualTo("=[Amount]*2"));
		Assert.That(r.List.Id, Is.EqualTo("aaaa"));

		await using SharepointDataReader l = await new SharepointCommand("SELECT Link, Photo, Mystery, Status FROM Tasks", c).ExecuteReaderAsync(CommandBehavior.SchemaOnly);
		Assert.That(l.GetColumnSchema().Select(m => m.IsReadOnly == true), Is.EqualTo(new[] { true, true, true, false }));
	}


	/// <summary>Conditions are evaluated on the client.</summary>
	[TestCase("Title LIKE 'b%'", new[] { 2 })]
	[TestCase("Title = 'ALPHA'", new[] { 1 })]
	[TestCase("Amount IS NULL", new[] { 3 })]
	[TestCase("Amount > 5", new[] { 1, 2 })]
	[TestCase("Amount < 6 OR Notes = 'first'", new[] { 1, 2 })]
	[TestCase("Status IN ('open') AND Done", new[] { 1, 3 })]
	[TestCase("NOT Done", new[] { 2 })]
	[TestCase("Due < '2026-02-01'", new[] { 3 })]
	[TestCase("Due BETWEEN '2026-01-01' AND '2026-12-31' AND Customer = 3", new[] { 1 })]
	[TestCase("Tags LIKE '%B%'", new[] { 1 })]
	[TestCase("ID <> 2", new[] { 1, 3 })]
	[TestCase("\"Due date\" IS NOT NULL", new[] { 1, 3 })]
	public async Task Where(string condition, int[] expected)
	{
		await using SharepointConnection c = await _OpenAsync();
		Assert.That(await _ReadAsync(c, "SELECT ID FROM Tasks WHERE " + condition), Is.EqualTo(expected));
	}


	/// <summary>Parts of the condition are sent as filter, with the header for columns without index.</summary>
	[TestCase("Status = 'Open' AND Amount > 1", "fields/Status eq 'Open' and fields/Amount gt 1", new[] { 1 })]
	[TestCase("Title LIKE 'Al%' AND Done", "startswith(fields/Title, 'Al')", new[] { 1 })]
	[TestCase("5 <= Amount", "fields/Amount ge 5", new[] { 1, 2 })]
	[TestCase("Title = 'it''s'", "fields/Title eq 'it''s'", new int[0])]
	[TestCase("Title LIKE '%a' OR Amount = 1", null, new[] { 1, 2, 3 })]
	[TestCase("Title > 'a' AND Due IS NOT NULL", null, new[] { 1, 3 })]
	[TestCase("Amount = @p", "fields/Amount eq 5.5", new[] { 2 })]
	public async Task Where_ServerFilter(string condition, string? filter, int[] expected)
	{
		_FakeGraphHandler h = _GraphData.CreateItemHandler();
		await using SharepointConnection c = await _OpenAsync(h);
		SharepointCommand cmd = new("SELECT ID FROM Tasks WHERE " + condition, c);
		cmd.Parameters.AddWithValue("p", 5.5);

		List<int> ids = [];
		await using(DbDataReader r = await cmd.ExecuteReaderAsync()) { while(await r.ReadAsync()) { ids.Add(r.GetInt32(0)); } }

		Assert.That(ids, Is.EqualTo(expected));
		Assert.That(cmd.LastFilter, Is.EqualTo(filter));

		_FakeGraphHandler._Request first = h.Requests.First(m => m.PathAndQuery.Contains("/items?"));
		if(filter is null)
		{
			Assert.That(first.PathAndQuery, Does.Not.Contain("$filter"));
			Assert.That(first.Headers.ContainsKey("Prefer"), Is.False);
		}
		else
		{
			Assert.That(first.PathAndQuery, Does.Contain("&$filter=" + filter));
			Assert.That(first.Headers["Prefer"], Is.EqualTo("HonorNonIndexedQueriesWarningMayFailRandomly"));
		}
	}


	/// <summary>A rejected filter is repeated without filter and reported.</summary>
	[Test]
	public async Task Where_FilterRejected()
	{
		_FakeGraphHandler h = _GraphData.CreateItemHandler(m => m.On(r => r.PathAndQuery.Contains("$filter="),
																	 _ => _FakeGraphHandler.Json(400, "{\"error\":{\"code\":\"invalidRequest\",\"message\":\"Field 'Status' cannot be referenced\"}}")));
		await using SharepointConnection c = await _OpenAsync(h);
		List<string> messages = [];
		c.InfoMessage += (_, e) => messages.Add(e.Message);

		Assert.That(await _ReadAsync(c, "SELECT ID FROM Tasks WHERE Status = 'Open'"), Is.EqualTo(new[] { 1, 3 }));
		Assert.That(messages, Has.Count.EqualTo(1));
		Assert.That(messages[0], Does.Contain("Field 'Status' cannot be referenced").And.Contain("fields/Status eq 'Open'"));
		Assert.That(h.Requests.Count(m => m.PathAndQuery.Contains("$filter=")), Is.EqualTo(1));
	}


	/// <summary><c>WHERE ID = n</c> loads the item directly.</summary>
	[Test]
	public async Task Where_Id()
	{
		_FakeGraphHandler h = _GraphData.CreateItemHandler();
		await using SharepointConnection c = await _OpenAsync(h);

		SharepointCommand cmd = new("SELECT Title FROM Tasks WHERE ID = @id", c);
		cmd.Parameters.AddWithValue("@id", 2);
		Assert.That(await cmd.ExecuteScalarAsync(), Is.EqualTo("beta"));
		Assert.That(cmd.LastItemId, Is.EqualTo(2));

		await using(SharepointDataReader r = await new SharepointCommand("SELECT ID, Title FROM Tasks WHERE ID = 2", c).ExecuteReaderAsync())
		{
			Assert.That(new[] { r.GetName(0), r.GetName(1) }, Is.EqualTo(new[] { "ID", "Title" }));
			Assert.That(r.Read(), Is.True);
			Assert.That(new[] { r[0], r[1] }, Is.EqualTo(new object[] { 2, "beta" }));
			Assert.That(r.GetColumnSchema().Select(m => m.ColumnName), Is.EqualTo(new[] { "ID", "Title" }));
			Assert.That(r.GetSchemaTable().Rows.Cast<System.Data.DataRow>().Select(m => m["ColumnName"]), Is.EqualTo(new[] { "ID", "Title" }));
		}
		Assert.That(h.Requests.Last().PathAndQuery, Does.Contain("/lists/aaaa/items/2?$expand=fields($select=Title)"));

		Assert.That(await _ReadAsync(c, "SELECT Title FROM Tasks WHERE 3 = ID AND Status = 'Open'"), Is.EqualTo(new[] { "Gamma" }));
		Assert.That(await _ReadAsync(c, "SELECT Title FROM Tasks WHERE ID = 3 AND Status = 'Closed'"), Is.Empty);
		Assert.That(await _ReadAsync(c, "SELECT Title FROM Tasks WHERE ID = 99"), Is.Empty);
		Assert.That(await _ReadAsync(c, "SELECT ID FROM Tasks WHERE ID = 1"), Is.EqualTo(new[] { 1 }));
		Assert.That(h.Requests.Last().PathAndQuery, Does.EndWith("/items/1?$select=id,eTag"));
		Assert.That(h.Requests.Count(m => m.PathAndQuery.Contains("/items?")), Is.Zero);
	}


	/// <summary>Sorting, <c>TOP</c>, <c>LIMIT</c> and <c>OFFSET</c>.</summary>
	[TestCase("SELECT Title FROM Tasks ORDER BY Amount DESC", new[] { "Alpha", "beta", "Gamma" })]
	[TestCase("SELECT Title FROM Tasks ORDER BY Amount", new[] { "Gamma", "beta", "Alpha" })]
	[TestCase("SELECT Title FROM Tasks ORDER BY 1 DESC", new[] { "Gamma", "beta", "Alpha" })]
	[TestCase("SELECT Title FROM Tasks ORDER BY Status DESC, Due", new[] { "Gamma", "Alpha", "beta" })]
	[TestCase("SELECT Title FROM Tasks ORDER BY Title LIMIT 2 OFFSET 1", new[] { "beta", "Gamma" })]
	[TestCase("SELECT TOP 2 Title FROM Tasks", new[] { "Alpha", "beta" })]
	[TestCase("SELECT Title FROM Tasks LIMIT 0", new string[0])]
	[TestCase("SELECT Title FROM Tasks OFFSET 2", new[] { "Gamma" })]
	[TestCase("SELECT Title FROM Tasks WHERE Status = 'Open' ORDER BY Due DESC LIMIT 1", new[] { "Alpha" })]
	public async Task OrderAndLimit(string sql, string[] expected)
	{
		await using SharepointConnection c = await _OpenAsync();
		Assert.That(await _ReadAsync(c, sql), Is.EqualTo(expected));
	}


	/// <summary><c>TOP</c> without condition and order loads only the needed items.</summary>
	[Test]
	public async Task Top_RequestsFewItems()
	{
		_FakeGraphHandler h = _GraphData.CreateItemHandler();
		await using SharepointConnection c = await _OpenAsync(h);

		Assert.That(await _ReadAsync(c, "SELECT Title FROM Tasks LIMIT @n", "n", 1), Is.EqualTo(new[] { "Alpha" }));
		Assert.That(h.Requests.Single(m => m.PathAndQuery.Contains("/items?")).PathAndQuery, Does.Contain("$top=1"));
	}


	/// <summary>The synchronous methods work as well; <c>ExecuteNonQuery</c> returns -1.</summary>
	[Test]
	public async Task Synchronous()
	{
		await using SharepointConnection c = await _OpenAsync();
		using SharepointCommand cmd = (SharepointCommand) c.CreateCommand();
		cmd.CommandText = "SELECT Title, Amount FROM Tasks WHERE Amount IS NOT NULL";

		using(SharepointDataReader r = cmd.ExecuteReader())
		{
			List<string> titles = [];
			while(r.Read()) { titles.Add(r.GetString(0)); }
			Assert.That(titles, Is.EqualTo(new[] { "Alpha", "beta" }));
		}

		using(DbDataReader r = cmd.ExecuteReader())
		{
			DataTable t = new();
			t.Load(r);
			Assert.That(t.Rows.Count, Is.EqualTo(2));
			Assert.That(t.Columns["Amount"]!.DataType, Is.EqualTo(typeof(double)));
			Assert.That(t.Rows[1]["Amount"], Is.EqualTo(5.5));
		}

		Assert.That(cmd.ExecuteScalar(), Is.EqualTo("Alpha"));
		Assert.That(cmd.ExecuteNonQuery(), Is.EqualTo(-1));

		using(SharepointDataReader r = cmd.ExecuteReader(CommandBehavior.SingleRow))
		{
			Assert.That(r.Read(), Is.True);
			Assert.That(r.Read(), Is.False);
		}
	}


	/// <summary>A reader with <c>CloseConnection</c> closes the connection.</summary>
	[Test]
	public async Task CloseConnection()
	{
		await using SharepointConnection c = await _OpenAsync();
		SharepointDataReader r = await new SharepointCommand("SELECT Title FROM Tasks", c).ExecuteReaderAsync(CommandBehavior.CloseConnection);
		Assert.That(r.Read(), Is.True);
		r.Close();

		Assert.That(r.IsClosed, Is.True);
		Assert.That(c.State, Is.EqualTo(ConnectionState.Closed));
		Assert.That(() => r.Read(), Throws.InvalidOperationException);
	}


	/// <summary>Errors: unknown list or column, missing parameter, invalid count, closed connection.</summary>
	[Test]
	public async Task Errors()
	{
		await using SharepointConnection c = await _OpenAsync();

		SharepointException ex = (await Assert.ThrowsAsync<SharepointException>(async () => await _ReadAsync(c, "SELECT a FROM Nothing")))!;
		Assert.That(ex.Code, Is.EqualTo("itemNotFound"));
		Assert.That(ex.Position, Is.EqualTo(14));

		ex = (await Assert.ThrowsAsync<SharepointException>(async () => await _ReadAsync(c, "SELECT Title, Nothing FROM Tasks")))!;
		Assert.That(ex.Code, Is.EqualTo("unknownColumn"));
		Assert.That(ex.Position, Is.EqualTo(14));

		ex = (await Assert.ThrowsAsync<SharepointException>(async () => await _ReadAsync(c, "SELECT x.Title FROM Tasks t")))!;
		Assert.That(ex.Code, Is.EqualTo("unknownTable"));

		ex = (await Assert.ThrowsAsync<SharepointException>(async () => await _ReadAsync(c, "SELECT Title FROM Tasks WHERE Title = @missing")))!;
		Assert.That(ex.Message, Does.Contain("@missing"));

		Assert.That(async () => await _ReadAsync(c, "SELECT Title FROM Tasks LIMIT @n", "n", -1), Throws.TypeOf<SharepointException>());
		Assert.That(async () => await _ReadAsync(c, "SELECT Title FROM Tasks ORDER BY 2"), Throws.TypeOf<SharepointException>());
		Assert.That(async () => await _ReadAsync(c, "SELECT Title FROM Tasks WHERE Title"), Throws.TypeOf<SharepointException>().With.Message.Contains("no condition"));

		c.Close();
		Assert.That(async () => await _ReadAsync(c, "SELECT Title FROM Tasks"), Throws.InvalidOperationException);
		Assert.That(() => new SharepointCommand("SELECT Title FROM Tasks").ExecuteReader(), Throws.InvalidOperationException);
	}


	/// <summary>Cancelling stops the statement.</summary>
	[Test]
	public async Task Cancel()
	{
		await using SharepointConnection c = await _OpenAsync();
		using CancellationTokenSource cts = new();
		cts.Cancel();

		Assert.That(async () => await new SharepointCommand("SELECT Title FROM Tasks", c).ExecuteReaderAsync(cts.Token), Throws.InstanceOf<OperationCanceledException>());
	}
}
