namespace Robbiblubber.Data.SharepointTables;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;



/// <summary>This class evaluates conditions on the client.</summary>
/// <remarks><para>Conditions use three-valued logic: comparisons with NULL are unknown (NULL), and rows are only returned when the
///          condition is TRUE.</para>
///          <para>Text is compared case-insensitive. Numbers are compared as numbers, dates as dates (text is converted when the
///          other operand is a number, a date or a boolean value). Dates without offset are UTC.</para></remarks>
internal static class _SqlEvaluator
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Cached patterns of <c>LIKE</c>.</summary>
	private static readonly Dictionary<string, Regex> _Patterns = [];

	/// <summary>Synchronizes the patterns.</summary>
	private static readonly object _PatternLock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Converts a text to a date (UTC; dates without offset are UTC).</summary>
	/// <param name="text">Text.</param>
	/// <param name="rval">Date.</param>
	/// <returns>Returns TRUE if the text is a date, otherwise returns FALSE.</returns>
	internal static bool TryDate(string text, out DateTime rval)
	{
		return DateTime.TryParse(text, CultureInfo.InvariantCulture, (DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal), out rval);
	}


	/// <summary>Normalizes a value for comparisons: integers and floating point numbers become decimal or double, dates become UTC,
	///          lists become lists of normalized values and <see cref="DBNull"/> becomes NULL.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the normalized value.</returns>
	internal static object? Normalize(object? value)
	{
		switch(value)
		{
			case null: case DBNull: return null;
			case string or bool or decimal: return value;
			case double d: return d;
			case float f: return (double) f;
			case byte or sbyte or short or ushort or int or uint or long or ulong: return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
			case DateTime t: return ((t.Kind == DateTimeKind.Local) ? t.ToUniversalTime() : DateTime.SpecifyKind(t, DateTimeKind.Utc));
			case DateTimeOffset o: return o.UtcDateTime;
			case DateOnly d: return d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
			case char c: return c.ToString();
			case Enum e: return Convert.ToDecimal(e, CultureInfo.InvariantCulture);
			case IFormattable f: return f.ToString(null, CultureInfo.InvariantCulture);
			case System.Collections.IEnumerable e: return e.Cast<object?>().Select(Normalize).ToList();
		}
		return value.ToString();
	}


	/// <summary>Gets the text of a value.</summary>
	/// <param name="value">Value (normalized).</param>
	/// <returns>Returns the text.</returns>
	internal static string ToText(object value)
	{
		switch(value)
		{
			case string s: return s;
			case bool b: return (b ? "true" : "false");
			case DateTime t: return t.ToString("o", CultureInfo.InvariantCulture);
			case IFormattable f: return f.ToString(null, CultureInfo.InvariantCulture);
		}
		return (value.ToString() ?? string.Empty);
	}


	/// <summary>Compares two values.</summary>
	/// <param name="a">First value (normalized).</param>
	/// <param name="b">Second value (normalized).</param>
	/// <returns>Returns the comparison result, or NULL when a value is NULL.</returns>
	internal static int? Compare(object? a, object? b)
	{
		if((a is null) || (b is null)) { return null; }

		if(_IsNumber(a) && _IsNumber(b)) { return _CompareNumbers(a, b); }
		if((a is DateTime ta) && (b is DateTime tb)) { return ta.CompareTo(tb); }
		if((a is bool ba) && (b is bool bb)) { return ba.CompareTo(bb); }

		if(_IsNumber(a) && (b is bool nb)) { return _CompareNumbers(a, (nb ? 1m : 0m)); }
		if((a is bool na) && _IsNumber(b)) { return _CompareNumbers((na ? 1m : 0m), b); }

		if((a is string sa) && (b is not string)) { return -Compare(b, sa); }
		if(b is string sb)
		{
			if(_IsNumber(a) && _TryNumber(sb, out object n)) { return _CompareNumbers(a, n); }
			if((a is DateTime t) && TryDate(sb, out DateTime d)) { return t.CompareTo(d); }
			if((a is bool x) && _TryBool(sb, out bool y)) { return x.CompareTo(y); }
		}

		return string.Compare(ToText(a), ToText(b), CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
	}


	/// <summary>Gets the value of a parameter.</summary>
	/// <param name="parameter">Parameter.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="SharepointException">Thrown when the parameter is missing.</exception>
	internal static object? GetParameter(_SqlExpression._Parameter parameter, IReadOnlyDictionary<string, object?> parameters)
	{
		if(parameters.TryGetValue(parameter.Name, out object? rval)) { return rval; }
		throw new SharepointException($"The parameter @{parameter.Name} has no value.") { Position = parameter.Position };
	}


	/// <summary>Gets the constant value of an operand (literal or parameter).</summary>
	/// <param name="expression">Operand.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <param name="rval">Value.</param>
	/// <returns>Returns TRUE if the operand is constant, otherwise returns FALSE.</returns>
	internal static bool TryGetConstant(_SqlExpression expression, IReadOnlyDictionary<string, object?> parameters, out object? rval)
	{
		switch(expression)
		{
			case _SqlExpression._Literal l: rval = l.Value; return true;
			case _SqlExpression._Parameter p: rval = GetParameter(p, parameters); return true;
		}
		rval = null;
		return false;
	}


	/// <summary>Evaluates a condition.</summary>
	/// <param name="expression">Condition.</param>
	/// <param name="row">Function that gets the (normalized) value of a column.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <returns>Returns TRUE, FALSE or NULL (unknown).</returns>
	/// <exception cref="SharepointException">Thrown when a parameter is missing or a value is no condition.</exception>
	internal static bool? Test(_SqlExpression expression, Func<_SqlExpression._Column, object?> row, IReadOnlyDictionary<string, object?> parameters)
	{
		switch(expression)
		{
			case _SqlExpression._Binary b when (b.Operator == "AND"):
			{
				bool? l = Test(b.Left, row, parameters);
				if(l == false) { return false; }
				bool? r = Test(b.Right, row, parameters);
				if(r == false) { return false; }
				return (((l == true) && (r == true)) ? true : null);
			}
			case _SqlExpression._Binary b when (b.Operator == "OR"):
			{
				bool? l = Test(b.Left, row, parameters);
				if(l == true) { return true; }
				bool? r = Test(b.Right, row, parameters);
				if(r == true) { return true; }
				return (((l == false) && (r == false)) ? false : null);
			}
			case _SqlExpression._Binary b:
			{
				int? c = Compare(_GetValue(b.Left, row, parameters), _GetValue(b.Right, row, parameters));
				if(c is null) { return null; }
				switch(b.Operator)
				{
					case "=": return (c == 0);
					case "<>": return (c != 0);
					case "<": return (c < 0);
					case ">": return (c > 0);
					case "<=": return (c <= 0);
					case ">=": return (c >= 0);
				}
				throw new SharepointException($"Unknown operator: {b.Operator}") { Position = b.Position };
			}
			case _SqlExpression._Not n:
			{
				bool? v = Test(n.Operand, row, parameters);
				return ((v is null) ? null : (!v.Value));
			}
			case _SqlExpression._Predicate p:
				return _TestPredicate(p, row, parameters);
		}

		object? value = _GetValue(expression, row, parameters);
		switch(value)
		{
			case null: return null;
			case bool v: return v;
			case decimal or double: return (_CompareNumbers(value, 0m) != 0);
			case string s when _TryBool(s, out bool v): return v;
		}
		throw new SharepointException("The value is no condition.") { Position = expression.Position };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Evaluates a predicate.</summary>
	/// <param name="p">Predicate.</param>
	/// <param name="row">Function that gets the (normalized) value of a column.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <returns>Returns TRUE, FALSE or NULL (unknown).</returns>
	private static bool? _TestPredicate(_SqlExpression._Predicate p, Func<_SqlExpression._Column, object?> row, IReadOnlyDictionary<string, object?> parameters)
	{
		object? value = _GetValue(p.Operand, row, parameters);
		bool? rval;

		switch(p.Kind)
		{
			case "NULL":
				rval = (value is null);
				break;
			case "LIKE":
			{
				object? pattern = _GetValue(p.Arguments[0], row, parameters);
				if((value is null) || (pattern is null)) { return null; }
				rval = _GetPattern(ToText(pattern)).IsMatch(ToText(value));
				break;
			}
			case "IN":
			{
				rval = false;
				foreach(_SqlExpression i in p.Arguments)
				{
					int? c = Compare(value, _GetValue(i, row, parameters));
					if(c == 0) { rval = true; break; }
					if(c is null) { rval = null; }
				}
				break;
			}
			case "BETWEEN":
			{
				int? low = Compare(value, _GetValue(p.Arguments[0], row, parameters));
				int? high = Compare(value, _GetValue(p.Arguments[1], row, parameters));
				if((low < 0) || (high > 0)) { rval = false; }
				else if((low is null) || (high is null)) { rval = null; }
				else { rval = true; }
				break;
			}
			default:
				throw new SharepointException($"Unknown predicate: {p.Kind}") { Position = p.Position };
		}

		if(rval is null) { return null; }
		return (p.Negated ? (!rval.Value) : rval.Value);
	}


	/// <summary>Gets the regular expression of a <c>LIKE</c> pattern.</summary>
	/// <param name="pattern">Pattern with <c>%</c> and <c>_</c>.</param>
	/// <returns>Returns the expression.</returns>
	private static Regex _GetPattern(string pattern)
	{
		lock(_PatternLock)
		{
			if(_Patterns.TryGetValue(pattern, out Regex? rval)) { return rval; }

			StringBuilder re = new("^");
			foreach(char c in pattern)
			{
				if(c == '%') { re.Append(".*"); }
				else if(c == '_') { re.Append('.'); }
				else { re.Append(Regex.Escape(c.ToString())); }
			}
			re.Append('$');

			rval = new Regex(re.ToString(), RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
			if(_Patterns.Count > 256) { _Patterns.Clear(); }
			_Patterns[pattern] = rval;
			return rval;
		}
	}


	/// <summary>Gets the value of an operand.</summary>
	/// <param name="expression">Operand.</param>
	/// <param name="row">Function that gets the value of a column.</param>
	/// <param name="parameters">Parameter values (normalized).</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="SharepointException">Thrown when a parameter is missing.</exception>
	private static object? _GetValue(_SqlExpression expression, Func<_SqlExpression._Column, object?> row, IReadOnlyDictionary<string, object?> parameters)
	{
		switch(expression)
		{
			case _SqlExpression._Column c: return row(c);
			case _SqlExpression._Literal l: return l.Value;
			case _SqlExpression._Parameter p: return GetParameter(p, parameters);
		}
		bool? rval = Test(expression, row, parameters);
		return ((rval is null) ? null : rval.Value);
	}


	/// <summary>Checks if a value is a number.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns TRUE if the value is a number, otherwise returns FALSE.</returns>
	private static bool _IsNumber(object value)
	{
		return ((value is decimal) || (value is double));
	}


	/// <summary>Converts a text to a number.</summary>
	/// <param name="text">Text.</param>
	/// <param name="rval">Number.</param>
	/// <returns>Returns TRUE if the text is a number, otherwise returns FALSE.</returns>
	private static bool _TryNumber(string text, out object rval)
	{
		if(decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal d)) { rval = d; return true; }
		if(double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double f)) { rval = f; return true; }
		rval = 0m;
		return false;
	}


	/// <summary>Converts a text to a boolean value.</summary>
	/// <param name="text">Text.</param>
	/// <param name="rval">Value.</param>
	/// <returns>Returns TRUE if the text is a boolean value, otherwise returns FALSE.</returns>
	private static bool _TryBool(string text, out bool rval)
	{
		switch(text.Trim().ToLowerInvariant())
		{
			case "true": case "1": case "yes": case "y": rval = true; return true;
			case "false": case "0": case "no": case "n": rval = false; return true;
		}
		rval = false;
		return false;
	}


	/// <summary>Compares two numbers.</summary>
	/// <param name="a">First number.</param>
	/// <param name="b">Second number.</param>
	/// <returns>Returns the comparison result.</returns>
	private static int _CompareNumbers(object a, object b)
	{
		if((a is decimal x) && (b is decimal y)) { return x.CompareTo(y); }
		return Convert.ToDouble(a, CultureInfo.InvariantCulture).CompareTo(Convert.ToDouble(b, CultureInfo.InvariantCulture));
	}
}
