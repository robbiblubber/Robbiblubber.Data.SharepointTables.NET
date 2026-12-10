namespace Robbiblubber.Data.SharepointTables;



/// <summary>This class represents a token of a statement.</summary>
internal sealed class _SqlToken
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="kind">Token kind.</param>
	/// <param name="text">Text (identifiers unquoted, strings without quotes).</param>
	/// <param name="position">Position in the statement.</param>
	public _SqlToken(_Kind kind, string text, int position)
	{
		Kind = kind;
		Text = text;
		Position = position;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the token kind.</summary>
	internal _Kind Kind
	{
		get;
	}


	/// <summary>Gets the text.</summary>
	internal string Text
	{
		get;
	}


	/// <summary>Gets the position in the statement.</summary>
	internal int Position
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if the token is a keyword (an unquoted identifier with this text).</summary>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns TRUE if the token is the keyword, otherwise returns FALSE.</returns>
	internal bool Is(string keyword)
	{
		return ((Kind == _Kind.WORD) && Text.Equals(keyword, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Checks if the token is a symbol.</summary>
	/// <param name="symbol">Symbol.</param>
	/// <returns>Returns TRUE if the token is the symbol, otherwise returns FALSE.</returns>
	internal bool IsSymbol(string symbol)
	{
		return ((Kind == _Kind.SYMBOL) && (Text == symbol));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return ((Kind == _Kind.END) ? "end of statement" : Text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [enum] _Kind                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This enumeration defines the token kinds.</summary>
	internal enum _Kind: int
	{
		/// <summary>Unquoted identifier or keyword.</summary>
		WORD = 0,

		/// <summary>Quoted identifier.</summary>
		QUOTED = 1,

		/// <summary>String literal.</summary>
		STRING = 2,

		/// <summary>Number literal.</summary>
		NUMBER = 3,

		/// <summary>Parameter (<c>@name</c>, <c>:name</c>, <c>$name</c>).</summary>
		PARAMETER = 4,

		/// <summary>Operator or punctuation.</summary>
		SYMBOL = 5,

		/// <summary>End of the statement.</summary>
		END = 6
	}
}
