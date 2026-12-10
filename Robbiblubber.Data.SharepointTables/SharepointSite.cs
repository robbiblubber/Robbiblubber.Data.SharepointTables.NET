namespace Robbiblubber.Data.SharepointTables;

using System.Text.Json;



/// <summary>This class describes a SharePoint site.</summary>
public sealed class SharepointSite
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="id">Graph site ID.</param>
	/// <param name="name">URL name.</param>
	/// <param name="displayName">Display name.</param>
	/// <param name="description">Description.</param>
	/// <param name="webUrl">URL.</param>
	public SharepointSite(string id, string name, string displayName, string? description, string? webUrl)
	{
		Id = id;
		Name = name;
		DisplayName = displayName;
		Description = description;
		WebUrl = webUrl;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a site from a Graph object.</summary>
	/// <param name="json">Graph object.</param>
	/// <returns>Returns the site.</returns>
	internal static SharepointSite _FromJson(JsonElement json)
	{
		string id = _Json.GetString(json, "id") ?? string.Empty;
		string name = (_Json.GetString(json, "name") ?? string.Empty);
		string display = (_Json.GetString(json, "displayName") ?? name);
		return new SharepointSite(id, name, display, _Json.GetString(json, "description"), _Json.GetString(json, "webUrl"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the Graph site ID (<c>host,site collection ID,web ID</c>).</summary>
	public string Id
	{
		get;
	}


	/// <summary>Gets the URL name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the display name.</summary>
	public string DisplayName
	{
		get;
	}


	/// <summary>Gets the description.</summary>
	public string? Description
	{
		get;
	}


	/// <summary>Gets the URL.</summary>
	public string? WebUrl
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return DisplayName;
	}
}
