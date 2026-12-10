namespace Robbiblubber.Data.SharepointTables;



/// <summary>This class represents a parsed <c>INSERT</c>, <c>UPDATE</c> or <c>DELETE</c> statement.</summary>
internal sealed class _SqlChange: _SqlStatement
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="kind">Kind.</param>
	/// <param name="position">Position of the statement.</param>
	public _SqlChange(_Kind kind, int position)
	{
		Kind = kind;
		Position = position;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind.</summary>
	internal _Kind Kind
	{
		get;
	}


	/// <summary>Gets the position of the statement.</summary>
	internal int Position
	{
		get;
	}


	/// <summary>Gets the columns of <c>INSERT</c> or the assigned columns of <c>UPDATE</c>.</summary>
	internal List<_SqlExpression._Column> Columns
	{
		get;
	} = [];


	/// <summary>Gets the rows of <c>INSERT</c> (values in the order of <see cref="Columns"/>) or, for <c>UPDATE</c>, one row with the
	///          assigned values.</summary>
	internal List<List<_SqlExpression>> Rows
	{
		get;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [enum] _Kind                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This enumeration defines the kinds of changes.</summary>
	internal enum _Kind: int
	{
		/// <summary><c>INSERT</c>.</summary>
		INSERT = 0,

		/// <summary><c>UPDATE</c>.</summary>
		UPDATE = 1,

		/// <summary><c>DELETE</c>.</summary>
		DELETE = 2
	}
}
