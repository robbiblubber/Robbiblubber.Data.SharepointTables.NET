namespace Robbiblubber.Data.SharepointTables;

using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;



/// <summary>This class represents a parameter of a <see cref="SharepointCommand"/>.</summary>
/// <remarks>Parameters are referenced in the statement by their name with <c>@</c> or <c>:</c>, for example <c>@id</c>.</remarks>
public sealed class SharepointParameter: DbParameter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parameter name.</summary>
	private string _ParameterName = string.Empty;

	/// <summary>Source column.</summary>
	private string _SourceColumn = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SharepointParameter(): base()
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Parameter name.</param>
	/// <param name="value">Value.</param>
	public SharepointParameter(string name, object? value): base()
	{
		ParameterName = name;
		Value = value;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbParameter                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override DbType DbType
	{
		get; set;
	} = DbType.Object;


	/// <inheritdoc/>
	public override ParameterDirection Direction
	{
		get { return ParameterDirection.Input; }
		set { if(value != ParameterDirection.Input) { throw new NotSupportedException("Only input parameters are supported."); } }
	}


	/// <inheritdoc/>
	public override bool IsNullable
	{
		get; set;
	} = true;


	/// <inheritdoc/>
	[AllowNull]
	public override string ParameterName
	{
		get { return _ParameterName; }
		set { _ParameterName = (value ?? string.Empty); }
	}


	/// <inheritdoc/>
	public override int Size
	{
		get; set;
	}


	/// <inheritdoc/>
	[AllowNull]
	public override string SourceColumn
	{
		get { return _SourceColumn; }
		set { _SourceColumn = (value ?? string.Empty); }
	}


	/// <inheritdoc/>
	public override bool SourceColumnNullMapping
	{
		get; set;
	}


	/// <inheritdoc/>
	public override object? Value
	{
		get; set;
	}


	/// <inheritdoc/>
	public override void ResetDbType()
	{
		DbType = DbType.Object;
	}
}
