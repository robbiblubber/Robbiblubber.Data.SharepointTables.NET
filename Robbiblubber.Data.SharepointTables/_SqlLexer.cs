namespace Robbiblubber.Data.SharepointTables;

using System.Text;



/// <summary>This class splits a statement into tokens.</summary>
internal static class _SqlLexer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a syntax error.</summary>
	/// <param name="message">Message.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the exception.</returns>
	internal static SharepointException _Error(string message, int position)
	{
		return new SharepointException(message, null, "syntaxError", null) { Position = position };
	}


	/// <summary>Splits a statement into tokens.</summary>
	/// <param name="text">Statement.</param>
	/// <returns>Returns the tokens, ending with a token of kind END.</returns>
	/// <exception cref="SharepointException">Thrown when the statement contains invalid characters or unterminated quotes.</exception>
	internal static List<_SqlToken> Tokenize(string text)
	{
		List<_SqlToken> rval = [];
		int i = 0;
		while(i < text.Length)
		{
			char c = text[i];
			int start = i;

			if(char.IsWhiteSpace(c)) { i++; continue; }

			if((c == '-') && ((i + 1) < text.Length) && (text[i + 1] == '-'))
			{
				while((i < text.Length) && (text[i] != '\n')) { i++; }
				continue;
			}
			if((c == '/') && ((i + 1) < text.Length) && (text[i + 1] == '*'))
			{
				int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
				if(end < 0) { throw _Error("Unterminated comment.", start); }
				i = (end + 2);
				continue;
			}

			if(_IsWordStart(c))
			{
				while((i < text.Length) && _IsWordPart(text[i])) { i++; }
				rval.Add(new _SqlToken(_SqlToken._Kind.WORD, text[start..i], start));
				continue;
			}

			if(c == '\'') { rval.Add(new _SqlToken(_SqlToken._Kind.STRING, _ReadQuoted(text, ref i, '\''), start)); continue; }
			if(c == '"') { rval.Add(new _SqlToken(_SqlToken._Kind.QUOTED, _ReadQuoted(text, ref i, '"'), start)); continue; }
			if(c == '`') { rval.Add(new _SqlToken(_SqlToken._Kind.QUOTED, _ReadQuoted(text, ref i, '`'), start)); continue; }
			if(c == '[') { rval.Add(new _SqlToken(_SqlToken._Kind.QUOTED, _ReadQuoted(text, ref i, ']'), start)); continue; }

			if(char.IsDigit(c) || ((c == '.') && ((i + 1) < text.Length) && char.IsDigit(text[i + 1])))
			{
				while((i < text.Length) && (char.IsDigit(text[i]) || (text[i] == '.'))) { i++; }
				if((i < text.Length) && ((text[i] == 'e') || (text[i] == 'E')))
				{
					int j = (i + 1);
					if((j < text.Length) && ((text[j] == '+') || (text[j] == '-'))) { j++; }
					if((j < text.Length) && char.IsDigit(text[j]))
					{
						i = j;
						while((i < text.Length) && char.IsDigit(text[i])) { i++; }
					}
				}
				rval.Add(new _SqlToken(_SqlToken._Kind.NUMBER, text[start..i], start));
				continue;
			}

			if(((c == '@') || (c == ':') || (c == '$')) && ((i + 1) < text.Length) && _IsWordPart(text[i + 1]))
			{
				i++;
				while((i < text.Length) && _IsWordPart(text[i])) { i++; }
				rval.Add(new _SqlToken(_SqlToken._Kind.PARAMETER, text[(start + 1)..i], start));
				continue;
			}

			if(((i + 1) < text.Length) && ((text.Substring(i, 2) is "<>" or "!=" or "<=" or ">=")))
			{
				rval.Add(new _SqlToken(_SqlToken._Kind.SYMBOL, text.Substring(i, 2), start));
				i += 2;
				continue;
			}
			if("=<>(),.*;-+".Contains(c))
			{
				rval.Add(new _SqlToken(_SqlToken._Kind.SYMBOL, c.ToString(), start));
				i++;
				continue;
			}

			throw _Error($"Unexpected character '{c}'.", start);
		}
		rval.Add(new _SqlToken(_SqlToken._Kind.END, string.Empty, text.Length));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if a character can start an identifier.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if it can, otherwise returns FALSE.</returns>
	private static bool _IsWordStart(char c)
	{
		return (char.IsLetter(c) || (c == '_'));
	}


	/// <summary>Checks if a character can be part of an identifier.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if it can, otherwise returns FALSE.</returns>
	private static bool _IsWordPart(char c)
	{
		return (char.IsLetterOrDigit(c) || (c == '_'));
	}


	/// <summary>Reads a quoted text; the closing quote is escaped by doubling it.</summary>
	/// <param name="text">Statement.</param>
	/// <param name="i">Position of the opening quote; afterwards behind the closing quote.</param>
	/// <param name="close">Closing quote.</param>
	/// <returns>Returns the text without quotes.</returns>
	/// <exception cref="SharepointException">Thrown when the quote is not closed.</exception>
	private static string _ReadQuoted(string text, ref int i, char close)
	{
		int start = i;
		StringBuilder rval = new();
		i++;
		while(true)
		{
			if(i >= text.Length) { throw _Error("Unterminated " + ((close == '\'') ? "string" : "identifier") + ".", start); }
			if(text[i] == close)
			{
				if(((i + 1) < text.Length) && (text[i + 1] == close))
				{
					rval.Append(close);
					i += 2;
					continue;
				}
				i++;
				return rval.ToString();
			}
			rval.Append(text[i++]);
		}
	}
}
