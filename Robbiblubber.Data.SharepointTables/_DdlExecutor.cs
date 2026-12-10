namespace Robbiblubber.Data.SharepointTables;

using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;



/// <summary>This class executes <c>CREATE TABLE</c>, <c>ALTER TABLE</c> and <c>DROP TABLE</c>.</summary>
/// <remarks><para><c>CREATE TABLE</c> creates a list from the template <c>genericList</c>; the list always has the columns <c>ID</c>
///          and <c>Title</c>. A definition of <c>Title</c> (type <c>TEXT</c>) changes that column after the list has been
///          created.</para>
///          <para>Lookup columns refer to a list by name, URL name or ID and to a column by internal or display name; the default is
///          <c>Title</c>. <c>UNIQUE</c> also indexes the column, as SharePoint requires.</para>
///          <para>The cached lists and columns of the connection are discarded after each statement.</para>
///          <para>Graph needs the permission to manage lists (<c>Sites.Manage.All</c>, or the role <c>manage</c> with
///          <c>Sites.Selected</c>).</para></remarks>
internal static class _DdlExecutor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Internal name of the title column.</summary>
	private const string _TITLE = "Title";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement.</summary>
	/// <param name="connection">Open connection.</param>
	/// <param name="ddl">Statement.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the list that has been created, changed or dropped.</returns>
	/// <exception cref="SharepointException">Thrown when the statement is invalid or a request fails.</exception>
	internal static async Task<SharepointList> ExecuteAsync(SharepointConnection connection, _SqlDdl ddl, IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
	{
		try
		{
			return ddl switch
			{
				_SqlDdl._CreateTable c => await _CreateAsync(connection, c, parameters, cancellationToken).ConfigureAwait(false),
				_SqlDdl._AlterTable a => await _AlterAsync(connection, a, parameters, cancellationToken).ConfigureAwait(false),
				_SqlDdl._DropTable d => await _DropAsync(connection, d, cancellationToken).ConfigureAwait(false),
				_ => throw new NotSupportedException()
			};
		}
		finally { connection.ClearCache(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an error at a position.</summary>
	/// <param name="message">Message.</param>
	/// <param name="code">Error code.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the exception.</returns>
	private static SharepointException _Error(string message, string code, int position)
	{
		return new SharepointException(message, null, code, null) { Position = position };
	}


	/// <summary>Sends a request and throws if it fails.</summary>
	/// <param name="client">Graph client.</param>
	/// <param name="request">Request.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the body of the response.</returns>
	/// <exception cref="SharepointException">Thrown when the request fails.</exception>
	private static async Task<JsonElement> _SendAsync(_GraphClient client, _GraphRequest request, CancellationToken cancellationToken)
	{
		_GraphResponse r = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
		if(!r.IsSuccess) { throw r._CreateException(); }
		return (r.Body ?? default);
	}


	/// <summary>Gets a list or throws.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="ddl">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the list, NULL if it does not exist.</returns>
	private static Task<SharepointList?> _FindListAsync(SharepointConnection connection, _SqlDdl ddl, CancellationToken cancellationToken)
	{
		return connection.GetListAsync(ddl.Table, cancellationToken);
	}


	/// <summary>Finds a column by internal name, then by display name.</summary>
	/// <param name="columns">Columns.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the column, NULL if there is none.</returns>
	private static SharepointColumn? _FindColumn(IReadOnlyList<SharepointColumn> columns, string name)
	{
		return (columns.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ??
				columns.FirstOrDefault(m => m.DisplayName.Equals(name, StringComparison.OrdinalIgnoreCase)));
	}


	/// <summary>Gets the default value of a definition as SharePoint text.</summary>
	/// <param name="definition">Definition.</param>
	/// <param name="type">Column type.</param>
	/// <param name="parameters">Parameter values.</param>
	/// <returns>Returns the text, NULL for NULL.</returns>
	/// <exception cref="SharepointException">Thrown when the value does not fit the type.</exception>
	private static string? _GetDefault(_SqlDdl._ColumnDefinition definition, SharepointColumnType type, IReadOnlyDictionary<string, object?> parameters)
	{
		_SqlEvaluator.TryGetConstant(definition.Default!, parameters, out object? v);
		SharepointColumn c = new(definition.Name, definition.Name, type, typeof(object));
		return _GraphValue.DefaultText(c, v, definition.Default!.Position);
	}


	/// <summary>Creates the Graph definition of a new column.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="definition">Definition.</param>
	/// <param name="parameters">Parameter values.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the column definition.</returns>
	/// <exception cref="SharepointException">Thrown when the definition is invalid, for example a lookup list does not exist.</exception>
	private static async Task<JsonObject> _CreateColumnAsync(SharepointConnection connection, _SqlDdl._ColumnDefinition definition, IReadOnlyDictionary<string, object?> parameters,
															 CancellationToken cancellationToken)
	{
		if(definition.Name.Equals("ID", StringComparison.OrdinalIgnoreCase)) { throw _Error("Every list has the key column ID; it cannot be defined.", "syntaxError", definition.Position); }

		JsonObject rval = new() { ["name"] = definition.Name, ["displayName"] = (definition.DisplayName ?? definition.Name) };
		if(definition.Description is not null) { rval["description"] = definition.Description; }
		if(definition.Required is bool required) { rval["required"] = required; }
		if(definition.Unique == true) { rval["enforceUniqueValues"] = true; rval["indexed"] = true; }
		else if(definition.Indexed is bool indexed) { rval["indexed"] = indexed; }
		if(definition.Default is not null) { rval["defaultValue"] = new JsonObject() { ["value"] = _GetDefault(definition, definition.Type, parameters) }; }

		switch(definition.Type)
		{
			case SharepointColumnType.TEXT:
			{
				JsonObject text = new() { ["allowMultipleLines"] = false };
				if(definition.MaxLength is int n) { text["maxLength"] = n; }
				rval["text"] = text;
				break;
			}
			case SharepointColumnType.NOTE:
				rval["text"] = new JsonObject() { ["allowMultipleLines"] = true, ["textType"] = "plain", ["linesForEditing"] = 6 };
				break;
			case SharepointColumnType.NUMBER:
				rval["number"] = new JsonObject();
				break;
			case SharepointColumnType.CURRENCY:
				rval["currency"] = new JsonObject();
				break;
			case SharepointColumnType.DATE_TIME:
				rval["dateTime"] = new JsonObject() { ["format"] = (definition.DateOnly ? "dateOnly" : "dateTime"), ["displayAs"] = "default" };
				break;
			case SharepointColumnType.BOOLEAN:
				rval["boolean"] = new JsonObject();
				break;
			case SharepointColumnType.CHOICE: case SharepointColumnType.MULTI_CHOICE:
				rval["choice"] = new JsonObject()
				{
					["choices"] = new JsonArray(definition.Choices.Select(m => (JsonNode?) JsonValue.Create(m)).ToArray()), ["allowTextEntry"] = false,
					["displayAs"] = ((definition.Type == SharepointColumnType.MULTI_CHOICE) ? "checkBoxes" : "dropDownMenu")
				};
				break;
			case SharepointColumnType.LOOKUP: case SharepointColumnType.MULTI_LOOKUP:
			{
				SharepointList list = (await connection.GetListAsync(definition.LookupList!, cancellationToken).ConfigureAwait(false) ??
									   throw _Error($"List not found: {definition.LookupList}", "itemNotFound", definition.TypePosition));
				IReadOnlyList<SharepointColumn> columns = await connection.GetColumnsAsync(list, cancellationToken).ConfigureAwait(false);
				SharepointColumn column = (_FindColumn(columns, (definition.LookupColumn ?? _TITLE)) ??
										   throw _Error($"Column not found: {list.Name}.{definition.LookupColumn}", "itemNotFound", definition.TypePosition));
				rval["lookup"] = new JsonObject()
				{
					["listId"] = list.Id, ["columnName"] = column.Name, ["allowMultipleValues"] = (definition.Type == SharepointColumnType.MULTI_LOOKUP)
				};
				break;
			}
			case SharepointColumnType.PERSON: case SharepointColumnType.MULTI_PERSON:
				rval["personOrGroup"] = new JsonObject() { ["allowMultipleSelection"] = (definition.Type == SharepointColumnType.MULTI_PERSON), ["chooseFromType"] = "peopleOnly" };
				break;
			case SharepointColumnType.HYPERLINK: case SharepointColumnType.PICTURE:
				rval["hyperlinkOrPicture"] = new JsonObject() { ["isPicture"] = (definition.Type == SharepointColumnType.PICTURE) };
				break;
			default:
				throw _Error($"Columns of type {definition.Type.ToString().ToLowerInvariant()} cannot be created.", "notSupported", definition.TypePosition);
		}
		return rval;
	}


	/// <summary>Creates the changes of an existing column; only the given properties are changed.</summary>
	/// <param name="column">Column.</param>
	/// <param name="definition">Changes.</param>
	/// <param name="dropDefault">Determines if the default value is removed.</param>
	/// <param name="parameters">Parameter values.</param>
	/// <returns>Returns the changes, empty if there are none.</returns>
	/// <exception cref="SharepointException">Thrown when a change does not fit the column.</exception>
	private static JsonObject _ChangeColumn(SharepointColumn column, _SqlDdl._ColumnDefinition definition, bool dropDefault, IReadOnlyDictionary<string, object?> parameters)
	{
		JsonObject rval = [];
		if(definition.DisplayName is not null) { rval["displayName"] = definition.DisplayName; }
		if(definition.Description is not null) { rval["description"] = definition.Description; }
		if(definition.Required is bool required) { rval["required"] = required; }
		if(definition.Unique is bool unique)
		{
			rval["enforceUniqueValues"] = unique;
			if(unique) { rval["indexed"] = true; }
		}
		if(definition.Indexed is bool indexed)
		{
			if((!indexed) && ((definition.Unique ?? column.IsUnique))) { throw _Error($"The column {column.Name} has unique values and has to stay indexed.", "invalidRequest", definition.Position); }
			rval["indexed"] = indexed;
		}
		if(dropDefault) { rval["defaultValue"] = null; }
		else if(definition.Default is not null) { rval["defaultValue"] = new JsonObject() { ["value"] = _GetDefault(definition, column.Type, parameters) }; }

		if(definition.Choices.Count > 0)
		{
			if((column.Type != SharepointColumnType.CHOICE) && (column.Type != SharepointColumnType.MULTI_CHOICE))
			{
				throw _Error($"The column {column.Name} is no choice column.", "invalidRequest", definition.Position);
			}
			rval["choice"] = new JsonObject()
			{
				["choices"] = new JsonArray(definition.Choices.Select(m => (JsonNode?) JsonValue.Create(m)).ToArray()),
				["displayAs"] = ((column.Type == SharepointColumnType.MULTI_CHOICE) ? "checkBoxes" : "dropDownMenu")
			};
		}
		return rval;
	}


	/// <summary>Executes <c>CREATE TABLE</c>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="create">Statement.</param>
	/// <param name="parameters">Parameter values.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the new list, or the existing list for <c>IF NOT EXISTS</c>.</returns>
	private static async Task<SharepointList> _CreateAsync(SharepointConnection connection, _SqlDdl._CreateTable create, IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
	{
		(_GraphClient client, SharepointSite site) = connection._RequireOpen();

		if(await _FindListAsync(connection, create, cancellationToken).ConfigureAwait(false) is SharepointList existing)
		{
			if(create.IfNotExists)
			{
				connection._OnInfoMessage($"The list {existing.Name} exists already.");
				return existing;
			}
			throw _Error($"The list {existing.Name} exists already.", "nameAlreadyExists", create.TablePosition);
		}

		_SqlDdl._ColumnDefinition? title = null;
		JsonArray columns = [];
		foreach(_SqlDdl._ColumnDefinition i in create.Columns)
		{
			if(i.Name.Equals(_TITLE, StringComparison.OrdinalIgnoreCase))
			{
				if(i.Type != SharepointColumnType.TEXT) { throw _Error("The column Title is a text column (TEXT).", "invalidRequest", i.TypePosition); }
				title = i;
				continue;
			}
			columns.Add(await _CreateColumnAsync(connection, i, parameters, cancellationToken).ConfigureAwait(false));
		}

		JsonObject body = new() { ["displayName"] = create.Table, ["list"] = new JsonObject() { ["template"] = "genericList" } };
		if(create.Description is not null) { body["description"] = create.Description; }
		if(columns.Count > 0) { body["columns"] = columns; }

		string lists = ("sites/" + site.Id + "/lists");
		SharepointList rval = SharepointList._FromJson(await _SendAsync(client, new _GraphRequest(HttpMethod.Post, lists, body), cancellationToken).ConfigureAwait(false));

		if(title is not null)
		{
			connection.ClearCache();
			IReadOnlyList<SharepointColumn> existingColumns = await connection.GetColumnsAsync(rval, cancellationToken).ConfigureAwait(false);
			SharepointColumn? t = _FindColumn(existingColumns, _TITLE);
			JsonObject changes = _ChangeColumn((t ?? new SharepointColumn(_TITLE, _TITLE, SharepointColumnType.TEXT, typeof(string))), title, false, parameters);
			if(title.MaxLength is int n) { changes["text"] = new JsonObject() { ["maxLength"] = n }; }

			if((t?.Id is string id) && (changes.Count > 0))
			{
				await _SendAsync(client, new _GraphRequest(HttpMethod.Patch, lists + "/" + rval.Id + "/columns/" + id, changes), cancellationToken).ConfigureAwait(false);
			}
		}
		return rval;
	}


	/// <summary>Executes <c>ALTER TABLE</c>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="alter">Statement.</param>
	/// <param name="parameters">Parameter values.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the list.</returns>
	private static async Task<SharepointList> _AlterAsync(SharepointConnection connection, _SqlDdl._AlterTable alter, IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
	{
		(_GraphClient client, SharepointSite site) = connection._RequireOpen();

		SharepointList list = (await _FindListAsync(connection, alter, cancellationToken).ConfigureAwait(false) ??
							   throw _Error($"List not found: {alter.Table}", "itemNotFound", alter.TablePosition));
		string url = ("sites/" + site.Id + "/lists/" + list.Id + "/columns");
		IReadOnlyList<SharepointColumn> columns = await connection.GetColumnsAsync(list, cancellationToken).ConfigureAwait(false);

		switch(alter.Action)
		{
			case _SqlDdl._Action.ADD_COLUMN:
			{
				_SqlDdl._ColumnDefinition d = alter.Definition!;
				if(_FindColumn(columns, d.Name) is SharepointColumn c) { throw _Error($"The list {list.Name} has a column {c.Name} already.", "nameAlreadyExists", d.Position); }
				JsonObject body = await _CreateColumnAsync(connection, d, parameters, cancellationToken).ConfigureAwait(false);
				await _SendAsync(client, new _GraphRequest(HttpMethod.Post, url, body), cancellationToken).ConfigureAwait(false);
				break;
			}
			case _SqlDdl._Action.DROP_COLUMN:
			{
				SharepointColumn? c = _FindColumn(columns, alter.Column!.Name);
				if(c is null)
				{
					if(alter.IfExists)
					{
						connection._OnInfoMessage($"The list {list.Name} has no column {alter.Column.Name}.");
						break;
					}
					throw _Error($"Column not found: {alter.Column.Name}", "itemNotFound", alter.Column.Position);
				}
				if(c.IsKey || c.IsSystem || c.Name.Equals(_TITLE, StringComparison.OrdinalIgnoreCase) || (c.Id is null))
				{
					throw _Error($"The column {c.Name} is part of every list and cannot be dropped.", "notWritable", alter.Column.Position);
				}
				await _SendAsync(client, new _GraphRequest(HttpMethod.Delete, url + "/" + c.Id), cancellationToken).ConfigureAwait(false);
				break;
			}
			case _SqlDdl._Action.ALTER_COLUMN:
			{
				SharepointColumn c = (_FindColumn(columns, alter.Column!.Name) ?? throw _Error($"Column not found: {alter.Column.Name}", "itemNotFound", alter.Column.Position));
				if(c.IsKey || (c.Id is null)) { throw _Error($"The column {c.Name} cannot be changed.", "notWritable", alter.Column.Position); }
				JsonObject changes = _ChangeColumn(c, alter.Definition!, alter.DropDefault, parameters);
				if(changes.Count > 0) { await _SendAsync(client, new _GraphRequest(HttpMethod.Patch, url + "/" + c.Id, changes), cancellationToken).ConfigureAwait(false); }
				break;
			}
		}
		return list;
	}


	/// <summary>Executes <c>DROP TABLE</c>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="drop">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the dropped list; for <c>IF EXISTS</c> and a missing list, a list without ID.</returns>
	private static async Task<SharepointList> _DropAsync(SharepointConnection connection, _SqlDdl._DropTable drop, CancellationToken cancellationToken)
	{
		(_GraphClient client, SharepointSite site) = connection._RequireOpen();

		SharepointList? list = await _FindListAsync(connection, drop, cancellationToken).ConfigureAwait(false);
		if(list is null)
		{
			if(drop.IfExists)
			{
				connection._OnInfoMessage($"The list {drop.Table} does not exist.");
				return new SharepointList(string.Empty, drop.Table, drop.Table);
			}
			throw _Error($"List not found: {drop.Table}", "itemNotFound", drop.TablePosition);
		}
		if(list.IsSystem) { throw _Error($"The list {list.Name} is a system list and cannot be dropped.", "notWritable", drop.TablePosition); }

		await _SendAsync(client, new _GraphRequest(HttpMethod.Delete, "sites/" + site.Id + "/lists/" + list.Id), cancellationToken).ConfigureAwait(false);
		return list;
	}
}
