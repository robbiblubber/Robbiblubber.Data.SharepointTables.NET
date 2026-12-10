namespace Robbiblubber.Data.SharepointTables;



/// <summary>This class represents a parsed <c>SELECT</c> statement.</summary>
internal sealed class _SqlSelect: _SqlStatement
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the selected items; NULL in an item stands for <c>*</c>.</summary>
	internal List<(_SqlExpression._Column? Column, string? Alias)> Items
	{
		get;
	} = [];


	/// <summary>Gets the sort order: column (or ordinal of the selected item, from 1) and direction.</summary>
	internal List<(_SqlExpression._Column? Column, int Ordinal, bool Descending)> OrderBy
	{
		get;
	} = [];


	/// <summary>Gets or sets the maximum number of rows (literal or parameter), if any.</summary>
	internal _SqlExpression? Limit
	{
		get; set;
	}


	/// <summary>Gets or sets the number of rows to skip (literal or parameter), if any.</summary>
	internal _SqlExpression? Offset
	{
		get; set;
	}
}
