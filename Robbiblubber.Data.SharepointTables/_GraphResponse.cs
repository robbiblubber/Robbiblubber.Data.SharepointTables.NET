namespace Robbiblubber.Data.SharepointTables;

using System.Net;
using System.Text.Json;



/// <summary>This class represents a response of Microsoft Graph.</summary>
internal sealed class _GraphResponse
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="status">HTTP status code.</param>
	/// <param name="body">JSON body.</param>
	/// <param name="headers">Headers.</param>
	public _GraphResponse(int status, JsonElement? body, IReadOnlyDictionary<string, string> headers)
	{
		Status = status;
		Body = body;
		Headers = headers;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the HTTP status code.</summary>
	internal int Status
	{
		get;
	}


	/// <summary>Gets the JSON body, if any.</summary>
	internal JsonElement? Body
	{
		get;
	}


	/// <summary>Gets the headers (case-insensitive).</summary>
	internal IReadOnlyDictionary<string, string> Headers
	{
		get;
	}


	/// <summary>Gets if the request succeeded.</summary>
	internal bool IsSuccess
	{
		get { return ((Status >= 200) && (Status < 300)); }
	}


	/// <summary>Gets if the request can be repeated later (throttled or unavailable).</summary>
	internal bool IsTransient
	{
		get { return ((Status == 429) || (Status == 503) || (Status == 504)); }
	}


	/// <summary>Gets the ETag from the header or the body, if any.</summary>
	internal string? ETag
	{
		get
		{
			if(Headers.TryGetValue("ETag", out string? rval)) { return rval; }
			if((Body is JsonElement b) && (b.ValueKind == JsonValueKind.Object) && b.TryGetProperty("@odata.etag", out JsonElement e)) { return e.GetString(); }
			return null;
		}
	}


	/// <summary>Gets the delay requested by the server, if any.</summary>
	internal TimeSpan? RetryAfter
	{
		get
		{
			if(Headers.TryGetValue("Retry-After", out string? v) && int.TryParse(v, out int s) && (s >= 0)) { return TimeSpan.FromSeconds(s); }
			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the exception for a failed request.</summary>
	/// <returns>Returns the exception.</returns>
	internal SharepointException _CreateException()
	{
		string? code = null, message = null, requestId = null;
		if((Body is JsonElement b) && (b.ValueKind == JsonValueKind.Object) && b.TryGetProperty("error", out JsonElement e) && (e.ValueKind == JsonValueKind.Object))
		{
			if(e.TryGetProperty("code", out JsonElement c) && (c.ValueKind == JsonValueKind.String)) { code = c.GetString(); }
			if(e.TryGetProperty("message", out JsonElement m) && (m.ValueKind == JsonValueKind.String)) { message = m.GetString(); }
			if(e.TryGetProperty("innerError", out JsonElement i) && (i.ValueKind == JsonValueKind.Object) &&
			   i.TryGetProperty("request-id", out JsonElement r) && (r.ValueKind == JsonValueKind.String)) { requestId = r.GetString(); }
		}
		if((requestId is null) && Headers.TryGetValue("request-id", out string? h)) { requestId = h; }
		if(string.IsNullOrWhiteSpace(message)) { message = ((HttpStatusCode) Status).ToString(); }

		string text = (message + " (" + ((code is null) ? string.Empty : (code + ", ")) + "HTTP " + Status + ")");
		return new SharepointException(text, (HttpStatusCode) Status, code, requestId);
	}
}
