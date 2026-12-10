namespace Robbiblubber.Data.SharepointTables;

using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;



/// <summary>This class sends requests to Microsoft Graph: authentication, retries for throttled requests, paging and batches.</summary>
internal sealed class _GraphClient: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of requests in a batch.</summary>
	private const int _BATCH_SIZE = 20;

	/// <summary>Maximum delay between retries in seconds.</summary>
	private const int _MAX_DELAY = 60;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared handler for all clients without own handler.</summary>
	private static readonly SocketsHttpHandler _SharedHandler = new()
	{
		PooledConnectionLifetime = TimeSpan.FromMinutes(5),
		AutomaticDecompression = System.Net.DecompressionMethods.All
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>HTTP client.</summary>
	private readonly HttpClient _Http;

	/// <summary>Token provider.</summary>
	private readonly ISharepointTokenProvider _Tokens;

	/// <summary>Scopes.</summary>
	private readonly IReadOnlyList<string> _Scopes;

	/// <summary>Number of retries.</summary>
	private readonly int _RetryCount;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="tokens">Token provider.</param>
	/// <param name="handler">HTTP message handler, or NULL for the shared handler.</param>
	public _GraphClient(SharepointConnectionStringBuilder settings, ISharepointTokenProvider tokens, HttpMessageHandler? handler)
	{
		_Http = new HttpClient((handler ?? _SharedHandler), false) { Timeout = TimeSpan.FromSeconds(settings.Timeout) };
		_Tokens = tokens;
		_Scopes = settings._ScopeList;
		_RetryCount = settings.RetryCount;
		BaseUri = new Uri(settings.GraphEndpoint);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a response.</summary>
	/// <param name="response">HTTP response.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the response.</returns>
	private static async Task<_GraphResponse> _ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
	{
		Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
		foreach(KeyValuePair<string, IEnumerable<string>> i in response.Headers) { headers[i.Key] = string.Join(",", i.Value); }
		foreach(KeyValuePair<string, IEnumerable<string>> i in response.Content.Headers) { headers[i.Key] = string.Join(",", i.Value); }
		if((response.Headers.RetryAfter?.Delta is TimeSpan d)) { headers["Retry-After"] = ((int) d.TotalSeconds).ToString(); }

		JsonElement? body = null;
		byte[] data = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
		if(data.Length > 0)
		{
			try
			{
				using JsonDocument doc = JsonDocument.Parse(data);
				body = doc.RootElement.Clone();
			}
			catch(JsonException) { body = null; }
		}
		return new _GraphResponse((int) response.StatusCode, body, headers);
	}


	/// <summary>Gets the delay before a retry.</summary>
	/// <param name="retryAfter">Delay requested by the server.</param>
	/// <param name="attempt">Number of the attempt, from 0.</param>
	/// <returns>Returns the delay.</returns>
	private static TimeSpan _GetDelay(TimeSpan? retryAfter, int attempt)
	{
		TimeSpan rval = (retryAfter ?? TimeSpan.FromSeconds(Math.Pow(2, attempt)));
		return ((rval.TotalSeconds > _MAX_DELAY) ? TimeSpan.FromSeconds(_MAX_DELAY) : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a URL.</summary>
	/// <param name="url">Relative or absolute URL.</param>
	/// <returns>Returns the absolute URL.</returns>
	private Uri _Resolve(string url)
	{
		if(Uri.TryCreate(url, UriKind.Absolute, out Uri? rval) && ((rval.Scheme == Uri.UriSchemeHttps) || (rval.Scheme == Uri.UriSchemeHttp))) { return rval; }
		return new Uri(BaseUri, url.TrimStart('/'));
	}


	/// <summary>Gets the URL of a request relative to the Graph endpoint, for batches.</summary>
	/// <param name="url">Relative or absolute URL.</param>
	/// <returns>Returns the relative URL with a leading slash.</returns>
	private string _GetBatchUrl(string url)
	{
		string abs = _Resolve(url).AbsoluteUri;
		string root = BaseUri.AbsoluteUri;
		return ("/" + (abs.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? abs[root.Length..] : url.TrimStart('/')));
	}


	/// <summary>Sends a request once.</summary>
	/// <param name="request">Request.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the response.</returns>
	private async Task<_GraphResponse> _SendOnceAsync(_GraphRequest request, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		string token = await _Tokens.GetTokenAsync(_Scopes, Interactive, cancellationToken).ConfigureAwait(false);

		using HttpRequestMessage msg = new(request.Method, _Resolve(request.Url));
		msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
		msg.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
		foreach(KeyValuePair<string, string> i in request.Headers) { msg.Headers.TryAddWithoutValidation(i.Key, i.Value); }
		if(request.Body is not null) { msg.Content = new StringContent(request.Body.ToJsonString(), Encoding.UTF8, "application/json"); }

		try
		{
			using HttpResponseMessage response = await _Http.SendAsync(msg, cancellationToken).ConfigureAwait(false);
			return await _ReadAsync(response, cancellationToken).ConfigureAwait(false);
		}
		catch(TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
		{
			throw new SharepointException("The request timed out.", ex);
		}
		catch(HttpRequestException ex) { throw new SharepointException("The request failed: " + ex.Message, ex); }
	}


	/// <summary>Sends one batch of at most <see cref="_BATCH_SIZE"/> requests, repeating throttled requests.</summary>
	/// <param name="requests">Requests.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the responses in the order of the requests.</returns>
	private async Task<_GraphResponse[]> _SendBatchAsync(IReadOnlyList<_GraphRequest> requests, CancellationToken cancellationToken)
	{
		_GraphResponse[] rval = new _GraphResponse[requests.Count];
		List<int> pending = Enumerable.Range(0, requests.Count).ToList();

		for(int attempt = 0; pending.Count > 0; attempt++)
		{
			JsonArray items = [];
			foreach(int i in pending)
			{
				JsonObject item = new() { ["id"] = i.ToString(), ["method"] = requests[i].Method.Method, ["url"] = _GetBatchUrl(requests[i].Url) };
				JsonObject headers = [];
				foreach(KeyValuePair<string, string> h in requests[i].Headers) { headers[h.Key] = h.Value; }
				if(requests[i].Body is not null)
				{
					headers["Content-Type"] = "application/json";
					item["body"] = requests[i].Body!.DeepClone();
				}
				if(headers.Count > 0) { item["headers"] = headers; }
				items.Add(item);
			}

			_GraphResponse batch = await SendAsync(new _GraphRequest(HttpMethod.Post, "$batch", new JsonObject() { ["requests"] = items }), cancellationToken).ConfigureAwait(false);
			if(!batch.IsSuccess) { throw batch._CreateException(); }

			TimeSpan? delay = null;
			List<int> retry = [];
			if((batch.Body is JsonElement b) && b.TryGetProperty("responses", out JsonElement responses) && (responses.ValueKind == JsonValueKind.Array))
			{
				foreach(JsonElement i in responses.EnumerateArray())
				{
					if((!int.TryParse(i.GetProperty("id").GetString(), out int n)) || (n < 0) || (n >= rval.Length)) { continue; }

					Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
					if(i.TryGetProperty("headers", out JsonElement h) && (h.ValueKind == JsonValueKind.Object))
					{
						foreach(JsonProperty j in h.EnumerateObject()) { headers[j.Name] = j.Value.ToString(); }
					}
					JsonElement? body = ((i.TryGetProperty("body", out JsonElement bd) && (bd.ValueKind != JsonValueKind.Null)) ? bd.Clone() : null);

					_GraphResponse r = new(i.GetProperty("status").GetInt32(), body, headers);
					rval[n] = r;
					if(r.IsTransient && (attempt < _RetryCount))
					{
						retry.Add(n);
						TimeSpan d = _GetDelay(r.RetryAfter, attempt);
						if((delay is null) || (d > delay)) { delay = d; }
					}
				}
			}

			foreach(int i in pending.Where(m => rval[m] is null)) { throw new SharepointException($"The batch response is missing request {i}."); }

			pending = retry;
			if(pending.Count > 0) { await Delay(delay ?? TimeSpan.Zero, cancellationToken).ConfigureAwait(false); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the Graph endpoint.</summary>
	internal Uri BaseUri
	{
		get;
	}


	/// <summary>Gets or sets if the token provider may ask the user to sign in.</summary>
	internal bool Interactive
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the delay function (replaced by tests).</summary>
	internal Func<TimeSpan, CancellationToken, Task> Delay
	{
		get; set;
	} = Task.Delay;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends a request; throttled and unavailable requests are repeated.</summary>
	/// <param name="request">Request.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the response; failed requests are returned, not thrown.</returns>
	/// <exception cref="SharepointException">Thrown when the request cannot be sent.</exception>
	internal async Task<_GraphResponse> SendAsync(_GraphRequest request, CancellationToken cancellationToken)
	{
		for(int attempt = 0; ; attempt++)
		{
			_GraphResponse rval = await _SendOnceAsync(request, cancellationToken).ConfigureAwait(false);
			if((!rval.IsTransient) || (attempt >= _RetryCount)) { return rval; }

			await Delay(_GetDelay(rval.RetryAfter, attempt), cancellationToken).ConfigureAwait(false);
		}
	}


	/// <summary>Gets a JSON object.</summary>
	/// <param name="url">URL.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the object.</returns>
	/// <exception cref="SharepointException">Thrown when the request fails.</exception>
	internal async Task<JsonElement> GetAsync(string url, CancellationToken cancellationToken)
	{
		_GraphResponse r = await SendAsync(new _GraphRequest(HttpMethod.Get, url), cancellationToken).ConfigureAwait(false);
		if(!r.IsSuccess) { throw r._CreateException(); }
		return (r.Body ?? default);
	}


	/// <summary>Gets the elements of a collection, following <c>@odata.nextLink</c>.</summary>
	/// <param name="url">URL.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the elements.</returns>
	/// <exception cref="SharepointException">Thrown when a request fails.</exception>
	internal async IAsyncEnumerable<JsonElement> GetCollectionAsync(string url, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		string? next = url;
		while(next is not null)
		{
			JsonElement page = await GetAsync(next, cancellationToken).ConfigureAwait(false);
			next = null;
			if(page.ValueKind != JsonValueKind.Object) { yield break; }

			if(page.TryGetProperty("value", out JsonElement v) && (v.ValueKind == JsonValueKind.Array))
			{
				foreach(JsonElement i in v.EnumerateArray()) { yield return i; }
			}
			if(page.TryGetProperty("@odata.nextLink", out JsonElement n) && (n.ValueKind == JsonValueKind.String)) { next = n.GetString(); }
		}
	}


	/// <summary>Sends requests in batches of <see cref="_BATCH_SIZE"/>; throttled requests in a batch are repeated.</summary>
	/// <param name="requests">Requests.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the responses in the order of the requests; failed requests are returned, not thrown.</returns>
	/// <exception cref="SharepointException">Thrown when a batch cannot be sent.</exception>
	internal async Task<IReadOnlyList<_GraphResponse>> BatchAsync(IReadOnlyList<_GraphRequest> requests, CancellationToken cancellationToken)
	{
		List<_GraphResponse> rval = new(requests.Count);
		for(int i = 0; i < requests.Count; i += _BATCH_SIZE)
		{
			rval.AddRange(await _SendBatchAsync(requests.Skip(i).Take(_BATCH_SIZE).ToList(), cancellationToken).ConfigureAwait(false));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		_Http.Dispose();
	}
}
