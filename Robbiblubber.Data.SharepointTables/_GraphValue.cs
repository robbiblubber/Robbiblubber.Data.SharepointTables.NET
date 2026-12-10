namespace Robbiblubber.Data.SharepointTables;

using System.Collections;
using System.Globalization;
using System.Text.Json.Nodes;



/// <summary>This class converts values to the fields that Graph expects when items are created or changed.</summary>
/// <remarks><para>Text, choice and unknown columns take text; number and currency columns numbers; date columns dates (text is
///          read as UTC unless it has an offset); yes/no columns boolean values. Lookup and person columns take the ID of the
///          item or user and are written as <c>NameLookupId</c>.</para>
///          <para>Columns with multiple values take a list (for example a <c>string[]</c> or <c>int[]</c> parameter) or text with
///          the values separated by <c>;</c>.</para></remarks>
internal static class _GraphValue
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if Graph can write a column: hyperlink and picture columns are ignored by Graph, unknown columns (in practice
	///          hyperlinks without type information) as well.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the column can be written, otherwise returns FALSE.</returns>
	internal static bool IsWritable(SharepointColumn column)
	{
		return ((!column.IsReadOnly) && (column.Type != SharepointColumnType.HYPERLINK) && (column.Type != SharepointColumnType.PICTURE) &&
				(column.Type != SharepointColumnType.UNKNOWN));
	}


	/// <summary>Adds the value of a column to the fields of a request.</summary>
	/// <param name="fields">Fields.</param>
	/// <param name="column">Column.</param>
	/// <param name="value">Value (normalized; lists are kept).</param>
	/// <param name="position">Position of the value in the statement.</param>
	/// <exception cref="SharepointException">Thrown when the column is read-only or the value does not fit.</exception>
	internal static void Add(JsonObject fields, SharepointColumn column, object? value, int position)
	{
		if(column.IsReadOnly) { throw new SharepointException($"The column {column.Name} is read-only.", null, "readOnlyColumn", null) { Position = position }; }
		if(!IsWritable(column))
		{
			throw new SharepointException($"The column {column.Name} ({column.DataTypeName}) cannot be written through Microsoft Graph.", null, "notWritable", null) { Position = position };
		}

		switch(column.Type)
		{
			case SharepointColumnType.LOOKUP: case SharepointColumnType.PERSON:
				fields[column.Name + "LookupId"] = ((value is null) ? null : JsonValue.Create(_Integer(column, value, position).ToString(CultureInfo.InvariantCulture)));
				return;
			case SharepointColumnType.MULTI_LOOKUP: case SharepointColumnType.MULTI_PERSON:
			{
				JsonArray ids = [];
				foreach(object i in _Elements(value)) { ids.Add(_Integer(column, i, position)); }
				fields[column.Name + "LookupId@odata.type"] = "Collection(Edm.Int32)";
				fields[column.Name + "LookupId"] = ids;
				return;
			}
			case SharepointColumnType.MULTI_CHOICE:
			{
				JsonArray texts = [];
				foreach(object i in _Elements(value)) { texts.Add(_SqlEvaluator.ToText(i)); }
				fields[column.Name + "@odata.type"] = "Collection(Edm.String)";
				fields[column.Name] = texts;
				return;
			}
		}

		fields[column.Name] = ((value is null) ? null : _Scalar(column, value, position));
	}



	/// <summary>Converts a value to the text of a default value, as SharePoint stores it.</summary>
	/// <param name="column">Column (type of the column).</param>
	/// <param name="value">Value (normalized), NULL for no default value.</param>
	/// <param name="position">Position of the value in the statement.</param>
	/// <returns>Returns the text, NULL for NULL: numbers in invariant format, yes/no as <c>1</c> and <c>0</c>, dates as ISO texts
	///          in UTC.</returns>
	/// <exception cref="SharepointException">Thrown when the column cannot have a default value or the value does not fit.</exception>
	internal static string? DefaultText(SharepointColumn column, object? value, int position)
	{
		if(value is null) { return null; }

		switch(column.Type)
		{
			case SharepointColumnType.TEXT: case SharepointColumnType.NOTE: case SharepointColumnType.CHOICE: case SharepointColumnType.MULTI_CHOICE:
				return _SqlEvaluator.ToText(value);
			case SharepointColumnType.NUMBER: case SharepointColumnType.CURRENCY:
				return _Scalar(column, value, position).ToJsonString();
			case SharepointColumnType.BOOLEAN:
				return (_Scalar(column, value, position).GetValue<bool>() ? "1" : "0");
			case SharepointColumnType.DATE_TIME:
				return _Scalar(column, value, position).GetValue<string>();
		}
		throw new SharepointException($"The column {column.Name} ({column.DataTypeName}) cannot have a default value.", null, "notWritable", null) { Position = position };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an error for a value that does not fit.</summary>
	/// <param name="column">Column.</param>
	/// <param name="value">Value.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the exception.</returns>
	private static SharepointException _Invalid(SharepointColumn column, object value, int position)
	{
		return new SharepointException($"Invalid value for column {column.Name} ({column.DataTypeName}): {_SqlEvaluator.ToText(value)}", null, "invalidValue", null) { Position = position };
	}


	/// <summary>Converts a value to an integer (ID).</summary>
	/// <param name="column">Column.</param>
	/// <param name="value">Value.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the integer.</returns>
	private static int _Integer(SharepointColumn column, object value, int position)
	{
		if((value is decimal d) && (d == decimal.Truncate(d)) && (d >= int.MinValue) && (d <= int.MaxValue)) { return (int) d; }
		if((value is double f) && (f == Math.Floor(f)) && (Math.Abs(f) <= int.MaxValue)) { return (int) f; }
		if((value is string s) && int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) { return n; }
		throw _Invalid(column, value, position);
	}


	/// <summary>Gets the elements of a multiple value.</summary>
	/// <param name="value">Value: NULL, a list or text separated by <c>;</c>.</param>
	/// <returns>Returns the elements (normalized).</returns>
	private static IEnumerable<object> _Elements(object? value)
	{
		switch(value)
		{
			case null: return [];
			case string s: return s.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			case IEnumerable e: return e.Cast<object?>().Select(_SqlEvaluator.Normalize).Where(m => m is not null).Cast<object>().ToList();
		}
		return [value];
	}


	/// <summary>Converts a scalar value.</summary>
	/// <param name="column">Column.</param>
	/// <param name="value">Value (not NULL).</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the JSON value.</returns>
	private static JsonNode _Scalar(SharepointColumn column, object value, int position)
	{
		switch(column.Type)
		{
			case SharepointColumnType.NUMBER:
				if(value is double f) { return JsonValue.Create(f); }
				if(value is decimal d) { return JsonValue.Create(d); }
				if((value is string s) && decimal.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal n)) { return JsonValue.Create(n); }
				if(value is bool b) { return JsonValue.Create(b ? 1 : 0); }
				throw _Invalid(column, value, position);
			case SharepointColumnType.CURRENCY:
				if(value is decimal m) { return JsonValue.Create(m); }
				if(value is double g) { return JsonValue.Create((decimal) g); }
				if((value is string t) && decimal.TryParse(t.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal c)) { return JsonValue.Create(c); }
				throw _Invalid(column, value, position);
			case SharepointColumnType.DATE_TIME:
			{
				DateTime date;
				if(value is DateTime dt) { date = dt; }
				else if((value is string u) && _SqlEvaluator.TryDate(u.Trim(), out DateTime parsed)) { date = parsed; }
				else { throw _Invalid(column, value, position); }
				return JsonValue.Create(DateTime.SpecifyKind(date, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
			}
			case SharepointColumnType.BOOLEAN:
				switch(value)
				{
					case bool v: return JsonValue.Create(v);
					case decimal or double: return JsonValue.Create(Convert.ToDouble(value, CultureInfo.InvariantCulture) != 0);
					case string w:
						switch(w.Trim().ToLowerInvariant())
						{
							case "true": case "1": case "yes": return JsonValue.Create(true);
							case "false": case "0": case "no": return JsonValue.Create(false);
						}
						break;
				}
				throw _Invalid(column, value, position);
		}
		return JsonValue.Create(_SqlEvaluator.ToText(value));
	}
}
