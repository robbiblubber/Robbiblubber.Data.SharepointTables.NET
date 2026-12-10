namespace Robbiblubber.Data.SharepointTables.UnitTests;

using System.Data;
using System.Text.Json.Nodes;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests <c>CREATE TABLE</c>, <c>ALTER TABLE</c> and <c>DROP TABLE</c>.</summary>
[TestFixture]
public class DdlTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Path of the lists.</summary>
	private const string _LISTS = ("/sites/" + _GraphData.SITE_ID + "/lists");



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Received changes: method, path and body.</summary>
	private readonly List<(string Method, string Path, JsonNode? Body)> _Changes = [];

	/// <summary>Handler of the connection.</summary>
	private _FakeGraphHandler _Handler = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement.</summary>
	/// <param name="c">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the result of ExecuteNonQuery.</returns>
	private static async Task<int> _ExecuteAsync(SharepointConnection c, string sql)
	{
		SharepointCommand cmd = new(sql, c);
		return await cmd.ExecuteNonQueryAsync();
	}


	/// <summary>Executes a statement that fails.</summary>
	/// <param name="c">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the exception.</returns>
	private static async Task<SharepointException> _FailAsync(SharepointConnection c, string sql)
	{
		return (await Assert.ThrowsAsync<SharepointException>(async () => await _ExecuteAsync(c, sql)))!;
	}


	/// <summary>Finds a column definition in the body of a new list.</summary>
	/// <param name="body">Body.</param>
	/// <param name="name">Column name.</param>
	/// <returns>Returns the definition.</returns>
	private static JsonNode _Column(JsonNode body, string name)
	{
		return body["columns"]!.AsArray().First(m => (string) m!["name"]! == name)!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a connection that records changes.</summary>
	/// <returns>Returns the connection.</returns>
	private async Task<SharepointConnection> _OpenAsync()
	{
		_Handler = _GraphData.CreateHandler(r =>
		{
			r.On(m => m.Method is "POST" or "PATCH" or "DELETE", m =>
			{
				string path = m.PathAndQuery[5..];
				lock(_Changes) { _Changes.Add((m.Method, path, (m.Body is null) ? null : JsonNode.Parse(m.Body))); }

				if((m.Method == "POST") && (path == _LISTS))
				{
					string name = (string) JsonNode.Parse(m.Body!)!["displayName"]!;
					return _FakeGraphHandler.Json(201, "{\"id\":\"ffff\",\"name\":\"" + name + "\",\"displayName\":\"" + name + "\",\"list\":{\"template\":\"genericList\"}}");
				}
				if(m.Method == "POST") { return _FakeGraphHandler.Json(201, m.Body!); }
				return _FakeGraphHandler.Json(((m.Method == "DELETE") ? 204 : 200), "{}");
			});
		});

		SharepointConnection rval = _GraphData.CreateConnection(_Handler);
		await rval.OpenAsync();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resets the recorded requests.</summary>
	[SetUp]
	public void SetUp()
	{
		_Changes.Clear();
	}


	/// <summary>CREATE TABLE creates a list with the column definitions Graph expects and changes Title afterwards.</summary>
	[Test]
	public async Task Create_Columns()
	{
		await using SharepointConnection c = await _OpenAsync();
		int n = await _ExecuteAsync(c, "CREATE TABLE Projects (Title TEXT(100) NOT NULL DISPLAY 'Name', Code VARCHAR(20) UNIQUE, Notes NOTE, " +
									   "Budget CURRENCY DEFAULT 1000, Start DATE, Done BIT DEFAULT FALSE, Phase CHOICE('Plan', 'Build') DEFAULT 'Plan', " +
									   "Tags MULTI_CHOICE('A', 'B'), Customer LOOKUP(customers), Related MULTI_LOOKUP(Tasks.\"Due date\"), Owner PERSON, " +
									   "Team MULTI_PERSON, Home HYPERLINK, Amount DECIMAL(10, 2) NULL INDEXED DESCRIPTION 'In EUR', Due DATETIME) " +
									   "DESCRIPTION 'All projects'");
		Assert.That(n, Is.EqualTo(-1));
		Assert.That(_Changes.Select(m => m.Method + " " + m.Path), Is.EqualTo(new[] { "POST " + _LISTS, "PATCH " + _LISTS + "/ffff/columns/s2" }));

		JsonNode b = _Changes[0].Body!;
		Assert.Multiple(() =>
		{
			Assert.That((string) b["displayName"]!, Is.EqualTo("Projects"));
			Assert.That((string) b["description"]!, Is.EqualTo("All projects"));
			Assert.That((string) b["list"]!["template"]!, Is.EqualTo("genericList"));
			Assert.That(b["columns"]!.AsArray().Select(m => (string) m!["name"]!),
						Is.EqualTo(new[] { "Code", "Notes", "Budget", "Start", "Done", "Phase", "Tags", "Customer", "Related", "Owner", "Team", "Home", "Amount", "Due" }));

			JsonNode code = _Column(b, "Code");
			Assert.That((bool) code["text"]!["allowMultipleLines"]!, Is.False);
			Assert.That((int) code["text"]!["maxLength"]!, Is.EqualTo(20));
			Assert.That((bool) code["enforceUniqueValues"]!, Is.True);
			Assert.That((bool) code["indexed"]!, Is.True);
			Assert.That((string) code["displayName"]!, Is.EqualTo("Code"));
			Assert.That(code["required"], Is.Null);

			Assert.That((bool) _Column(b, "Notes")["text"]!["allowMultipleLines"]!, Is.True);
			Assert.That(_Column(b, "Budget")["currency"], Is.Not.Null);
			Assert.That((string) _Column(b, "Budget")["defaultValue"]!["value"]!, Is.EqualTo("1000"));
			Assert.That((string) _Column(b, "Start")["dateTime"]!["format"]!, Is.EqualTo("dateOnly"));
			Assert.That((string) _Column(b, "Due")["dateTime"]!["format"]!, Is.EqualTo("dateTime"));
			Assert.That(_Column(b, "Done")["boolean"], Is.Not.Null);
			Assert.That((string) _Column(b, "Done")["defaultValue"]!["value"]!, Is.EqualTo("0"));

			JsonNode phase = _Column(b, "Phase");
			Assert.That(phase["choice"]!["choices"]!.AsArray().Select(m => (string) m!), Is.EqualTo(new[] { "Plan", "Build" }));
			Assert.That((string) phase["choice"]!["displayAs"]!, Is.EqualTo("dropDownMenu"));
			Assert.That((string) phase["defaultValue"]!["value"]!, Is.EqualTo("Plan"));
			Assert.That((string) _Column(b, "Tags")["choice"]!["displayAs"]!, Is.EqualTo("checkBoxes"));

			JsonNode customer = _Column(b, "Customer")["lookup"]!;
			Assert.That((string) customer["listId"]!, Is.EqualTo("dddd"));
			Assert.That((string) customer["columnName"]!, Is.EqualTo("Title"));
			Assert.That((bool) customer["allowMultipleValues"]!, Is.False);
			JsonNode related = _Column(b, "Related")["lookup"]!;
			Assert.That((string) related["listId"]!, Is.EqualTo("aaaa"));
			Assert.That((string) related["columnName"]!, Is.EqualTo("Due"));
			Assert.That((bool) related["allowMultipleValues"]!, Is.True);

			Assert.That((bool) _Column(b, "Owner")["personOrGroup"]!["allowMultipleSelection"]!, Is.False);
			Assert.That((bool) _Column(b, "Team")["personOrGroup"]!["allowMultipleSelection"]!, Is.True);
			Assert.That((bool) _Column(b, "Home")["hyperlinkOrPicture"]!["isPicture"]!, Is.False);

			JsonNode amount = _Column(b, "Amount");
			Assert.That(amount["number"], Is.Not.Null);
			Assert.That((bool) amount["required"]!, Is.False);
			Assert.That((bool) amount["indexed"]!, Is.True);
			Assert.That((string) amount["description"]!, Is.EqualTo("In EUR"));

			JsonNode title = _Changes[1].Body!;
			Assert.That((string) title["displayName"]!, Is.EqualTo("Name"));
			Assert.That((bool) title["required"]!, Is.True);
			Assert.That((int) title["text"]!["maxLength"]!, Is.EqualTo(100));
		});
	}


	/// <summary>CREATE TABLE for an existing list fails, with IF NOT EXISTS it reports a message.</summary>
	[Test]
	public async Task Create_Exists()
	{
		await using SharepointConnection c = await _OpenAsync();
		List<string> messages = [];
		c.InfoMessage += (_, e) => messages.Add(e.Message);

		SharepointException ex = await _FailAsync(c, "CREATE TABLE tasks (A TEXT)");
		Assert.That(ex.Code, Is.EqualTo("nameAlreadyExists"));
		Assert.That(ex.Position, Is.EqualTo(13));

		Assert.That(await _ExecuteAsync(c, "CREATE TABLE IF NOT EXISTS Tasks (A TEXT)"), Is.EqualTo(-1));
		Assert.That(messages, Has.Some.Contains("exists already"));
		Assert.That(_Changes, Is.Empty);
	}


	/// <summary>Invalid definitions fail before any change.</summary>
	[TestCase("CREATE TABLE P (A FOO)", "Unknown or unsupported column type: FOO", 18)]
	[TestCase("CREATE TABLE P (ID NUMBER)", "key column ID", 16)]
	[TestCase("CREATE TABLE P (A NUMBER PRIMARY KEY)", "PRIMARY KEY", 25)]
	[TestCase("CREATE TABLE P (A CHOICE)", "needs a list of choices", 24)]
	[TestCase("CREATE TABLE P (A CHOICE('x', 'X'))", "appears twice", 30)]
	[TestCase("CREATE TABLE P (A TEXT(300))", "at most 255", 23)]
	[TestCase("CREATE TABLE P (A TEXT, a NOTE)", "The column a appears twice.", 24)]
	[TestCase("CREATE TABLE P (A LOOKUP(Nope))", "List not found: Nope", 18)]
	[TestCase("CREATE TABLE P (A LOOKUP(Tasks.Nope))", "Column not found: Tasks.Nope", 18)]
	[TestCase("CREATE TABLE P (A PERSON DEFAULT 3)", "cannot have a default value", 33)]
	[TestCase("CREATE TABLE P (A NUMBER DEFAULT 'x')", "Invalid value", 33)]
	[TestCase("CREATE TABLE P (Title NUMBER)", "text column", 22)]
	[TestCase("CREATE TABLE P (A CALCULATED)", "Unknown or unsupported column type: CALCULATED", 18)]
	[TestCase("CREATE VIEW V AS SELECT * FROM Tasks", "Only CREATE TABLE", 7)]
	[TestCase("ALTER TABLE Tasks RENAME TO X", "cannot be renamed", 18)]
	[TestCase("ALTER TABLE Tasks ALTER COLUMN Price SET TYPE NUMBER", "type of a column", 41)]
	[TestCase("ALTER TABLE Tasks ALTER COLUMN Price TYPE NUMBER", "type of a column", 37)]
	[TestCase("ALTER TABLE Tasks ALTER COLUMN Notes SET CHOICES ('a')", "no choice column", 31)]
	[TestCase("ALTER TABLE Tasks ALTER COLUMN Title DROP INDEXED, SET UNIQUE", "has to stay indexed", 31)]
	[TestCase("ALTER TABLE Tasks ADD COLUMN title TEXT", "has a column Title already", 29)]
	[TestCase("ALTER TABLE Tasks DROP COLUMN Title", "cannot be dropped", 30)]
	[TestCase("ALTER TABLE Tasks DROP COLUMN ID", "cannot be dropped", 30)]
	[TestCase("ALTER TABLE Tasks DROP COLUMN _ModerationStatus", "cannot be dropped", 30)]
	[TestCase("ALTER TABLE Tasks DROP COLUMN Nope", "Column not found: Nope", 30)]
	[TestCase("ALTER TABLE Tasks ALTER COLUMN ID SET DISPLAY 'x'", "cannot be changed", 31)]
	[TestCase("ALTER TABLE Nope ADD A TEXT", "List not found: Nope", 12)]
	[TestCase("DROP TABLE appdata", "system list", 11)]
	[TestCase("DROP TABLE Nope", "List not found: Nope", 11)]
	[TestCase("DROP INDEX i", "Only DROP TABLE", 5)]
	public async Task Invalid(string sql, string message, int position)
	{
		await using SharepointConnection c = await _OpenAsync();

		SharepointException ex = await _FailAsync(c, sql);
		Assert.That(ex.Message, Does.Contain(message));
		Assert.That(ex.Position, Is.EqualTo(position));
		Assert.That(_Changes, Is.Empty);
	}


	/// <summary>ALTER TABLE ADD creates a column.</summary>
	[Test]
	public async Task Alter_Add()
	{
		await using SharepointConnection c = await _OpenAsync();
		Assert.That(await _ExecuteAsync(c, "ALTER TABLE Tasks ADD COLUMN Priority NUMBER NOT NULL DEFAULT -1 DISPLAY 'Priority (1-5)'"), Is.EqualTo(-1));

		Assert.That(_Changes.Single().Method + " " + _Changes[0].Path, Is.EqualTo("POST " + _LISTS + "/aaaa/columns"));
		JsonNode b = _Changes[0].Body!;
		Assert.Multiple(() =>
		{
			Assert.That((string) b["name"]!, Is.EqualTo("Priority"));
			Assert.That((string) b["displayName"]!, Is.EqualTo("Priority (1-5)"));
			Assert.That((bool) b["required"]!, Is.True);
			Assert.That((string) b["defaultValue"]!["value"]!, Is.EqualTo("-1"));
			Assert.That(b["number"], Is.Not.Null);
		});
	}


	/// <summary>ALTER TABLE DROP deletes a column by internal or display name; IF EXISTS ignores missing columns.</summary>
	[Test]
	public async Task Alter_Drop()
	{
		await using SharepointConnection c = await _OpenAsync();
		List<string> messages = [];
		c.InfoMessage += (_, e) => messages.Add(e.Message);

		await _ExecuteAsync(c, "ALTER TABLE Tasks DROP COLUMN Amount");
		await _ExecuteAsync(c, "ALTER TABLE Tasks DROP \"Due date\"");
		await _ExecuteAsync(c, "ALTER TABLE Tasks DROP COLUMN IF EXISTS Nope");

		Assert.That(_Changes.Select(m => m.Method + " " + m.Path), Is.EqualTo(new[] { "DELETE " + _LISTS + "/aaaa/columns/c4", "DELETE " + _LISTS + "/aaaa/columns/c6" }));
		Assert.That(messages, Has.Some.Contains("no column Nope"));
	}


	/// <summary>ALTER TABLE ALTER COLUMN changes only the given properties.</summary>
	[Test]
	public async Task Alter_Column()
	{
		await using SharepointConnection c = await _OpenAsync();

		await _ExecuteAsync(c, "ALTER TABLE Tasks ALTER COLUMN Status SET CHOICES ('Open', 'Closed', 'Waiting'), SET DISPLAY 'State', DROP NOT NULL");
		await _ExecuteAsync(c, "ALTER TABLE Tasks ALTER Done DROP DEFAULT");
		await _ExecuteAsync(c, "ALTER TABLE Tasks ALTER COLUMN Amount SET UNIQUE, SET DESCRIPTION 'Amount in EUR'");
		await _ExecuteAsync(c, "ALTER TABLE Tasks ALTER COLUMN \"Due date\" SET DEFAULT '2026-01-01', SET NOT NULL");
		await _ExecuteAsync(c, "ALTER TABLE Tasks ALTER COLUMN Tags SET CHOICES ('A', 'B')");

		Assert.That(_Changes.Select(m => m.Method + " " + m.Path[(_LISTS.Length + 1)..]),
					Is.EqualTo(new[] { "PATCH aaaa/columns/c8", "PATCH aaaa/columns/c7", "PATCH aaaa/columns/c4", "PATCH aaaa/columns/c6", "PATCH aaaa/columns/c9" }));
		Assert.Multiple(() =>
		{
			JsonObject status = _Changes[0].Body!.AsObject();
			Assert.That(status.Select(m => m.Key), Is.EquivalentTo(new[] { "displayName", "required", "choice" }));
			Assert.That((string) status["displayName"]!, Is.EqualTo("State"));
			Assert.That((bool) status["required"]!, Is.False);
			Assert.That(status["choice"]!["choices"]!.AsArray().Count, Is.EqualTo(3));
			Assert.That((string) status["choice"]!["displayAs"]!, Is.EqualTo("dropDownMenu"));

			JsonObject done = _Changes[1].Body!.AsObject();
			Assert.That(done.ContainsKey("defaultValue"), Is.True);
			Assert.That(done["defaultValue"], Is.Null);

			JsonObject amount = _Changes[2].Body!.AsObject();
			Assert.That((bool) amount["enforceUniqueValues"]!, Is.True);
			Assert.That((bool) amount["indexed"]!, Is.True);
			Assert.That((string) amount["description"]!, Is.EqualTo("Amount in EUR"));

			JsonObject due = _Changes[3].Body!.AsObject();
			Assert.That((string) due["defaultValue"]!["value"]!, Is.EqualTo("2026-01-01T00:00:00Z"));
			Assert.That((bool) due["required"]!, Is.True);

			Assert.That((string) _Changes[4].Body!["choice"]!["displayAs"]!, Is.EqualTo("checkBoxes"));
		});
	}


	/// <summary>DROP TABLE deletes a list; IF EXISTS ignores missing lists.</summary>
	[Test]
	public async Task Drop_Table()
	{
		await using SharepointConnection c = await _OpenAsync();
		List<string> messages = [];
		c.InfoMessage += (_, e) => messages.Add(e.Message);

		Assert.That(await _ExecuteAsync(c, "DROP TABLE customers"), Is.EqualTo(-1));
		Assert.That(await _ExecuteAsync(c, "DROP TABLE IF EXISTS Nope;"), Is.EqualTo(-1));

		Assert.That(_Changes.Select(m => m.Method + " " + m.Path), Is.EqualTo(new[] { "DELETE " + _LISTS + "/dddd" }));
		Assert.That(messages, Has.Some.Contains("does not exist"));
	}


	/// <summary>A definition discards the cached lists and columns; the reader has no columns and returns -1.</summary>
	[Test]
	public async Task Cache_And_Reader()
	{
		await using SharepointConnection c = await _OpenAsync();
		await c.GetColumnsAsync("Tasks");
		int loads = _Handler.Requests.Count(m => (m.Method == "GET") && m.PathAndQuery.EndsWith("/lists/aaaa/columns", StringComparison.Ordinal));

		SharepointCommand cmd = new("ALTER TABLE Tasks ADD COLUMN Extra TEXT", c);
		await using(SharepointDataReader r = await cmd.ExecuteReaderAsync())
		{
			Assert.That(r.FieldCount, Is.Zero);
			Assert.That(r.RecordsAffected, Is.EqualTo(-1));
			Assert.That(await r.ReadAsync(), Is.False);
		}

		await c.GetColumnsAsync("Tasks");
		Assert.That(_Handler.Requests.Count(m => (m.Method == "GET") && m.PathAndQuery.EndsWith("/lists/aaaa/columns", StringComparison.Ordinal)), Is.EqualTo(loads + 1));
	}
}
