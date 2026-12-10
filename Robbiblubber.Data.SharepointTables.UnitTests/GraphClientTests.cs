namespace Robbiblubber.Data.SharepointTables.UnitTests;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests the HTTP layer of the driver (<c>_GraphClient</c>).</summary>
[TestFixture]
public class GraphClientTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Delays requested by the client.</summary>
	private readonly List<TimeSpan> _Delays = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a client.</summary>
	/// <param name="handler">Handler.</param>
	/// <param name="tokens">Token provider.</param>
	/// <param name="retries">Number of retries.</param>
	/// <returns>Returns the client.</returns>
	private _GraphClient _CreateClient(_FakeGraphHandler handler, _FakeTokenProvider? tokens = null, int retries = 5)
	{
		SharepointConnectionStringBuilder s = new(_GraphData.CONNECTION_STRING) { RetryCount = retries };
		return new _GraphClient(s, (tokens ?? new _FakeTokenProvider()), handler)
		{
			Delay = (d, _) =>
			{
				_Delays.Add(d);
				return Task.CompletedTask;
			}
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resets the delays.</summary>
	[SetUp]
	public void SetUp()
	{
		_Delays.Clear();
	}


	/// <summary>Requests carry the bearer token and are resolved against the endpoint.</summary>
	[Test]
	public async Task Get_Token()
	{
		_FakeGraphHandler h = new _FakeGraphHandler().Get("sites/x", "{\"id\":\"x\"}");
		_FakeTokenProvider t = new();
		using _GraphClient c = _CreateClient(h, t);
		c.Interactive = false;

		JsonElement r = await c.GetAsync("sites/x", default);

		Assert.That(r.GetProperty("id").GetString(), Is.EqualTo("x"));
		Assert.That(h.Requests[0].PathAndQuery, Is.EqualTo("/v1.0/sites/x"));
		Assert.That(h.Requests[0].Authorization, Is.EqualTo("Bearer token-1"));
		Assert.That(t.LastInteractive, Is.False);
		Assert.That(t.LastScopes, Is.EqualTo(new[] { "https://graph.microsoft.com/.default" }));
	}


	/// <summary>Collections follow <c>@odata.nextLink</c>.</summary>
	[Test]
	public async Task Collection_Paging()
	{
		_FakeGraphHandler h = new _FakeGraphHandler().Get("items?page=2", "{\"value\":[{\"n\":3}]}")
													 .Get("items", "{\"value\":[{\"n\":1},{\"n\":2}],\"@odata.nextLink\":\"https://graph.microsoft.com/v1.0/items?page=2\"}");
		using _GraphClient c = _CreateClient(h);

		List<int> rval = [];
		await foreach(JsonElement i in c.GetCollectionAsync("items", default)) { rval.Add(i.GetProperty("n").GetInt32()); }

		Assert.That(rval, Is.EqualTo(new[] { 1, 2, 3 }));
		Assert.That(h.Requests, Has.Count.EqualTo(2));
	}


	/// <summary>Throttled requests are repeated after the delay of the server.</summary>
	[Test]
	public async Task Retry_Throttled()
	{
		int n = 0;
		_FakeGraphHandler h = new _FakeGraphHandler().On(_ => true, _ => ((++n < 3) ? _FakeGraphHandler.Json(429, "{}", "Retry-After", "7") : _FakeGraphHandler.Json(200, "{\"ok\":true}")));
		using _GraphClient c = _CreateClient(h);

		JsonElement r = await c.GetAsync("x", default);

		Assert.That(r.GetProperty("ok").GetBoolean(), Is.True);
		Assert.That(h.Requests, Has.Count.EqualTo(3));
		Assert.That(_Delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(7) }));
	}


	/// <summary>Without Retry-After the delay grows exponentially; after the retries the error is thrown.</summary>
	[Test]
	public async Task Retry_GivesUp()
	{
		_FakeGraphHandler h = new _FakeGraphHandler().On(_ => true, _ => _FakeGraphHandler.Json(503, "{\"error\":{\"code\":\"serviceNotAvailable\",\"message\":\"Busy\"}}"));
		using _GraphClient c = _CreateClient(h, retries: 3);

		SharepointException ex = (await Assert.ThrowsAsync<SharepointException>(async () => await c.GetAsync("x", default)))!;

		Assert.That(h.Requests, Has.Count.EqualTo(4));
		Assert.That(_Delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }));
		Assert.That(ex.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
		Assert.That(ex.IsTransient, Is.True);
	}


	/// <summary>Errors of Graph become exceptions with code and request ID.</summary>
	[Test]
	public async Task Error_Mapping()
	{
		_FakeGraphHandler h = new _FakeGraphHandler().On(_ => true, _ => _FakeGraphHandler.Json(404, "{\"error\":{\"code\":\"itemNotFound\",\"message\":\"Site not found\",\"innerError\":{\"request-id\":\"r-1\"}}}"));
		using _GraphClient c = _CreateClient(h);

		SharepointException ex = (await Assert.ThrowsAsync<SharepointException>(async () => await c.GetAsync("x", default)))!;

		Assert.That(ex.Message, Is.EqualTo("Site not found (itemNotFound, HTTP 404)"));
		Assert.That(ex.Code, Is.EqualTo("itemNotFound"));
		Assert.That(ex.RequestId, Is.EqualTo("r-1"));
		Assert.That(ex.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		Assert.That(ex.IsTransient, Is.False);
		Assert.That(_Delays, Is.Empty);
	}


	/// <summary>Batches hold at most 20 requests; responses are assigned by ID, whatever their order.</summary>
	[Test]
	public async Task Batch_Chunks()
	{
		List<int> sizes = [];
		_FakeGraphHandler h = new _FakeGraphHandler().On(m => (m.Method == "POST") && (m.PathAndQuery == "/v1.0/$batch"), m =>
		{
			JsonArray requests = JsonNode.Parse(m.Body!)!["requests"]!.AsArray();
			sizes.Add(requests.Count);
			JsonArray responses = [];
			foreach(JsonNode? i in requests.Reverse())
			{
				responses.Add(new JsonObject() { ["id"] = i!["id"]!.GetValue<string>(), ["status"] = 200, ["body"] = new JsonObject() { ["url"] = i["url"]!.GetValue<string>() } });
			}
			return _FakeGraphHandler.Json(200, new JsonObject() { ["responses"] = responses }.ToJsonString());
		});
		using _GraphClient c = _CreateClient(h);

		List<_GraphRequest> list = Enumerable.Range(0, 45).Select(m => new _GraphRequest(HttpMethod.Get, "items/" + m)).ToList();
		IReadOnlyList<_GraphResponse> r = await c.BatchAsync(list, default);

		Assert.That(sizes, Is.EqualTo(new[] { 20, 20, 5 }));
		Assert.That(r.Select(m => m.Body!.Value.GetProperty("url").GetString()), Is.EqualTo(Enumerable.Range(0, 45).Select(m => "/items/" + m)));
	}


	/// <summary>Throttled requests of a batch are sent again in the next batch; bodies and headers are passed.</summary>
	[Test]
	public async Task Batch_Retry()
	{
		List<JsonArray> batches = [];
		_FakeGraphHandler h = new _FakeGraphHandler().On(m => m.PathAndQuery == "/v1.0/$batch", m =>
		{
			JsonArray requests = JsonNode.Parse(m.Body!)!["requests"]!.AsArray();
			batches.Add(requests);
			JsonArray responses = [];
			foreach(JsonNode? i in requests)
			{
				string id = i!["id"]!.GetValue<string>();
				if((id == "1") && (batches.Count == 1))
				{
					responses.Add(new JsonObject() { ["id"] = id, ["status"] = 429, ["headers"] = new JsonObject() { ["Retry-After"] = "2" } });
				}
				else { responses.Add(new JsonObject() { ["id"] = id, ["status"] = 201, ["headers"] = new JsonObject() { ["ETag"] = "\"e" + id + "\"" }, ["body"] = new JsonObject() { ["id"] = id } }); }
			}
			return _FakeGraphHandler.Json(200, new JsonObject() { ["responses"] = responses }.ToJsonString());
		});
		using _GraphClient c = _CreateClient(h);

		_GraphRequest post = new(HttpMethod.Post, "sites/s/lists/l/items", new JsonObject() { ["fields"] = new JsonObject() { ["Title"] = "x" } });
		post.Headers["Prefer"] = "return=minimal";
		IReadOnlyList<_GraphResponse> r = await c.BatchAsync([new _GraphRequest(HttpMethod.Get, "a"), post, new _GraphRequest(HttpMethod.Get, "c")], default);

		Assert.That(batches, Has.Count.EqualTo(2));
		Assert.That(batches[1].Select(m => m!["id"]!.GetValue<string>()), Is.EqualTo(new[] { "1" }));
		Assert.That(batches[1][0]!["body"]!["fields"]!["Title"]!.GetValue<string>(), Is.EqualTo("x"));
		Assert.That(batches[1][0]!["headers"]!["Content-Type"]!.GetValue<string>(), Is.EqualTo("application/json"));
		Assert.That(batches[1][0]!["headers"]!["Prefer"]!.GetValue<string>(), Is.EqualTo("return=minimal"));
		Assert.That(batches[1][0]!["url"]!.GetValue<string>(), Is.EqualTo("/sites/s/lists/l/items"));
		Assert.That(_Delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(2) }));
		Assert.That(r.Select(m => m.Status), Is.EqualTo(new[] { 201, 201, 201 }));
		Assert.That(r[1].ETag, Is.EqualTo("\"e1\""));
	}


	/// <summary>A failed batch request throws.</summary>
	[Test]
	public void Batch_Failed()
	{
		_FakeGraphHandler h = new _FakeGraphHandler().On(_ => true, _ => _FakeGraphHandler.Json(400, "{\"error\":{\"code\":\"BadRequest\",\"message\":\"Invalid batch\"}}"));
		using _GraphClient c = _CreateClient(h);

		Assert.That(async () => await c.BatchAsync([new _GraphRequest(HttpMethod.Get, "a")], default), Throws.TypeOf<SharepointException>().With.Property("Code").EqualTo("BadRequest"));
	}
}
