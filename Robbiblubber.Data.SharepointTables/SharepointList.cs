namespace Robbiblubber.Data.SharepointTables;

using System.Text.Json;



/// <summary>This class describes a SharePoint list or document library.</summary>
/// <remarks>In SQL the list is addressed by its display name (<see cref="Name"/>).</remarks>
public sealed class SharepointList
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="id">List ID.</param>
	/// <param name="name">Display name.</param>
	/// <param name="urlName">URL name.</param>
	public SharepointList(string id, string name, string urlName)
	{
		Id = id;
		Name = name;
		UrlName = urlName;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a list from a Graph object.</summary>
	/// <param name="json">Graph object.</param>
	/// <returns>Returns the list.</returns>
	internal static SharepointList _FromJson(JsonElement json)
	{
		string url = (_Json.GetString(json, "name") ?? string.Empty);
		JsonElement l = (_Json.Get(json, "list") ?? default);

		return new SharepointList((_Json.GetString(json, "id") ?? string.Empty), (_Json.GetString(json, "displayName") ?? url), url)
		{
			Description = _Json.GetString(json, "description"),
			WebUrl = _Json.GetString(json, "webUrl"),
			Created = _Json.GetDate(json, "createdDateTime"),
			LastModified = _Json.GetDate(json, "lastModifiedDateTime"),
			IsSystem = (_Json.Get(json, "system") is not null),
			Template = (_Json.GetString(l, "template") ?? string.Empty),
			IsHidden = _Json.GetBool(l, "hidden"),
			ContentTypesEnabled = _Json.GetBool(l, "contentTypesEnabled")
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the list ID.</summary>
	public string Id
	{
		get;
	}


	/// <summary>Gets the display name (the table name in SQL).</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the URL name.</summary>
	public string UrlName
	{
		get;
	}


	/// <summary>Gets the description.</summary>
	public string? Description
	{
		get; init;
	}


	/// <summary>Gets the template, for example <c>genericList</c> or <c>documentLibrary</c>.</summary>
	public string Template
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets if the list is a document library.</summary>
	public bool IsDocumentLibrary
	{
		get { return Template.Equals("documentLibrary", StringComparison.OrdinalIgnoreCase); }
	}


	/// <summary>Gets if the list is hidden.</summary>
	public bool IsHidden
	{
		get; init;
	}


	/// <summary>Gets if the list is a system list.</summary>
	public bool IsSystem
	{
		get; init;
	}


	/// <summary>Gets if content types are enabled.</summary>
	public bool ContentTypesEnabled
	{
		get; init;
	}


	/// <summary>Gets the time of creation in UTC.</summary>
	public DateTime? Created
	{
		get; init;
	}


	/// <summary>Gets the time of the last change in UTC.</summary>
	public DateTime? LastModified
	{
		get; init;
	}


	/// <summary>Gets the URL.</summary>
	public string? WebUrl
	{
		get; init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
