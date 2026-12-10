namespace Robbiblubber.Data.SharepointTables;



/// <summary>This class is the base class of parsed statements.</summary>
internal abstract class _SqlStatement
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the table (list) name.</summary>
	internal string Table
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the position of the table name.</summary>
	internal int TablePosition
	{
		get; set;
	}


	/// <summary>Gets or sets the table alias, if any.</summary>
	internal string? Alias
	{
		get; set;
	}


	/// <summary>Gets or sets the condition, if any.</summary>
	internal _SqlExpression? Where
	{
		get; set;
	}
}
