namespace Robbiblubber.Data.SharepointTables;

using System.Text.Json.Nodes;



/// <summary>This class represents a request to Microsoft Graph.</summary>
internal sealed class _GraphRequest
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="method">HTTP method.</param>
	/// <param name="url">URL relative to the Graph endpoint (for example <c>sites/{id}/lists</c>) or absolute.</param>
	/// <param name="body">JSON body.</param>
	public _GraphRequest(HttpMethod method, string url, JsonNode? body = null)
	{
		Method = method;
		Url = url;
		Body = body;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the HTTP method.</summary>
	internal HttpMethod Method
	{
		get;
	}


	/// <summary>Gets the URL.</summary>
	internal string Url
	{
		get;
	}


	/// <summary>Gets the JSON body.</summary>
	internal JsonNode? Body
	{
		get;
	}


	/// <summary>Gets the additional headers.</summary>
	internal Dictionary<string, string> Headers
	{
		get;
	} = new(StringComparer.OrdinalIgnoreCase);
}
