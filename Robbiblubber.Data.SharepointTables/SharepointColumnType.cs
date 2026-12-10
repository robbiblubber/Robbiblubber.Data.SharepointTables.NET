namespace Robbiblubber.Data.SharepointTables;



/// <summary>This enumeration defines the column types of SharePoint lists.</summary>
public enum SharepointColumnType: int
{
	/// <summary>Unknown or unsupported type; the value is text.</summary>
	UNKNOWN = 0,

	/// <summary>Single line of text.</summary>
	TEXT = 1,

	/// <summary>Multiple lines of text.</summary>
	NOTE = 2,

	/// <summary>Number (double).</summary>
	NUMBER = 3,

	/// <summary>Currency (decimal).</summary>
	CURRENCY = 4,

	/// <summary>Date and time.</summary>
	DATE_TIME = 5,

	/// <summary>Yes/no.</summary>
	BOOLEAN = 6,

	/// <summary>Choice with one value.</summary>
	CHOICE = 7,

	/// <summary>Choice with several values.</summary>
	MULTI_CHOICE = 8,

	/// <summary>Lookup to another list with one value.</summary>
	LOOKUP = 9,

	/// <summary>Lookup to another list with several values.</summary>
	MULTI_LOOKUP = 10,

	/// <summary>Person or group with one value.</summary>
	PERSON = 11,

	/// <summary>Person or group with several values.</summary>
	MULTI_PERSON = 12,

	/// <summary>Hyperlink.</summary>
	HYPERLINK = 13,

	/// <summary>Picture link.</summary>
	PICTURE = 14,

	/// <summary>Calculated (read-only).</summary>
	CALCULATED = 15,

	/// <summary>Managed metadata term with one value.</summary>
	TERM = 16,

	/// <summary>Managed metadata term with several values.</summary>
	MULTI_TERM = 17,

	/// <summary>Location.</summary>
	LOCATION = 18,

	/// <summary>Geolocation.</summary>
	GEOLOCATION = 19,

	/// <summary>Thumbnail image.</summary>
	THUMBNAIL = 20,

	/// <summary>Content approval status.</summary>
	APPROVAL_STATUS = 21,

	/// <summary>Item ID (counter, key).</summary>
	COUNTER = 22,

	/// <summary>Computed by SharePoint for display (for example <c>LinkTitle</c>, <c>DocIcon</c>); read-only text.</summary>
	COMPUTED = 23
}
