namespace Robbiblubber.Data.SharepointTables;

using System.Collections;
using System.Data.Common;



/// <summary>This class represents the parameters of a <see cref="SharepointCommand"/>.</summary>
public sealed class SharepointParameterCollection: DbParameterCollection
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parameters.</summary>
	private readonly List<SharepointParameter> _Items = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the prefix of a parameter name.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name without <c>@</c>, <c>:</c> or <c>$</c>.</returns>
	private static string _Strip(string name)
	{
		return (((name.Length > 0) && ((name[0] == '@') || (name[0] == ':') || (name[0] == '$'))) ? name[1..] : name);
	}


	/// <summary>Casts a value to a parameter.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the parameter.</returns>
	/// <exception cref="ArgumentException">Thrown when the value is no <see cref="SharepointParameter"/>.</exception>
	private static SharepointParameter _Cast(object? value)
	{
		return ((value as SharepointParameter) ?? throw new ArgumentException("The value must be a SharepointParameter."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a parameter.</summary>
	/// <param name="name">Name.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the parameter.</returns>
	public SharepointParameter AddWithValue(string name, object? value)
	{
		SharepointParameter rval = new(name, value);
		_Items.Add(rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbParameterCollection                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override int Count
	{
		get { return _Items.Count; }
	}


	/// <inheritdoc/>
	public override object SyncRoot
	{
		get { return ((ICollection) _Items).SyncRoot; }
	}


	/// <inheritdoc/>
	public override int Add(object value)
	{
		_Items.Add(_Cast(value));
		return (_Items.Count - 1);
	}


	/// <inheritdoc/>
	public override void AddRange(Array values)
	{
		foreach(object? i in values) { _Items.Add(_Cast(i)); }
	}


	/// <inheritdoc/>
	public override void Clear()
	{
		_Items.Clear();
	}


	/// <inheritdoc/>
	public override bool Contains(object value)
	{
		return ((value is SharepointParameter p) && _Items.Contains(p));
	}


	/// <inheritdoc/>
	public override bool Contains(string value)
	{
		return (IndexOf(value) >= 0);
	}


	/// <inheritdoc/>
	public override void CopyTo(Array array, int index)
	{
		((ICollection) _Items).CopyTo(array, index);
	}


	/// <inheritdoc/>
	public override IEnumerator GetEnumerator()
	{
		return _Items.GetEnumerator();
	}


	/// <inheritdoc/>
	public override int IndexOf(object value)
	{
		return ((value is SharepointParameter p) ? _Items.IndexOf(p) : -1);
	}


	/// <inheritdoc/>
	public override int IndexOf(string parameterName)
	{
		string n = _Strip(parameterName);
		return _Items.FindIndex(m => string.Equals(_Strip(m.ParameterName), n, StringComparison.OrdinalIgnoreCase));
	}


	/// <inheritdoc/>
	public override void Insert(int index, object value)
	{
		_Items.Insert(index, _Cast(value));
	}


	/// <inheritdoc/>
	public override void Remove(object value)
	{
		if(value is SharepointParameter p) { _Items.Remove(p); }
	}


	/// <inheritdoc/>
	public override void RemoveAt(int index)
	{
		_Items.RemoveAt(index);
	}


	/// <inheritdoc/>
	public override void RemoveAt(string parameterName)
	{
		int i = IndexOf(parameterName);
		if(i >= 0) { _Items.RemoveAt(i); }
	}


	/// <inheritdoc/>
	protected override DbParameter GetParameter(int index)
	{
		return _Items[index];
	}


	/// <inheritdoc/>
	protected override DbParameter GetParameter(string parameterName)
	{
		int i = IndexOf(parameterName);
		if(i < 0) { throw new IndexOutOfRangeException($"Parameter not found: {parameterName}"); }
		return _Items[i];
	}


	/// <inheritdoc/>
	protected override void SetParameter(int index, DbParameter value)
	{
		_Items[index] = _Cast(value);
	}


	/// <inheritdoc/>
	protected override void SetParameter(string parameterName, DbParameter value)
	{
		int i = IndexOf(parameterName);
		if(i < 0) { _Items.Add(_Cast(value)); }
		else { _Items[i] = _Cast(value); }
	}
}
