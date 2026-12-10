namespace Robbiblubber.Data.SharepointTables;

using System.Globalization;



/// <summary>This class translates parts of a condition into a Graph <c>$filter</c>.</summary>
/// <remarks><para>The condition is always evaluated completely on the client. The filter only reduces the items that are loaded,
///          so only conditions are translated that SharePoint evaluates the same way: the top-level <c>AND</c> parts of the
///          form <c>column = value</c> and <c>column LIKE 'text%'</c> on text and choice columns, and comparisons
///          (<c>= &lt;&gt; &lt; &gt; &lt;= &gt;=</c>) on number and currency columns.</para></remarks>
internal static class _GraphFilter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the parts of a condition that are combined with <c>AND</c>.</summary>
	/// <param name="expression">Condition.</param>
	/// <returns>Returns the parts.</returns>
	internal static IEnumerable<_SqlExpression> Conjuncts(_SqlExpression? expression)
	{
		if(expression is null) { yield break; }

		if((expression is _SqlExpression._Binary b) && (b.Operator == "AND"))
		{
			foreach(_SqlExpression i in Conjuncts(b.Left)) { yield return i; }
			foreach(_SqlExpression i in Conjuncts(b.Right)) { yield return i; }
			yield break;
		}
		yield return expression;
	}


	/// <summary>Translates a condition.</summary>
	/// <param name="expression">Condition with resolved columns.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <returns>Returns the filter, or NULL when no part can be translated.</returns>
	internal static string? Translate(_SqlExpression? expression, IReadOnlyDictionary<string, object?> parameters)
	{
		List<string> parts = [];
		foreach(_SqlExpression i in Conjuncts(expression))
		{
			if(_Translate(i, parameters) is string s) { parts.Add(s); }
		}
		return ((parts.Count == 0) ? null : string.Join(" and ", parts));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Translates a part of a condition.</summary>
	/// <param name="expression">Part.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <returns>Returns the filter, or NULL when the part cannot be translated.</returns>
	private static string? _Translate(_SqlExpression expression, IReadOnlyDictionary<string, object?> parameters)
	{
		if((expression is _SqlExpression._Predicate p) && (p.Kind == "LIKE") && (!p.Negated) &&
		   (p.Operand is _SqlExpression._Column pc) && _IsText(pc.Resolved) &&
		   _SqlEvaluator.TryGetConstant(p.Arguments[0], parameters, out object? pattern) && (pattern is string text))
		{
			string prefix = text.TrimEnd('%');
			if((prefix.Length == 0) || (prefix.Length == text.Length) || prefix.Contains('%') || prefix.Contains('_')) { return null; }
			return $"startswith({_Field(pc.Resolved!)}, {_Text(prefix)})";
		}

		if(expression is not _SqlExpression._Binary b) { return null; }
		string op = b.Operator;

		_SqlExpression._Column? c = (b.Left as _SqlExpression._Column);
		_SqlExpression other = b.Right;
		if(c is null)
		{
			c = (b.Right as _SqlExpression._Column);
			other = b.Left;
			op = _Flip(op);
		}
		if((c?.Resolved is not SharepointColumn column) || (!_SqlEvaluator.TryGetConstant(other, parameters, out object? value)) || (value is null)) { return null; }

		if(_IsText(column))
		{
			if((op != "=") || (value is not string s)) { return null; }
			return $"{_Field(column)} eq {_Text(s)}";
		}

		if((column.Type == SharepointColumnType.NUMBER) || (column.Type == SharepointColumnType.CURRENCY))
		{
			string? number = value switch
			{
				decimal d => d.ToString(CultureInfo.InvariantCulture),
				double f when double.IsFinite(f) => f.ToString("R", CultureInfo.InvariantCulture),
				string t when decimal.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal d) => d.ToString(CultureInfo.InvariantCulture),
				_ => null
			};
			string? graphOp = op switch { "=" => "eq", "<>" => "ne", "<" => "lt", ">" => "gt", "<=" => "le", ">=" => "ge", _ => null };
			if((number is null) || (graphOp is null)) { return null; }
			return $"{_Field(column)} {graphOp} {number}";
		}
		return null;
	}


	/// <summary>Checks if a column holds text that can be filtered.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the column is a text or choice column, otherwise returns FALSE.</returns>
	private static bool _IsText(SharepointColumn? column)
	{
		return ((column is not null) && ((column.Type == SharepointColumnType.TEXT) || (column.Type == SharepointColumnType.CHOICE)) &&
				(!column.Name.Equals("ContentType", StringComparison.OrdinalIgnoreCase)));
	}


	/// <summary>Swaps the sides of a comparison operator.</summary>
	/// <param name="op">Operator.</param>
	/// <returns>Returns the operator for swapped operands.</returns>
	private static string _Flip(string op)
	{
		return op switch { "<" => ">", ">" => "<", "<=" => ">=", ">=" => "<=", _ => op };
	}


	/// <summary>Gets the filter reference of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the reference.</returns>
	private static string _Field(SharepointColumn column)
	{
		return ("fields/" + column.Name);
	}


	/// <summary>Gets a text literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal.</returns>
	private static string _Text(string text)
	{
		return ("'" + text.Replace("'", "''") + "'");
	}
}
