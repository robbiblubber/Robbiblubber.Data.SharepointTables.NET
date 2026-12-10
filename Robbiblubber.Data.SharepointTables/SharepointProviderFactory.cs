namespace Robbiblubber.Data.SharepointTables;

using System.Data.Common;



/// <summary>This class creates the objects of the SharePoint lists driver.</summary>
/// <remarks>Register it with <c>DbProviderFactories.RegisterFactory("Robbiblubber.Data.SharepointTables", SharepointProviderFactory.Instance)</c>.</remarks>
public sealed class SharepointProviderFactory: DbProviderFactory
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private SharepointProviderFactory(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the instance of this class (the field name is required by <see cref="DbProviderFactories"/>).</summary>
	public static readonly SharepointProviderFactory Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderFactory                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override DbCommand CreateCommand()
	{
		return new SharepointCommand();
	}


	/// <inheritdoc/>
	public override DbConnection CreateConnection()
	{
		return new SharepointConnection();
	}


	/// <inheritdoc/>
	public override DbConnectionStringBuilder CreateConnectionStringBuilder()
	{
		return new SharepointConnectionStringBuilder();
	}


	/// <inheritdoc/>
	public override DbParameter CreateParameter()
	{
		return new SharepointParameter();
	}
}
