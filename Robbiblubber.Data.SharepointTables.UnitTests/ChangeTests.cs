namespace Robbiblubber.Data.SharepointTables.UnitTests;

using System.Data;
using System.Text.Json.Nodes;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests <c>INSERT</c>, <c>UPDATE</c> and <c>DELETE</c>.</summary>
[TestFixture]
public class ChangeTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Path of the task items.</summary>
	private const string _ITEMS = ("/sites/" + _GraphData.SITE_ID + "/lists/aaaa/items");



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Received changes: method, path, If-Match header and body.</summary>
	private readonly List<(string Method, string Path, string? IfMatch, JsonNode? Body)> _Changes = [];

	/// <summary>Received batches (number of requests each).</summary>
	private readonly List<int> _Batches = [];

	/// <summary>Status for changes by item ID (default success).</summary>
	private readonly Dictionary<int, int> _Status = [];

	/// <summary>Next item ID.</summary>
	private int _NextId = 10;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement.</summary>
	/// <param name="c">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="parameters">Parameters as name/value pairs.</param>
	/// <returns>Returns the command and the number of changed items.</returns>
	private static async Task<(SharepointCommand Command, int Count)> _ExecuteAsync(SharepointConnection c, string sql, params object?[] parameters)
	{
		SharepointCommand cmd = new(sql, c);
		for(int i = 0; (i + 1) < parameters.Length; i += 2) { cmd.Parameters.AddWithValue((string) parameters[i]!, parameters[i + 1]); }
		return (cmd, await cmd.ExecuteNonQueryAsync());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Simulates a change request.</summary>
	/// <param name="method">Method.</param>
	/// <param name="path">Path below <c>/v1.0</c>.</param>
	/// <param name="ifMatch">If-Match header.</param>
	/// <param name="body">Body.</param>
	/// <returns>Returns status and body.</returns>
	private (int Status, string Body) _Change(string method, string path, string? ifMatch, string? body)
	{
		lock(_Changes) { _Changes.Add((method, path, ifMatch, (body is null) ? null : JsonNode.Parse(body))); }

		if(method == "POST") { return (201, "{\"id\":\"" + (_NextId++) + "\",\"fields\":{}}"); }

		string rest = path[(_ITEMS.Length + 1)..];
		int id = int.Parse(rest.Split('/')[0]);
		if(_Status.TryGetValue(id, out int status)) { return (status, "{\"error\":{\"code\":\"code" + status + "\",\"message\":\"Failed " + status + "\"}}"); }
		return ((method == "DELETE") ? 204 : 200, "{}");
	}


	/// <summary>Opens a connection with the items and the change routes.</summary>
	/// <returns>Returns the connection.</returns>
	private async Task<SharepointConnection> _OpenAsync()
	{
		_FakeGraphHandler h = _GraphData.CreateItemHandler(r =>
		{
			r.On(m => (m.Method == "POST") && (m.PathAndQuery == "/v1.0/$batch"), m =>
			{
				JsonNode batch = JsonNode.Parse(m.Body!)!;
				JsonArray responses = [];
				JsonArray requests = batch["requests"]!.AsArray();
				lock(_Batches) { _Batches.Add(requests.Count); }
				foreach(JsonNode? i in requests)
				{
					(int status, string body) = _Change((string) i!["method"]!, (string) i["url"]!, (string?) i["headers"]?["If-Match"], i["body"]?.ToJsonString());
					responses.Add(new JsonObject() { ["id"] = (string) i["id"]!, ["status"] = status, ["body"] = JsonNode.Parse(body) });
				}
				return _FakeGraphHandler.Json(200, new JsonObject() { ["responses"] = responses }.ToJsonString());
			});
			r.On(m => (m.Method is "POST" or "PATCH" or "DELETE") && m.PathAndQuery.StartsWith("/v1.0" + _ITEMS), m =>
			{
				(int status, string body) = _Change(m.Method, m.PathAndQuery[5..], (m.Headers.TryGetValue("If-Match", out string? e) ? e : null), m.Body);
				return _FakeGraphHandler.Json(status, body);
			});
		});

		SharepointConnection rval = _GraphData.CreateConnection(h);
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
		_Batches.Clear();
		_Status.Clear();
		_NextId = 10;
	}


	/// <summary>An insert converts the values to the fields Graph expects.</summary>
	[Test]
	public async Task Insert_Values()
	{
		await using SharepointConnection c = await _OpenAsync();
		(SharepointCommand cmd, int n) = await _ExecuteAsync(c, "INSERT INTO Tasks (Title, Amount, Price, Due, Done, Status, Tags, Customer, Related, AssignedTo, Notes) " +
																"VALUES ('New', 1.5, @p, '2026-05-01', true, 'Open', 'A; B', 3, @rel, '6', NULL)",
																"p", 2.25m, "rel", new[] { 1, 2 });
		Assert.That(n, Is.EqualTo(1));
		Assert.That(cmd.InsertedIds, Is.EqualTo(new[] { 10 }));

		Assert.That(_Changes, Has.Count.EqualTo(1));
		Assert.That(_Changes[0].Method, Is.EqualTo("POST"));
		Assert.That(_Changes[0].Path, Is.EqualTo(_ITEMS));

		JsonNode f = _Changes[0].Body!["fields"]!;
		Assert.Multiple(() =>
		{
			Assert.That((string) f["Title"]!, Is.EqualTo("New"));
			Assert.That((decimal) f["Amount"]!, Is.EqualTo(1.5m));
			Assert.That((decimal) f["Price"]!, Is.EqualTo(2.25m));
			Assert.That((string) f["Due"]!, Is.EqualTo("2026-05-01T00:00:00Z"));
			Assert.That((bool) f["Done"]!, Is.True);
			Assert.That((string) f["Tags@odata.type"]!, Is.EqualTo("Collection(Edm.String)"));
			Assert.That(f["Tags"]!.AsArray().Select(m => (string) m!), Is.EqualTo(new[] { "A", "B" }));
			Assert.That((string) f["CustomerLookupId"]!, Is.EqualTo("3"));
			Assert.That((string) f["RelatedLookupId@odata.type"]!, Is.EqualTo("Collection(Edm.Int32)"));
			Assert.That(f["RelatedLookupId"]!.AsArray().Select(m => (int) m!), Is.EqualTo(new[] { 1, 2 }));
			Assert.That((string) f["AssignedToLookupId"]!, Is.EqualTo("6"));
			Assert.That(f.AsObject().ContainsKey("Notes") && (f["Notes"] is null), Is.True);
		});
	}


	/// <summary>Several rows are inserted in one batch.</summary>
	[Test]
	public async Task Insert_Batch()
	{
		await using SharepointConnection c = await _OpenAsync();
		(SharepointCommand cmd, int n) = await _ExecuteAsync(c, "INSERT INTO Tasks (Title) VALUES ('a'), ('b'), ('c')");

		Assert.That(n, Is.EqualTo(3));
		Assert.That(cmd.InsertedIds, Is.EqualTo(new[] { 10, 11, 12 }));
		Assert.That(_Batches, Is.EqualTo(new[] { 3 }));
		Assert.That(_Changes.Select(m => (string) m.Body!["fields"]!["Title"]!), Is.EqualTo(new[] { "a", "b", "c" }));
	}


	/// <summary><c>UPDATE … WHERE ID = n</c> loads the item and changes it with its ETag.</summary>
	[Test]
	public async Task Update_ById()
	{
		await using SharepointConnection c = await _OpenAsync();
		(_, int n) = await _ExecuteAsync(c, "UPDATE Tasks SET Title = @t, Amount = NULL WHERE ID = @id AND Title = 'Alpha'", "t", "X", "id", 1);

		Assert.That(n, Is.EqualTo(1));
		Assert.That(_Changes, Has.Count.EqualTo(1));
		Assert.That(_Changes[0].Method, Is.EqualTo("PATCH"));
		Assert.That(_Changes[0].Path, Is.EqualTo(_ITEMS + "/1/fields"));
		Assert.That(_Changes[0].IfMatch, Is.EqualTo("\"a1,1\""));
		Assert.That(_Changes[0].Body!.ToJsonString(), Is.EqualTo("{\"Title\":\"X\",\"Amount\":null}"));
	}


	/// <summary>The original values in the condition decide (as rqoon uses them): no match, no change.</summary>
	[Test]
	public async Task Update_OriginalChanged()
	{
		await using SharepointConnection c = await _OpenAsync();
		(_, int n) = await _ExecuteAsync(c, "UPDATE Tasks SET Title = 'X' WHERE ID = 1 AND Title = 'Old'");

		Assert.That(n, Is.Zero);
		Assert.That(_Changes, Is.Empty);
	}


	/// <summary>Several items are changed in a batch; items without ETag use <c>*</c>; conflicts are not counted.</summary>
	[Test]
	public async Task Update_Batch()
	{
		await using SharepointConnection c = await _OpenAsync();
		List<string> messages = [];
		c.InfoMessage += (_, e) => messages.Add(e.Message);

		(_, int n) = await _ExecuteAsync(c, "UPDATE Tasks SET Done = 0 WHERE Status = 'Open'");
		Assert.That(n, Is.EqualTo(2));
		Assert.That(_Batches, Is.EqualTo(new[] { 2 }));
		Assert.That(_Changes.Select(m => (m.Path, m.IfMatch)), Is.EqualTo(new (string, string?)[] { (_ITEMS + "/1/fields", "\"a1,1\""), (_ITEMS + "/3/fields", "*") }));
		Assert.That(messages, Is.Empty);

		_Status[3] = 412;
		(_, n) = await _ExecuteAsync(c, "UPDATE Tasks SET Done = 0 WHERE Status = 'Open'");
		Assert.That(n, Is.EqualTo(1));
		Assert.That(messages, Has.Count.EqualTo(1));
		Assert.That(messages[0], Does.StartWith("1 of 2 items"));
	}


	/// <summary>Delete with condition, with ID, and of an item that does not exist.</summary>
	[Test]
	public async Task Delete()
	{
		await using SharepointConnection c = await _OpenAsync();

		(_, int n) = await _ExecuteAsync(c, "DELETE FROM Tasks WHERE Title LIKE 'b%'");
		Assert.That(n, Is.EqualTo(1));
		Assert.That(_Changes.Single().Method, Is.EqualTo("DELETE"));
		Assert.That(_Changes.Single().Path, Is.EqualTo(_ITEMS + "/2"));
		Assert.That(_Changes.Single().IfMatch, Is.EqualTo("*"));

		_Changes.Clear();
		(_, n) = await _ExecuteAsync(c, "DELETE Tasks WHERE ID = 99");
		Assert.That(n, Is.Zero);
		Assert.That(_Changes, Is.Empty);

		_Status[1] = 404;
		(_, n) = await _ExecuteAsync(c, "DELETE FROM Tasks t WHERE t.ID = 1");
		Assert.That(n, Is.Zero);
		Assert.That(_Changes, Has.Count.EqualTo(1));
	}


	/// <summary>A reader of a change has no columns and reports the number of changed items.</summary>
	[Test]
	public async Task Reader()
	{
		await using SharepointConnection c = await _OpenAsync();
		SharepointCommand cmd = new("DELETE FROM Tasks WHERE Status = 'Open'", c);

		await using(SharepointDataReader r = await cmd.ExecuteReaderAsync())
		{
			Assert.That(r.FieldCount, Is.Zero);
			Assert.That(r.RecordsAffected, Is.EqualTo(2));
			Assert.That(r.HasRows, Is.False);
			Assert.That(await r.ReadAsync(), Is.False);
			Assert.That(r.List.Name, Is.EqualTo("Tasks"));
			Assert.That(r.GetColumnSchema(), Is.Empty);
		}
		Assert.That(cmd.ExecuteScalar(), Is.Null);
		Assert.That(cmd.ExecuteNonQuery(), Is.EqualTo(2));
	}


	/// <summary>Invalid values and columns are reported before any change.</summary>
	[TestCase("UPDATE Tasks SET Total = 1", "readOnlyColumn", 17)]
	[TestCase("UPDATE Tasks SET ID = 1", "readOnlyColumn", 17)]
	[TestCase("UPDATE Tasks SET Amount = 'abc'", "invalidValue", 26)]
	[TestCase("UPDATE Tasks SET Due = 'tomorrow'", "invalidValue", 23)]
	[TestCase("UPDATE Tasks SET Done = 'maybe'", "invalidValue", 24)]
	[TestCase("UPDATE Tasks SET Customer = 'x'", "invalidValue", 28)]
	[TestCase("UPDATE Tasks SET Nothing = 1", "unknownColumn", 17)]
	[TestCase("UPDATE Tasks SET Link = 'https://example.com'", "notWritable", 17)]
	[TestCase("INSERT INTO Tasks (Title, Photo) VALUES ('x', 'y')", "notWritable", 26)]
	[TestCase("UPDATE Tasks SET Mystery = 'x'", "notWritable", 17)]
	[TestCase("INSERT INTO Tasks (Title, title) VALUES (1, 2)", "syntaxError", 26)]
	[TestCase("INSERT INTO Nothing (Title) VALUES (1)", "itemNotFound", 12)]
	public async Task Errors(string sql, string code, int position)
	{
		await using SharepointConnection c = await _OpenAsync();
		SharepointException ex = (await Assert.ThrowsAsync<SharepointException>(async () => await _ExecuteAsync(c, sql)))!;

		Assert.That(ex.Code, Is.EqualTo(code));
		Assert.That(ex.Position, Is.EqualTo(position));
		Assert.That(_Changes, Is.Empty);
	}


	/// <summary>A failed request after successful ones says how many items were changed.</summary>
	[Test]
	public async Task PartialFailure()
	{
		await using SharepointConnection c = await _OpenAsync();
		_Status[3] = 500;

		SharepointException ex = (await Assert.ThrowsAsync<SharepointException>(async () => await _ExecuteAsync(c, "DELETE FROM Tasks WHERE Status = 'Open'")))!;
		Assert.That(ex.Message, Does.Contain("Failed 500").And.Contain("1 of 2 items were changed"));
		Assert.That(ex.Code, Is.EqualTo("code500"));

		_Status[1] = 500;
		ex = (await Assert.ThrowsAsync<SharepointException>(async () => await _ExecuteAsync(c, "DELETE FROM Tasks WHERE Status = 'Open'")))!;
		Assert.That(ex.Message, Does.Not.Contain("items were changed"));
	}
}
