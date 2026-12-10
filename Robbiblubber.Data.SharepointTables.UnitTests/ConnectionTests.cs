namespace Robbiblubber.Data.SharepointTables.UnitTests;

using System.Data;
using System.Data.Common;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests <see cref="SharepointConnection"/>.</summary>
[TestFixture]
public class ConnectionTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opening resolves the site and raises the state changes.</summary>
	[Test]
	public async Task Open_ResolvesSite()
	{
		_FakeGraphHandler h = _GraphData.CreateHandler();
		await using SharepointConnection c = _GraphData.CreateConnection(h);
		List<ConnectionState> states = [];
		c.StateChange += (_, e) => states.Add(e.CurrentState);

		await c.OpenAsync();

		Assert.That(c.State, Is.EqualTo(ConnectionState.Open));
		Assert.That(states, Is.EqualTo(new[] { ConnectionState.Connecting, ConnectionState.Open }));
		Assert.That(h.Requests[0].PathAndQuery, Is.EqualTo("/v1.0/sites/contoso.sharepoint.com:/sites/test?$select=id,name,displayName,description,webUrl"));
		Assert.That(c.CurrentSite!.Id, Is.EqualTo(_GraphData.SITE_ID));
		Assert.That(c.CurrentSite.DisplayName, Is.EqualTo("Test Site"));
		Assert.That(c.Database, Is.EqualTo("test"));
		Assert.That(c.DataSource, Is.EqualTo("https://contoso.sharepoint.com/sites/test"));
		Assert.That(c.ServerVersion, Is.EqualTo("Microsoft Graph v1.0"));

		c.Close();
		Assert.That(c.State, Is.EqualTo(ConnectionState.Closed));
		Assert.That(c.CurrentSite, Is.Null);
		Assert.That(states.Last(), Is.EqualTo(ConnectionState.Closed));
	}


	/// <summary>A failing site request leaves the connection closed.</summary>
	[Test]
	public async Task Open_Fails()
	{
		await using SharepointConnection c = _GraphData.CreateConnection(new _FakeGraphHandler());

		Assert.That(async () => await c.OpenAsync(), Throws.TypeOf<SharepointException>().With.Property("Code").EqualTo("itemNotFound"));
		Assert.That(c.State, Is.EqualTo(ConnectionState.Closed));
	}


	/// <summary>Opening validates the connection string; open connections refuse configuration changes.</summary>
	[Test]
	public async Task Open_Rules()
	{
		await using SharepointConnection bad = new("Site=https://contoso.sharepoint.com") { TokenProvider = new _FakeTokenProvider() };
		Assert.That(async () => await bad.OpenAsync(), Throws.ArgumentException);

		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());
		await c.OpenAsync();
		Assert.That(() => c.ConnectionString = "x", Throws.InvalidOperationException);
		Assert.That(() => c.TokenProvider = null, Throws.InvalidOperationException);
		Assert.That(async () => await c.OpenAsync(), Throws.InvalidOperationException);
	}


	/// <summary>The synchronous Open works too.</summary>
	[Test]
	public void Open_Sync()
	{
		using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());
		c.Open();
		Assert.That(c.State, Is.EqualTo(ConnectionState.Open));
	}


	/// <summary>The interactive flag reaches the token provider.</summary>
	[Test]
	public async Task Interactive_Flag()
	{
		_FakeTokenProvider t = new();
		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler(), t);
		c.Interactive = false;
		await c.OpenAsync();

		Assert.That(t.LastInteractive, Is.False);
		Assert.That(c.Interactive, Is.False);

		await c.SignOutAsync();
		Assert.That(t.SignOuts, Is.EqualTo(1));
	}


	/// <summary>Transactions are not supported; commands only accept no transaction.</summary>
	[Test]
	public async Task Transactions_NotSupported()
	{
		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());
		await c.OpenAsync();

		Assert.That(() => c.BeginTransaction(), Throws.TypeOf<NotSupportedException>());
		DbCommand cmd = c.CreateCommand();
		Assert.That(cmd, Is.TypeOf<SharepointCommand>());
		Assert.That(cmd.Connection, Is.SameAs(c));
		Assert.That(cmd.Transaction, Is.Null);
	}


	/// <summary>Lists are sorted by name; hidden and system lists only on request.</summary>
	[Test]
	public async Task Lists()
	{
		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());
		await c.OpenAsync();

		IReadOnlyList<SharepointList> visible = await c.GetListsAsync();
		IReadOnlyList<SharepointList> all = await c.GetListsAsync(true);

		Assert.That(visible.Select(m => m.Name), Is.EqualTo(new[] { "customers", "Documents", "Tasks" }));
		Assert.That(all.Select(m => m.Name), Is.EqualTo(new[] { "appdata", "customers", "Documents", "Hidden List", "Tasks" }));

		SharepointList docs = all.Single(m => m.Name == "Documents");
		Assert.That(docs.IsDocumentLibrary, Is.True);
		Assert.That(docs.UrlName, Is.EqualTo("Shared Documents"));
		Assert.That(all.Single(m => m.Name == "appdata").IsSystem, Is.True);
		Assert.That(all.Single(m => m.Name == "Hidden List").IsHidden, Is.True);

		SharepointList customers = all.Single(m => m.Name == "customers");
		Assert.That(customers.Description, Is.EqualTo("All customers"));
		Assert.That(customers.Created, Is.EqualTo(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)));
		Assert.That(customers.Created!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
	}


	/// <summary>Lists are cached until <see cref="SharepointConnection.ClearCache"/>.</summary>
	[Test]
	public async Task Lists_Cache()
	{
		_FakeGraphHandler h = _GraphData.CreateHandler();
		await using SharepointConnection c = _GraphData.CreateConnection(h);
		await c.OpenAsync();

		await c.GetListsAsync();
		await c.GetListsAsync(true);
		Assert.That(h.Requests.Count(m => m.PathAndQuery.Contains("/lists?")), Is.EqualTo(1));

		c.ClearCache();
		await c.GetListsAsync();
		Assert.That(h.Requests.Count(m => m.PathAndQuery.Contains("/lists?")), Is.EqualTo(2));
	}


	/// <summary>Lists are found by name, URL name and ID, case-insensitive.</summary>
	[TestCase("Documents", "bbbb")]
	[TestCase("documents", "bbbb")]
	[TestCase("Shared Documents", "bbbb")]
	[TestCase("CUSTOMERS", "dddd")]
	[TestCase("{AAAA}", "aaaa")]
	[TestCase("nothing", null)]
	public async Task List_Find(string name, string? id)
	{
		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());
		await c.OpenAsync();

		Assert.That((await c.GetListAsync(name))?.Id, Is.EqualTo(id));
	}


	/// <summary>Column types, value types and flags are mapped.</summary>
	[Test]
	public async Task Columns_Types()
	{
		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());
		await c.OpenAsync();

		IReadOnlyList<SharepointColumn> cols = await c.GetColumnsAsync("Tasks");
		Dictionary<string, SharepointColumn> map = cols.ToDictionary(m => m.Name);

		Assert.That(cols.Select(m => m.Ordinal), Is.EqualTo(Enumerable.Range(0, cols.Count)));
		Assert.Multiple(() =>
		{
			Assert.That(map["ID"].Type, Is.EqualTo(SharepointColumnType.COUNTER));
			Assert.That(map["ID"].ClrType, Is.EqualTo(typeof(int)));
			Assert.That(map["ID"].IsKey && map["ID"].IsReadOnly && map["ID"].IsIndexed, Is.True);
			Assert.That(map["Title"].Type, Is.EqualTo(SharepointColumnType.TEXT));
			Assert.That(map["Title"].MaxLength, Is.EqualTo(255));
			Assert.That(map["Title"].IsRequired && map["Title"].IsIndexed, Is.True);
			Assert.That(map["Notes"].Type, Is.EqualTo(SharepointColumnType.NOTE));
			Assert.That(map["Amount"].ClrType, Is.EqualTo(typeof(double)));
			Assert.That(map["Price"].ClrType, Is.EqualTo(typeof(decimal)));
			Assert.That(map["Due"].Type, Is.EqualTo(SharepointColumnType.DATE_TIME));
			Assert.That(map["Due"].DisplayName, Is.EqualTo("Due date"));
			Assert.That(map["Done"].ClrType, Is.EqualTo(typeof(bool)));
			Assert.That(map["Done"].DefaultValue, Is.EqualTo("0"));
			Assert.That(map["Status"].Type, Is.EqualTo(SharepointColumnType.CHOICE));
			Assert.That(map["Status"].Choices, Is.EqualTo(new[] { "Open", "Closed" }));
			Assert.That(map["Tags"].Type, Is.EqualTo(SharepointColumnType.MULTI_CHOICE));
			Assert.That(map["Tags"].AllowsMultipleValues, Is.True);
			Assert.That(map["Customer"].Type, Is.EqualTo(SharepointColumnType.LOOKUP));
			Assert.That(map["Customer"].ClrType, Is.EqualTo(typeof(int)));
			Assert.That(map["Customer"].LookupListId, Is.EqualTo("dddd"));
			Assert.That(map["Customer"].LookupColumnName, Is.EqualTo("Title"));
			Assert.That(map["Related"].Type, Is.EqualTo(SharepointColumnType.MULTI_LOOKUP));
			Assert.That(map["Related"].ClrType, Is.EqualTo(typeof(string)));
			Assert.That(map["AssignedTo"].Type, Is.EqualTo(SharepointColumnType.PERSON));
			Assert.That(map["Link"].Type, Is.EqualTo(SharepointColumnType.HYPERLINK));
			Assert.That(map["Photo"].Type, Is.EqualTo(SharepointColumnType.PICTURE));
			Assert.That(map["Total"].Type, Is.EqualTo(SharepointColumnType.CALCULATED));
			Assert.That(map["Total"].ClrType, Is.EqualTo(typeof(double)));
			Assert.That(map["Total"].IsReadOnly, Is.True);
			Assert.That(map["Total"].Formula, Is.EqualTo("=[Amount]*2"));
			Assert.That(map["Mystery"].Type, Is.EqualTo(SharepointColumnType.UNKNOWN));
			Assert.That(map["Mystery"].DataTypeName, Is.EqualTo("unknown"));
			Assert.That(map["_ModerationStatus"].Type, Is.EqualTo(SharepointColumnType.APPROVAL_STATUS));
			Assert.That(map["_ModerationStatus"].IsHidden, Is.True);
			Assert.That(map["Tags"].DataTypeName, Is.EqualTo("multi_choice"));
			Assert.That(map["_ModerationStatus"].IsSystem, Is.True);
			Assert.That(map["ID"].IsSystem, Is.False);
			Assert.That(map["Title"].IsSystem, Is.False);
		});
	}


	/// <summary>Columns are cached; an unknown list throws.</summary>
	[Test]
	public async Task Columns_CacheAndUnknown()
	{
		_FakeGraphHandler h = _GraphData.CreateHandler();
		await using SharepointConnection c = _GraphData.CreateConnection(h);
		await c.OpenAsync();

		await c.GetColumnsAsync("Tasks");
		await c.GetColumnsAsync("tasks");
		Assert.That(h.Requests.Count(m => m.PathAndQuery.EndsWith("/columns")), Is.EqualTo(1));

		Assert.That(async () => await c.GetColumnsAsync("nothing"), Throws.TypeOf<SharepointException>().With.Property("Code").EqualTo("itemNotFound"));
	}


	/// <summary>Columns of several lists are loaded in one batch.</summary>
	[Test]
	public async Task Columns_Batch()
	{
		_FakeGraphHandler h = _GraphData.CreateHandler();
		h.On(m => m.PathAndQuery == "/v1.0/$batch", m =>
		{
			System.Text.Json.Nodes.JsonArray requests = System.Text.Json.Nodes.JsonNode.Parse(m.Body!)!["requests"]!.AsArray();
			List<string> responses = [];
			foreach(System.Text.Json.Nodes.JsonNode? i in requests)
			{
				string url = i!["url"]!.GetValue<string>();
				responses.Add("{\"id\":\"" + i["id"]!.GetValue<string>() + "\",\"status\":200,\"body\":" + (url.Contains("/aaaa/") ? _GraphData.TASK_COLUMNS : _GraphData.SIMPLE_COLUMNS) + "}");
			}
			return _FakeGraphHandler.Json(200, "{\"responses\":[" + string.Join(",", responses) + "]}");
		});
		await using SharepointConnection c = _GraphData.CreateConnection(h);
		await c.OpenAsync();

		DataTable t = c.GetSchema("Columns");

		Assert.That(h.Requests.Count(m => m.PathAndQuery == "/v1.0/$batch"), Is.EqualTo(1));
		Assert.That(h.Requests.Count(m => m.PathAndQuery.EndsWith("/columns")), Is.Zero);
		Assert.That(t.Rows.Cast<DataRow>().Select(m => (string) m["TABLE_NAME"]).Distinct(), Is.EqualTo(new[] { "customers", "Documents", "Tasks" }));
		Assert.That(t.Rows.Count, Is.EqualTo(2 + 2 + 17));

		DataRow title = t.Rows.Cast<DataRow>().Single(m => ((string) m["TABLE_NAME"] == "Tasks") && ((string) m["COLUMN_NAME"] == "Title"));
		Assert.That(title["ORDINAL_POSITION"], Is.EqualTo(2));
		Assert.That(title["DATA_TYPE"], Is.EqualTo("text"));
		Assert.That(title["CLR_TYPE"], Is.EqualTo("System.String"));
		Assert.That(title["IS_NULLABLE"], Is.EqualTo(false));
		Assert.That(title["CHARACTER_MAXIMUM_LENGTH"], Is.EqualTo(255));
		Assert.That(title["TABLE_CATALOG"], Is.EqualTo("test"));
	}


	/// <summary>Schema collections and restrictions.</summary>
	[Test]
	public async Task Schema()
	{
		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());
		await c.OpenAsync();

		DataTable meta = c.GetSchema();
		Assert.That(meta.Rows.Cast<DataRow>().Select(m => (string) m["CollectionName"]), Is.EqualTo(new[] { "MetaDataCollections", "Lists", "Tables", "Columns" }));

		DataTable lists = await c.GetSchemaAsync("Tables", []);
		Assert.That(lists.Rows.Count, Is.EqualTo(5));
		Assert.That(lists.Rows.Cast<DataRow>().Single(m => (string) m["TABLE_NAME"] == "Documents")["TABLE_TYPE"], Is.EqualTo("DOCUMENT_LIBRARY"));
		Assert.That(lists.Rows.Cast<DataRow>().Single(m => (string) m["TABLE_NAME"] == "appdata")["TABLE_TYPE"], Is.EqualTo("SYSTEM"));

		DataTable one = c.GetSchema("Lists", ["tasks"]);
		Assert.That(one.Rows.Count, Is.EqualTo(1));

		DataTable col = c.GetSchema("Columns", ["Tasks", "status"]);
		Assert.That(col.Rows.Count, Is.EqualTo(1));
		Assert.That(col.Rows[0]["CHOICES"], Is.EqualTo("Open; Closed"));
		Assert.That(col.Rows[0]["IS_SYSTEM"], Is.EqualTo(false));
		Assert.That(c.GetSchema("Columns", ["Tasks", "_ModerationStatus"]).Rows[0]["IS_SYSTEM"], Is.EqualTo(true));

		Assert.That(c.GetSchema("Columns", ["nothing"]).Rows.Count, Is.Zero);
		Assert.That(() => c.GetSchema("Procedures"), Throws.ArgumentException);
	}


	/// <summary>Requests on a closed connection throw.</summary>
	[Test]
	public async Task Closed_Throws()
	{
		await using SharepointConnection c = _GraphData.CreateConnection(_GraphData.CreateHandler());

		Assert.That(async () => await c.GetListsAsync(), Throws.InvalidOperationException);
		await c.OpenAsync();
		await c.CloseAsync();
		Assert.That(async () => await c.GetColumnsAsync("Tasks"), Throws.InvalidOperationException);
	}


	/// <summary>ChangeDatabase switches the site.</summary>
	[Test]
	public async Task ChangeDatabase()
	{
		_FakeGraphHandler h = _GraphData.CreateHandler().Get("sites/contoso.sharepoint.com:/sites/other?", "{\"id\":\"contoso.sharepoint.com,9,9\",\"name\":\"other\",\"displayName\":\"Other\"}");
		await using SharepointConnection c = _GraphData.CreateConnection(h);

		c.ChangeDatabase("https://contoso.sharepoint.com/sites/test");
		await c.OpenAsync();
		await c.GetListsAsync();

		c.ChangeDatabase("https://contoso.sharepoint.com/sites/other");

		Assert.That(c.Database, Is.EqualTo("other"));
		Assert.That(c.DataSource, Is.EqualTo("https://contoso.sharepoint.com/sites/other"));
		Assert.That(async () => await c.GetListsAsync(), Throws.TypeOf<SharepointException>());
	}


	/// <summary>The factory creates the driver objects.</summary>
	[Test]
	public void Factory()
	{
		DbProviderFactory f = SharepointProviderFactory.Instance;

		Assert.That(f.CreateConnection(), Is.TypeOf<SharepointConnection>());
		Assert.That(f.CreateCommand(), Is.TypeOf<SharepointCommand>());
		Assert.That(f.CreateParameter(), Is.TypeOf<SharepointParameter>());
		Assert.That(f.CreateConnectionStringBuilder(), Is.TypeOf<SharepointConnectionStringBuilder>());
	}


	/// <summary>Parameters are found with and without prefix.</summary>
	[Test]
	public void Parameters()
	{
		SharepointCommand cmd = new("SELECT 1");
		cmd.Parameters.AddWithValue("@id", 3);
		cmd.Parameters.Add(new SharepointParameter(":name", "x"));

		Assert.That(cmd.Parameters.Contains("id"), Is.True);
		Assert.That(cmd.Parameters["name"].Value, Is.EqualTo("x"));
		Assert.That(cmd.Parameters.IndexOf("@name"), Is.EqualTo(1));
		Assert.That(() => cmd.ExecuteNonQuery(), Throws.TypeOf<InvalidOperationException>());
		Assert.That(() => cmd.CommandType = CommandType.StoredProcedure, Throws.TypeOf<NotSupportedException>());
	}
}
