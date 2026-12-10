namespace Robbiblubber.Data.SharepointTables;

using System.Globalization;
using System.Text.Json;



/// <summary>This class provides helpers for reading Graph objects.</summary>
internal static class _Json
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a property.</summary>
	/// <param name="json">Object.</param>
	/// <param name="name">Property name.</param>
	/// <returns>Returns the property, or NULL when it is missing or NULL.</returns>
	internal static JsonElement? Get(JsonElement json, string name)
	{
		if((json.ValueKind == JsonValueKind.Object) && json.TryGetProperty(name, out JsonElement rval) && (rval.ValueKind != JsonValueKind.Null)) { return rval; }
		return null;
	}


	/// <summary>Gets a string property.</summary>
	/// <param name="json">Object.</param>
	/// <param name="name">Property name.</param>
	/// <returns>Returns the value, or NULL.</returns>
	internal static string? GetString(JsonElement json, string name)
	{
		JsonElement? v = Get(json, name);
		if(v is null) { return null; }
		return ((v.Value.ValueKind == JsonValueKind.String) ? v.Value.GetString() : v.Value.ToString());
	}


	/// <summary>Gets a boolean property.</summary>
	/// <param name="json">Object.</param>
	/// <param name="name">Property name.</param>
	/// <returns>Returns the value; FALSE when it is missing.</returns>
	internal static bool GetBool(JsonElement json, string name)
	{
		JsonElement? v = Get(json, name);
		return ((v is not null) && (v.Value.ValueKind == JsonValueKind.True));
	}


	/// <summary>Gets an integer property.</summary>
	/// <param name="json">Object.</param>
	/// <param name="name">Property name.</param>
	/// <returns>Returns the value, or NULL.</returns>
	internal static int? GetInt(JsonElement json, string name)
	{
		JsonElement? v = Get(json, name);
		if((v is not null) && (v.Value.ValueKind == JsonValueKind.Number) && v.Value.TryGetInt32(out int rval)) { return rval; }
		return null;
	}


	/// <summary>Gets a date property.</summary>
	/// <param name="json">Object.</param>
	/// <param name="name">Property name.</param>
	/// <returns>Returns the value in UTC, or NULL.</returns>
	internal static DateTime? GetDate(JsonElement json, string name)
	{
		string? v = GetString(json, name);
		if((v is not null) && DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime rval)) { return rval; }
		return null;
	}
}
