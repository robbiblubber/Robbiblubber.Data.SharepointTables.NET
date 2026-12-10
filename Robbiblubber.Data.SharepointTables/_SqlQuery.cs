namespace Robbiblubber.Data.SharepointTables;

using System.Globalization;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;



/// <summary>This class executes a <c>SELECT</c> statement on a list.</summary>
/// <remarks><para>The condition is evaluated on the client; parts of it are also sent to Graph as <c>$filter</c> (see
///          <see cref="_GraphFilter"/>). <c>WHERE ID = n</c> loads the item directly. Sorting, <c>OFFSET</c> and
///          <c>LIMIT</c> are done on the client.</para></remarks>
internal sealed class _SqlQuery
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Header that allows filters on columns without index.</summary>
	private const string _PREFER_HEADER = "HonorNonIndexedQueriesWarningMayFailRandomly";

	/// <summary>Separator of multiple values.</summary>
	private const string _SEPARATOR = "; ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection.</summary>
	private readonly SharepointConnection _Connection;

	/// <summary>Statement.</summary>
	private readonly _SqlSelect _Select;

	/// <summary>Parameter values (normalized).</summary>
	private readonly IReadOnlyDictionary<string, object?> _Parameters;

	/// <summary>Columns of the list.</summary>
	private readonly IReadOnlyList<SharepointColumn> _Columns;

	/// <summary>Loaded columns; types recognized from the values are replaced.</summary>
	private readonly SharepointColumn[] _Fetch;

	/// <summary>Indexes of the loaded columns by name.</summary>
	private readonly Dictionary<string, int> _FetchIndex = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Indexes of the selected columns in the loaded columns.</summary>
	private readonly int[] _Output;

	/// <summary>Names of the selected columns.</summary>
	private readonly string[] _OutputNames;

	/// <summary>Determines for the selected columns, if they have an alias.</summary>
	private readonly bool[] _OutputAliased;

	/// <summary>Sort order: index in the loaded columns and direction.</summary>
	private readonly List<(int Index, bool Descending)> _Order = [];

	/// <summary>Graph filter, if any.</summary>
	private string? _Filter;

	/// <summary>Item ID for a direct request, if any.</summary>
	private int? _ItemId;

	/// <summary>Maximum number of rows, if any.</summary>
	private int? _Limit;

	/// <summary>Number of rows to skip.</summary>
	private int _Offset;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="select">Statement.</param>
	/// <param name="list">List.</param>
	/// <param name="columns">Columns of the list.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	private _SqlQuery(SharepointConnection connection, _SqlSelect select, SharepointList list, IReadOnlyList<SharepointColumn> columns, IReadOnlyDictionary<string, object?> parameters)
	{
		_Connection = connection;
		_Select = select;
		List = list;
		_Parameters = parameters;
		_Columns = columns;

		List<SharepointColumn> fetch = [];
		int add(SharepointColumn c)
		{
			if(_FetchIndex.TryGetValue(c.Name, out int rval)) { return rval; }
			_FetchIndex[c.Name] = fetch.Count;
			fetch.Add(c);
			return (fetch.Count - 1);
		}

		List<int> output = [];
		List<string> names = [];
		List<bool> aliased = [];
		foreach((_SqlExpression._Column? Column, string? Alias) i in select.Items)
		{
			if(i.Column is null)
			{
				foreach(SharepointColumn c in columns.Where(m => m.IsKey || (!m.IsSystem)))
				{
					output.Add(add(c));
					names.Add(c.Name);
					aliased.Add(false);
				}
				continue;
			}
			SharepointColumn column = _Resolve(i.Column, columns);
			output.Add(add(column));
			names.Add(i.Alias ?? column.Name);
			aliased.Add(i.Alias is not null);
		}

		foreach(_SqlExpression._Column i in (select.Where?.GetColumns() ?? [])) { add(_Resolve(i, columns)); }

		foreach((_SqlExpression._Column? Column, int Ordinal, bool Descending) i in select.OrderBy)
		{
			if(i.Column is not null)
			{
				_Order.Add((add(_Resolve(i.Column, columns)), i.Descending));
				continue;
			}
			if(i.Ordinal > output.Count) { throw new SharepointException($"The statement has only {output.Count} columns: ORDER BY {i.Ordinal}"); }
			_Order.Add((output[i.Ordinal - 1], i.Descending));
		}

		_Fetch = fetch.ToArray();
		_Output = output.ToArray();
		_OutputNames = names.ToArray();
		_OutputAliased = aliased.ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prepares a statement.</summary>
	/// <param name="connection">Open connection.</param>
	/// <param name="select">Statement.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the query.</returns>
	/// <exception cref="SharepointException">Thrown when the list or a column does not exist, a parameter is missing or a request
	///                                       fails.</exception>
	internal static async Task<_SqlQuery> CreateAsync(SharepointConnection connection, _SqlSelect select, IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
	{
		SharepointList list = ((await connection.GetListAsync(select.Table, cancellationToken).ConfigureAwait(false)) ??
							   throw new SharepointException($"List not found: {select.Table}", System.Net.HttpStatusCode.NotFound, "itemNotFound", null) { Position = select.TablePosition });
		IReadOnlyList<SharepointColumn> columns = await connection.GetColumnsAsync(list, cancellationToken).ConfigureAwait(false);

		_SqlQuery rval = new(connection, select, list, columns, parameters)
		{
			_Limit = _GetCount(select.Limit, parameters),
			_Offset = (_GetCount(select.Offset, parameters) ?? 0)
		};

		rval._ItemId = rval._GetItemId();
		if(rval._ItemId is null) { rval._Filter = _GraphFilter.Translate(select.Where, parameters); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the value of <c>LIMIT</c> or <c>OFFSET</c>.</summary>
	/// <param name="expression">Literal or parameter.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <returns>Returns the number, or NULL when there is none.</returns>
	/// <exception cref="SharepointException">Thrown when the value is no number from 0.</exception>
	private static int? _GetCount(_SqlExpression? expression, IReadOnlyDictionary<string, object?> parameters)
	{
		if(expression is null) { return null; }

		_SqlEvaluator.TryGetConstant(expression, parameters, out object? v);
		if((v is decimal d) && (d >= 0) && (d <= int.MaxValue) && (d == decimal.Truncate(d))) { return (int) d; }
		if((v is string s) && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n)) { return n; }
		throw new SharepointException("The number of rows must be a whole number from 0.") { Position = expression.Position };
	}


	/// <summary>Gets the text of a JSON value.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text.</returns>
	private static string _Text(JsonElement value)
	{
		return ((value.ValueKind == JsonValueKind.String) ? (value.GetString() ?? string.Empty) : value.GetRawText());
	}


	/// <summary>Gets the text of an element of a multiple value.</summary>
	/// <param name="value">Element.</param>
	/// <returns>Returns the text.</returns>
	private static string _ElementText(JsonElement value)
	{
		if(value.ValueKind == JsonValueKind.Object)
		{
			foreach(string i in (string[]) ["LookupId", "LookupValue", "Label", "Url"])
			{
				if(value.TryGetProperty(i, out JsonElement v) && (v.ValueKind != JsonValueKind.Null)) { return _Text(v); }
			}
		}
		return _Text(value);
	}


	/// <summary>Converts a scalar JSON value.</summary>
	/// <param name="value">Value.</param>
	/// <param name="type">Target type.</param>
	/// <returns>Returns the value, or NULL when it cannot be converted.</returns>
	private static object? _ConvertScalar(JsonElement value, Type type)
	{
		string text = _Text(value);
		if((value.ValueKind == JsonValueKind.String) && (type != typeof(string)))
		{
			int n = text.IndexOf(";#", StringComparison.Ordinal);
			if(n >= 0) { text = text[(n + 2)..]; }
			if(string.IsNullOrWhiteSpace(text)) { return null; }
		}

		if(type == typeof(string))
		{
			if(value.ValueKind == JsonValueKind.True) { return "true"; }
			if(value.ValueKind == JsonValueKind.False) { return "false"; }
			return text;
		}
		if(type == typeof(int))
		{
			if(int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) { return i; }
			if(double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double f) && (f == Math.Floor(f)) && (Math.Abs(f) <= int.MaxValue)) { return (int) f; }
			return null;
		}
		if(type == typeof(double)) { return (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : null); }
		if(type == typeof(decimal)) { return (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal m) ? m : null); }
		if(type == typeof(DateTime))
		{
			if(DateTime.TryParse(text, CultureInfo.InvariantCulture, (DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal), out DateTime t)) { return t; }
			return null;
		}
		if(type == typeof(bool))
		{
			switch(value.ValueKind)
			{
				case JsonValueKind.True: return true;
				case JsonValueKind.False: return false;
			}
			switch(text.Trim().ToLowerInvariant())
			{
				case "1": case "true": case "yes": return true;
				case "0": case "false": case "no": return false;
			}
			return null;
		}
		return text;
	}


	/// <summary>Returns buffered rows as asynchronous sequence.</summary>
	/// <param name="rows">Rows.</param>
	/// <returns>Returns the rows.</returns>
	private static async IAsyncEnumerable<object?[]> _AsAsync(IEnumerable<object?[]> rows)
	{
		await Task.CompletedTask.ConfigureAwait(false);
		foreach(object?[] i in rows) { yield return i; }
	}


	/// <summary>Compares two values for sorting; NULL comes first.</summary>
	/// <param name="a">First value.</param>
	/// <param name="b">Second value.</param>
	/// <returns>Returns the comparison result.</returns>
	private static int _CompareForSort(object? a, object? b)
	{
		a = _SqlEvaluator.Normalize(a);
		b = _SqlEvaluator.Normalize(b);
		if(a is null) { return ((b is null) ? 0 : -1); }
		if(b is null) { return 1; }
		return (_SqlEvaluator.Compare(a, b) ?? 0);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a column reference.</summary>
	/// <param name="column">Reference.</param>
	/// <param name="columns">Columns of the list.</param>
	/// <returns>Returns the column.</returns>
	/// <exception cref="SharepointException">Thrown when the column or the qualifier is unknown.</exception>
	private SharepointColumn _Resolve(_SqlExpression._Column column, IReadOnlyList<SharepointColumn> columns)
	{
		if(column.Resolved is not null) { return column.Resolved; }

		if(column.Qualifier is string q)
		{
			bool known = (q.Equals(_Select.Alias, StringComparison.OrdinalIgnoreCase) || q.Equals(_Select.Table, StringComparison.OrdinalIgnoreCase) ||
						  q.Equals(List.Name, StringComparison.OrdinalIgnoreCase) || q.Equals(List.UrlName, StringComparison.OrdinalIgnoreCase));
			if(!known) { throw new SharepointException($"Unknown table or alias: {q}", null, "unknownTable", null) { Position = column.Position }; }
		}

		column.Resolved = (columns.FirstOrDefault(m => m.Name.Equals(column.Name, StringComparison.OrdinalIgnoreCase)) ??
						   columns.FirstOrDefault(m => m.DisplayName.Equals(column.Name, StringComparison.OrdinalIgnoreCase)) ??
						   throw new SharepointException($"Unknown column: {column.Name}", null, "unknownColumn", null) { Position = column.Position });
		return column.Resolved;
	}


	/// <summary>Gets the item ID of a condition <c>ID = n</c> (combined with <c>AND</c>), if any.</summary>
	/// <returns>Returns the ID, or NULL when the condition has none.</returns>
	private int? _GetItemId()
	{
		foreach(_SqlExpression i in _GraphFilter.Conjuncts(_Select.Where))
		{
			if((i is not _SqlExpression._Binary b) || (b.Operator != "=")) { continue; }

			_SqlExpression other;
			if((b.Left is _SqlExpression._Column l) && (l.Resolved?.Type == SharepointColumnType.COUNTER)) { other = b.Right; }
			else if((b.Right is _SqlExpression._Column r) && (r.Resolved?.Type == SharepointColumnType.COUNTER)) { other = b.Left; }
			else { continue; }

			if(!_SqlEvaluator.TryGetConstant(other, _Parameters, out object? v)) { continue; }
			if((v is decimal d) && (d >= 1) && (d <= int.MaxValue) && (d == decimal.Truncate(d))) { return (int) d; }
			if((v is string s) && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && (n >= 1)) { return n; }
		}
		return null;
	}


	/// <summary>Gets the <c>$expand</c> or <c>$select</c> part of the item URL.</summary>
	/// <returns>Returns the query part.</returns>
	private string _GetSelect()
	{
		List<string> fields = [];
		foreach(SharepointColumn i in _Fetch)
		{
			switch(i.Type)
			{
				case SharepointColumnType.COUNTER: break;
				case SharepointColumnType.LOOKUP: case SharepointColumnType.PERSON: fields.Add(i.Name + "LookupId"); break;
				default: fields.Add(i.Name); break;
			}
		}
		return ((fields.Count == 0) ? "$select=id,eTag" : ("$expand=fields($select=" + string.Join(",", fields.Distinct(StringComparer.OrdinalIgnoreCase)) + ")"));
	}


	/// <summary>Gets the value of a column from an item.</summary>
	/// <param name="index">Index of the loaded column.</param>
	/// <param name="item">Item.</param>
	/// <param name="fields">Fields of the item.</param>
	/// <returns>Returns the value.</returns>
	private object? _GetValue(int index, JsonElement item, JsonElement fields)
	{
		SharepointColumn column = _Fetch[index];
		if(column.Type == SharepointColumnType.COUNTER)
		{
			JsonElement? id = (_Json.Get(item, "id") ?? _Json.Get(fields, "ID") ?? _Json.Get(fields, "id"));
			return ((id is JsonElement e) ? _ConvertScalar(e, typeof(int)) : null);
		}

		JsonElement? value = null;
		if((column.Type == SharepointColumnType.LOOKUP) || (column.Type == SharepointColumnType.PERSON)) { value = _Json.Get(fields, column.Name + "LookupId"); }
		value ??= (_Json.Get(fields, column.Name) ?? _Json.Get(fields, column.Name + "LookupId"));
		if((value is not JsonElement v) || (v.ValueKind == JsonValueKind.Null) || (v.ValueKind == JsonValueKind.Undefined)) { return null; }

		switch(v.ValueKind)
		{
			case JsonValueKind.Array:
			{
				List<string> items = [];
				foreach(JsonElement i in v.EnumerateArray()) { if(i.ValueKind != JsonValueKind.Null) { items.Add(_ElementText(i)); } }
				return ((items.Count == 0) ? null : string.Join(_SEPARATOR, items));
			}
			case JsonValueKind.Object:
			{
				if(v.TryGetProperty("Url", out JsonElement url))
				{
					if(column.Type == SharepointColumnType.UNKNOWN) { _Fetch[index] = column._Retype(SharepointColumnType.HYPERLINK); }
					return ((url.ValueKind == JsonValueKind.Null) ? null : _Text(url));
				}
				if(v.TryGetProperty("LookupId", out JsonElement lookup)) { return _ConvertScalar(lookup, column.ClrType); }
				return v.GetRawText();
			}
		}
		return _ConvertScalar(v, column.ClrType);
	}


	/// <summary>Creates the row of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the values of the loaded columns, followed by the ETag of the item.</returns>
	private object?[] _CreateRow(JsonElement item)
	{
		JsonElement fields = (_Json.Get(item, "fields") ?? default);
		object?[] rval = new object?[_Fetch.Length + 1];
		for(int i = 0; i < _Fetch.Length; i++) { rval[i] = _GetValue(i, item, fields); }
		rval[_Fetch.Length] = (_Json.GetString(fields, "@odata.etag") ?? _Json.GetString(item, "@odata.etag") ?? _Json.GetString(item, "eTag"));
		return rval;
	}


	/// <summary>Checks if a row matches the condition.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns TRUE if the row matches, otherwise returns FALSE.</returns>
	private bool _Matches(object?[] row)
	{
		if(_Select.Where is null) { return true; }
		return (_SqlEvaluator.Test(_Select.Where, m => _SqlEvaluator.Normalize(row[_FetchIndex[m.Resolved!.Name]]), _Parameters) == true);
	}


	/// <summary>Loads the items that match the condition.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows of the loaded columns.</returns>
	private async IAsyncEnumerable<object?[]> _LoadAsync([EnumeratorCancellation] CancellationToken cancellationToken)
	{
		(_GraphClient client, SharepointSite site) = _Connection._RequireOpen();
		string items = ("sites/" + site.Id + "/lists/" + List.Id + "/items");

		if(_ItemId is int id)
		{
			_GraphResponse r = await client.SendAsync(new _GraphRequest(HttpMethod.Get, items + "/" + id.ToString(CultureInfo.InvariantCulture) + "?" + _GetSelect()), cancellationToken).ConfigureAwait(false);
			if(r.Status == 404) { yield break; }
			if(!r.IsSuccess) { throw r._CreateException(); }

			object?[] row = _CreateRow(r.Body ?? default);
			if(_Matches(row)) { yield return row; }
			yield break;
		}

		int top = _Connection._ItemPageSize;
		if((_Select.Where is null) && (_Order.Count == 0) && (_Limit is int limit)) { top = Math.Max(1, Math.Min(top, (_Offset + limit))); }

		string? next = null;
		bool first = true;
		while(true)
		{
			string url = (next ?? (items + "?" + _GetSelect() + "&$top=" + top.ToString(CultureInfo.InvariantCulture) +
								   ((_Filter is null) ? string.Empty : ("&$filter=" + Uri.EscapeDataString(_Filter)))));
			_GraphRequest request = new(HttpMethod.Get, url);
			if(_Filter is not null) { request.Headers["Prefer"] = _PREFER_HEADER; }

			_GraphResponse r = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
			if(first && (r.Status == 400) && (_Filter is not null))
			{
				_Connection._OnInfoMessage($"The condition could not be sent to SharePoint and is evaluated on the client ({r._CreateException().Message}). Filter: {_Filter}");
				_Filter = null;
				continue;
			}
			if(!r.IsSuccess) { throw r._CreateException(); }
			first = false;

			JsonElement page = (r.Body ?? default);
			if((_Json.Get(page, "value") is JsonElement v) && (v.ValueKind == JsonValueKind.Array))
			{
				foreach(JsonElement i in v.EnumerateArray())
				{
					object?[] row = _CreateRow(i);
					if(_Matches(row)) { yield return row; }
				}
			}

			next = _Json.GetString(page, "@odata.nextLink");
			if(next is null) { yield break; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the list.</summary>
	internal SharepointList List
	{
		get;
	}


	/// <summary>Gets the number of selected columns.</summary>
	internal int FieldCount
	{
		get { return _Output.Length; }
	}


	/// <summary>Gets the Graph filter that was sent, if any.</summary>
	internal string? Filter
	{
		get { return _Filter; }
	}


	/// <summary>Gets the item ID of a direct request, if any.</summary>
	internal int? ItemId
	{
		get { return _ItemId; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a column reference of the list.</summary>
	/// <param name="column">Reference.</param>
	/// <returns>Returns the column.</returns>
	/// <exception cref="SharepointException">Thrown when the column or the qualifier is unknown.</exception>
	internal SharepointColumn Resolve(_SqlExpression._Column column)
	{
		return _Resolve(column, _Columns);
	}


	/// <summary>Gets the IDs and ETags of the items that match the condition.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items.</returns>
	/// <exception cref="SharepointException">Thrown when a request fails.</exception>
	internal async IAsyncEnumerable<(int Id, string? ETag)> GetItemsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
	{
		int key = Array.FindIndex(_Fetch, m => m.Type == SharepointColumnType.COUNTER);
		await foreach(object?[] i in _LoadAsync(cancellationToken).ConfigureAwait(false))
		{
			if((key >= 0) && (i[key] is int id)) { yield return (id, (string?) i[_Fetch.Length]); }
		}
	}


	/// <summary>Gets a selected column.</summary>
	/// <param name="ordinal">Index of the selected column.</param>
	/// <returns>Returns the column.</returns>
	internal SharepointColumn GetColumn(int ordinal)
	{
		return _Fetch[_Output[ordinal]];
	}


	/// <summary>Gets the name of a selected column.</summary>
	/// <param name="ordinal">Index of the selected column.</param>
	/// <returns>Returns the name (alias or internal name).</returns>
	internal string GetName(int ordinal)
	{
		return _OutputNames[ordinal];
	}


	/// <summary>Checks if a selected column has an alias.</summary>
	/// <param name="ordinal">Index of the selected column.</param>
	/// <returns>Returns TRUE if the column has an alias, otherwise returns FALSE.</returns>
	internal bool IsAliased(int ordinal)
	{
		return _OutputAliased[ordinal];
	}


	/// <summary>Gets the rows of the statement.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows with the values of the selected columns.</returns>
	/// <exception cref="SharepointException">Thrown when a request fails.</exception>
	internal async IAsyncEnumerable<object?[]> GetRowsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if(_Limit == 0) { yield break; }

		IAsyncEnumerable<object?[]> source = _LoadAsync(cancellationToken);
		if(_Order.Count > 0)
		{
			List<object?[]> all = [];
			await foreach(object?[] i in source.ConfigureAwait(false)) { all.Add(i); }

			IOrderedEnumerable<object?[]>? sorted = null;
			foreach((int Index, bool Descending) o in _Order)
			{
				int k = o.Index;
				Comparer<object?> cmp = Comparer<object?>.Create((a, b) => _CompareForSort(a, b));
				if(sorted is null) { sorted = (o.Descending ? all.OrderByDescending(m => m[k], cmp) : all.OrderBy(m => m[k], cmp)); }
				else { sorted = (o.Descending ? sorted.ThenByDescending(m => m[k], cmp) : sorted.ThenBy(m => m[k], cmp)); }
			}
			source = _AsAsync(sorted!);
		}

		int skipped = 0, count = 0;
		await foreach(object?[] i in source.WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if(skipped < _Offset) { skipped++; continue; }

			object?[] row = new object?[_Output.Length];
			for(int j = 0; j < row.Length; j++) { row[j] = i[_Output[j]]; }
			yield return row;

			if((_Limit is int limit) && (++count >= limit)) { yield break; }
		}
	}
}
