namespace Robbiblubber.Data.SharepointTables;

using System.Text.Json;



/// <summary>This class describes a column of a SharePoint list.</summary>
/// <remarks><para>In SQL the column is addressed by its internal name (<see cref="Name"/>), which Graph uses for the values of
///          items; the display name is shown as description.</para>
///          <para>Lookup and person columns are values of type <see cref="int"/> (the ID of the referenced item or user).</para></remarks>
public sealed class SharepointColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column types by Graph type name.</summary>
	private static readonly Dictionary<string, SharepointColumnType> _Types = new(StringComparer.OrdinalIgnoreCase)
	{
		["text"] = SharepointColumnType.TEXT, ["note"] = SharepointColumnType.NOTE, ["number"] = SharepointColumnType.NUMBER,
		["currency"] = SharepointColumnType.CURRENCY, ["dateTime"] = SharepointColumnType.DATE_TIME, ["boolean"] = SharepointColumnType.BOOLEAN,
		["choice"] = SharepointColumnType.CHOICE, ["multichoice"] = SharepointColumnType.MULTI_CHOICE, ["lookup"] = SharepointColumnType.LOOKUP,
		["user"] = SharepointColumnType.PERSON, ["url"] = SharepointColumnType.HYPERLINK, ["calculated"] = SharepointColumnType.CALCULATED,
		["term"] = SharepointColumnType.TERM, ["multiterm"] = SharepointColumnType.MULTI_TERM, ["location"] = SharepointColumnType.LOCATION,
		["geolocation"] = SharepointColumnType.GEOLOCATION, ["thumbnail"] = SharepointColumnType.THUMBNAIL,
		["approvalStatus"] = SharepointColumnType.APPROVAL_STATUS
	};



	/// <summary>Internal names of system columns.</summary>
	private static readonly HashSet<string> _SystemNames = new(StringComparer.OrdinalIgnoreCase)
	{
		"LinkTitle", "LinkTitleNoMenu", "LinkTitle2", "LinkFilename", "LinkFilenameNoMenu", "Edit", "DocIcon", "SelectTitle", "ItemChildCount",
		"FolderChildCount", "AppAuthor", "AppEditor", "ComplianceAssetId", "ContentType", "ContentTypeId", "Attachments", "Created", "Modified",
		"Author", "Editor", "FileRef", "FileDirRef", "File_x0020_Type", "GUID", "UniqueId", "Order", "WorkflowVersion", "WorkflowInstanceID",
		"InstanceID", "MetaInfo", "Restricted", "OriginatorId", "NoExecute", "ContentVersion", "AccessPolicy", "BSN", "SMTotalSize",
		"SMLastModifiedDate", "SMTotalFileStreamSize", "SMTotalFileCount", "ServerUrl", "EncodedAbsUrl", "BaseName", "PermMask", "HTML_x0020_File_x0020_Type",
		"FSObjType", "SortBehavior", "ProgId", "ScopeId", "Last_x0020_Modified", "Created_x0020_Date", "owshiddenversion", "CheckoutUser", "CheckedOutUserId",
		"IsCheckedoutToLocal", "CheckedOutTitle", "VirusStatus", "ParentVersionString", "ParentLeafName", "SyncClientId", "Combine", "RepairDocument"
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Internal name.</param>
	/// <param name="displayName">Display name.</param>
	/// <param name="type">Column type.</param>
	/// <param name="clrType">Type of the values.</param>
	public SharepointColumn(string name, string displayName, SharepointColumnType type, Type clrType)
	{
		Name = name;
		DisplayName = displayName;
		Type = type;
		ClrType = clrType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a column from a Graph object.</summary>
	/// <param name="json">Graph object.</param>
	/// <param name="ordinal">Position in the list.</param>
	/// <returns>Returns the column.</returns>
	internal static SharepointColumn _FromJson(JsonElement json, int ordinal)
	{
		string name = (_Json.GetString(json, "name") ?? string.Empty);
		SharepointColumnType type = _GetType(json, name);
		bool key = (type == SharepointColumnType.COUNTER);
		bool system = ((!key) && (_SystemNames.Contains(name) || name.StartsWith('_') ||
								  string.Equals(_Json.GetString(json, "columnGroup"), "_Hidden", StringComparison.OrdinalIgnoreCase) || _Json.GetBool(json, "hidden")));
		bool fixedReadOnly = (key || (type == SharepointColumnType.CALCULATED) || (type == SharepointColumnType.COMPUTED) ||
							  name.Equals("Attachments", StringComparison.OrdinalIgnoreCase) || name.Equals("ContentType", StringComparison.OrdinalIgnoreCase));

		JsonElement text = (_Json.Get(json, "text") ?? default);
		JsonElement choice = (_Json.Get(json, "choice") ?? default);
		JsonElement lookup = (_Json.Get(json, "lookup") ?? default);
		JsonElement calculated = (_Json.Get(json, "calculated") ?? default);
		JsonElement defaultValue = (_Json.Get(json, "defaultValue") ?? default);
		JsonElement dateTime = (_Json.Get(json, "dateTime") ?? default);

		List<string> choices = [];
		if((_Json.Get(choice, "choices") is JsonElement c) && (c.ValueKind == JsonValueKind.Array))
		{
			foreach(JsonElement i in c.EnumerateArray()) { if(i.GetString() is string s) { choices.Add(s); } }
		}

		return new SharepointColumn(name, (_Json.GetString(json, "displayName") ?? name), type, _GetClrType(type, _Json.GetString(calculated, "outputType")))
		{
			Id = _Json.GetString(json, "id"),
			Ordinal = ordinal,
			Description = _Json.GetString(json, "description"),
			Group = _Json.GetString(json, "columnGroup"),
			IsKey = key,
			IsRequired = (key || _Json.GetBool(json, "required")),
			IsReadOnly = (fixedReadOnly || _Json.GetBool(json, "readOnly")),
			IsSystem = system,
			IsHidden = _Json.GetBool(json, "hidden"),
			IsIndexed = (key || _Json.GetBool(json, "indexed")),
			IsUnique = (key || _Json.GetBool(json, "enforceUniqueValues")),
			MaxLength = _Json.GetInt(text, "maxLength"),
			IsDateOnly = string.Equals(_Json.GetString(dateTime, "format"), "dateOnly", StringComparison.OrdinalIgnoreCase),
			DefaultValue = (_Json.GetString(defaultValue, "value") ?? _Json.GetString(defaultValue, "formula")),
			Choices = choices,
			AllowsMultipleValues = ((type == SharepointColumnType.MULTI_CHOICE) || (type == SharepointColumnType.MULTI_LOOKUP) ||
									(type == SharepointColumnType.MULTI_PERSON) || (type == SharepointColumnType.MULTI_TERM)),
			LookupListId = _Json.GetString(lookup, "listId"),
			LookupColumnName = _Json.GetString(lookup, "columnName"),
			Formula = _Json.GetString(calculated, "formula")
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines the column type.</summary>
	/// <param name="json">Graph object.</param>
	/// <param name="name">Internal name.</param>
	/// <returns>Returns the type.</returns>
	private static SharepointColumnType _GetType(JsonElement json, string name)
	{
		if(name.Equals("ID", StringComparison.OrdinalIgnoreCase)) { return SharepointColumnType.COUNTER; }

		if(_Json.Get(json, "text") is JsonElement t) { return (_Json.GetBool(t, "allowMultipleLines") ? SharepointColumnType.NOTE : SharepointColumnType.TEXT); }
		if(_Json.Get(json, "lookup") is JsonElement l)
		{
			if(string.IsNullOrEmpty(_Json.GetString(l, "listId"))) { return SharepointColumnType.COMPUTED; }
			return (_Json.GetBool(l, "allowMultipleValues") ? SharepointColumnType.MULTI_LOOKUP : SharepointColumnType.LOOKUP);
		}
		if(_Json.Get(json, "personOrGroup") is JsonElement p) { return (_Json.GetBool(p, "allowMultipleSelection") ? SharepointColumnType.MULTI_PERSON : SharepointColumnType.PERSON); }
		if(_Json.Get(json, "term") is JsonElement m) { return (_Json.GetBool(m, "allowMultipleValues") ? SharepointColumnType.MULTI_TERM : SharepointColumnType.TERM); }
		if(_Json.Get(json, "hyperlinkOrPicture") is JsonElement h) { return (_Json.GetBool(h, "isPicture") ? SharepointColumnType.PICTURE : SharepointColumnType.HYPERLINK); }

		if((_Json.GetString(json, "type") is string s) && _Types.TryGetValue(s, out SharepointColumnType rval))
		{
			if((rval == SharepointColumnType.LOOKUP) && (_Json.Get(json, "personOrGroup") is not null)) { return SharepointColumnType.PERSON; }
			return rval;
		}

		if(_Json.Get(json, "choice") is JsonElement c)
		{
			return (string.Equals(_Json.GetString(c, "displayAs"), "checkBoxes", StringComparison.OrdinalIgnoreCase) ? SharepointColumnType.MULTI_CHOICE : SharepointColumnType.CHOICE);
		}
		if(_Json.Get(json, "number") is not null) { return SharepointColumnType.NUMBER; }
		if(_Json.Get(json, "currency") is not null) { return SharepointColumnType.CURRENCY; }
		if(_Json.Get(json, "dateTime") is not null) { return SharepointColumnType.DATE_TIME; }
		if(_Json.Get(json, "boolean") is not null) { return SharepointColumnType.BOOLEAN; }
		if(_Json.Get(json, "calculated") is not null) { return SharepointColumnType.CALCULATED; }
		if(_Json.Get(json, "geolocation") is not null) { return SharepointColumnType.GEOLOCATION; }
		if(_Json.Get(json, "thumbnail") is not null) { return SharepointColumnType.THUMBNAIL; }
		if(_Json.Get(json, "contentApprovalStatus") is not null) { return SharepointColumnType.APPROVAL_STATUS; }

		if(name.Equals("Attachments", StringComparison.OrdinalIgnoreCase)) { return SharepointColumnType.BOOLEAN; }
		if(name.Equals("ContentType", StringComparison.OrdinalIgnoreCase)) { return SharepointColumnType.TEXT; }
		if(_Json.GetBool(json, "readOnly")) { return SharepointColumnType.COMPUTED; }
		return SharepointColumnType.UNKNOWN;
	}


	/// <summary>Gets the type of the values of a column type.</summary>
	/// <param name="type">Column type.</param>
	/// <param name="outputType">Output type of a calculated column.</param>
	/// <returns>Returns the type.</returns>
	private static Type _GetClrType(SharepointColumnType type, string? outputType)
	{
		switch(type)
		{
			case SharepointColumnType.NUMBER: return typeof(double);
			case SharepointColumnType.CURRENCY: return typeof(decimal);
			case SharepointColumnType.DATE_TIME: return typeof(DateTime);
			case SharepointColumnType.BOOLEAN: return typeof(bool);
			case SharepointColumnType.LOOKUP: case SharepointColumnType.PERSON: case SharepointColumnType.COUNTER: return typeof(int);
			case SharepointColumnType.CALCULATED:
				switch(outputType?.ToLowerInvariant())
				{
					case "number": return typeof(double);
					case "currency": return typeof(decimal);
					case "datetime": return typeof(DateTime);
					case "boolean": return typeof(bool);
				}
				return typeof(string);
		}
		return typeof(string);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of this column with another type (for types that are only recognized by their values).</summary>
	/// <param name="type">Column type.</param>
	/// <returns>Returns the copy.</returns>
	internal SharepointColumn _Retype(SharepointColumnType type)
	{
		return new SharepointColumn(Name, DisplayName, type, _GetClrType(type, null))
		{
			Id = Id, Ordinal = Ordinal, Description = Description, Group = Group, IsKey = IsKey, IsRequired = IsRequired, IsReadOnly = IsReadOnly,
			IsSystem = IsSystem, IsHidden = IsHidden, IsIndexed = IsIndexed, IsUnique = IsUnique, MaxLength = MaxLength, IsDateOnly = IsDateOnly, DefaultValue = DefaultValue,
			Choices = Choices, AllowsMultipleValues = AllowsMultipleValues, LookupListId = LookupListId, LookupColumnName = LookupColumnName, Formula = Formula
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column ID, if any.</summary>
	public string? Id
	{
		get; init;
	}


	/// <summary>Gets the internal name (the column name in SQL).</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the display name.</summary>
	public string DisplayName
	{
		get;
	}


	/// <summary>Gets the position in the list, from 0.</summary>
	public int Ordinal
	{
		get; init;
	}


	/// <summary>Gets the column type.</summary>
	public SharepointColumnType Type
	{
		get;
	}


	/// <summary>Gets the name of the data type, for example <c>text</c> or <c>multi_choice</c>.</summary>
	public string DataTypeName
	{
		get { return Type.ToString().ToLowerInvariant(); }
	}


	/// <summary>Gets the type of the values.</summary>
	public Type ClrType
	{
		get;
	}


	/// <summary>Gets the description.</summary>
	public string? Description
	{
		get; init;
	}


	/// <summary>Gets the column group.</summary>
	public string? Group
	{
		get; init;
	}


	/// <summary>Gets if the column is the key (<c>ID</c>).</summary>
	public bool IsKey
	{
		get; init;
	}


	/// <summary>Gets if a value is required.</summary>
	public bool IsRequired
	{
		get; init;
	}


	/// <summary>Gets if the column is read-only.</summary>
	public bool IsReadOnly
	{
		get; init;
	}


	/// <summary>Gets if the column is hidden.</summary>
	public bool IsHidden
	{
		get; init;
	}


	/// <summary>Gets if the column is a system column of SharePoint (not created by the user); <c>SELECT *</c> leaves it
	///          out.</summary>
	public bool IsSystem
	{
		get; init;
	}


	/// <summary>Gets if the column is indexed (needed for filters on large lists).</summary>
	public bool IsIndexed
	{
		get; init;
	}


	/// <summary>Gets if values must be unique.</summary>
	public bool IsUnique
	{
		get; init;
	}


	/// <summary>Gets the maximum length of text, if any.</summary>
	public int? MaxLength
	{
		get; init;
	}


	/// <summary>Gets if a date column shows only the date, without time.</summary>
	public bool IsDateOnly
	{
		get; init;
	}


	/// <summary>Gets the default value or formula, if any.</summary>
	public string? DefaultValue
	{
		get; init;
	}


	/// <summary>Gets the choices of a choice column.</summary>
	public IReadOnlyList<string> Choices
	{
		get; init;
	} = [];


	/// <summary>Gets if the column holds several values.</summary>
	public bool AllowsMultipleValues
	{
		get; init;
	}


	/// <summary>Gets the ID of the list a lookup column refers to, if any.</summary>
	public string? LookupListId
	{
		get; init;
	}


	/// <summary>Gets the column of the list a lookup column shows, if any.</summary>
	public string? LookupColumnName
	{
		get; init;
	}


	/// <summary>Gets the formula of a calculated column, if any.</summary>
	public string? Formula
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
