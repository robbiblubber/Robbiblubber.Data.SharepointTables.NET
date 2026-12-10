namespace Robbiblubber.Data.SharepointTables;

using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;



/// <summary>This class represents a statement executed on a <see cref="SharepointConnection"/>.</summary>
/// <remarks><para>Supported statements: <c>SELECT [TOP n] * | columns FROM list [[AS] alias] [WHERE …] [ORDER BY …]
///          [LIMIT n [OFFSET m]]</c>. The list is named by its display name, URL name or ID; columns by their internal name or
///          display name. Names with spaces are quoted with <c>"…"</c>, <c>[…]</c> or <c>`…`</c>.</para>
///          <para>Conditions: <c>= &lt;&gt; != &lt; &gt; &lt;= &gt;=</c>, <c>AND OR NOT</c>, <c>IS [NOT] NULL</c>, <c>[NOT] LIKE</c>,
///          <c>[NOT] IN (…)</c>, <c>[NOT] BETWEEN … AND …</c>. Text is compared case-insensitive.</para>
///          <para>Parameters are written as <c>@name</c>, <c>:name</c> or <c>$name</c>.</para>
///          <para><c>*</c> selects the <c>ID</c> and all columns that are not system columns (see
///          <see cref="SharepointColumn.IsSystem"/>); system columns can be selected by name.</para>
///          <para>Changes: <c>INSERT INTO list (columns) VALUES (values)[, (values) …]</c>, <c>UPDATE list SET column = value[, …]
///          [WHERE …]</c>, <c>DELETE FROM list [WHERE …]</c>; values are literals and parameters. The IDs of inserted items are in
///          <see cref="InsertedIds"/>. <c>UPDATE</c> and <c>DELETE</c> evaluate the condition like <c>SELECT</c> and change each item
///          only if it was not changed in the meantime (ETag); <see cref="DbCommand.ExecuteNonQuery"/> returns the number of
///          changed items. SharePoint has no transactions: items changed before an error stay changed.</para>
///          <para>Definitions: <c>CREATE TABLE</c>, <c>ALTER TABLE … ADD/DROP/ALTER COLUMN</c> and <c>DROP TABLE</c> create, change and
///          delete lists and their columns (see the column types of <see cref="SharepointColumnType"/>);
///          <see cref="DbCommand.ExecuteNonQuery"/> returns -1. They need the permission to manage lists.</para></remarks>
public sealed class SharepointCommand: DbCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Command text.</summary>
	private string _CommandText = string.Empty;

	/// <summary>Parameters.</summary>
	private readonly SharepointParameterCollection _Parameters = new();

	/// <summary>Cancellation of the running statement, if any.</summary>
	private CancellationTokenSource? _Cancel;

	/// <summary>Synchronizes the cancellation.</summary>
	private readonly object _CancelLock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SharepointCommand(): base()
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="commandText">Command text.</param>
	/// <param name="connection">Connection.</param>
	public SharepointCommand(string commandText, SharepointConnection? connection = null): base()
	{
		CommandText = commandText;
		Connection = connection;
	}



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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the parameter values.</summary>
	/// <returns>Returns the normalized values by name without prefix.</returns>
	private Dictionary<string, object?> _GetParameters()
	{
		Dictionary<string, object?> rval = new(StringComparer.OrdinalIgnoreCase);
		foreach(SharepointParameter i in _Parameters) { rval[_Strip(i.ParameterName)] = _SqlEvaluator.Normalize(i.Value); }
		return rval;
	}


	/// <summary>Executes the statement.</summary>
	/// <param name="behavior">Behavior.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the reader.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the statement is invalid or a request fails.</exception>
	/// <exception cref="NotSupportedException">Thrown when the statement is not supported yet.</exception>
	private async Task<SharepointDataReader> _ExecuteAsync(CommandBehavior behavior, CancellationToken cancellationToken)
	{
		SharepointConnection connection = (Connection ?? throw new InvalidOperationException("The command has no connection."));
		if(connection.State != ConnectionState.Open) { throw new InvalidOperationException("The connection is not open."); }

		cancellationToken.ThrowIfCancellationRequested();
		_SqlStatement statement = _SqlParser.Parse(_CommandText);

		CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		lock(_CancelLock) { _Cancel = cts; }
		try
		{
			LastFilter = null;
			LastItemId = null;
			InsertedIds = [];
			if(statement is _SqlDdl ddl)
			{
				SharepointList list = await _DdlExecutor.ExecuteAsync(connection, ddl, _GetParameters(), cts.Token).ConfigureAwait(false);
				return SharepointDataReader._CreateForChange(connection, list, -1, behavior);
			}
			if(statement is _SqlChange change)
			{
				(SharepointList list, int count, IReadOnlyList<int> inserted) = await _ChangeExecutor.ExecuteAsync(connection, change, _GetParameters(), cts.Token).ConfigureAwait(false);
				InsertedIds = inserted;
				return SharepointDataReader._CreateForChange(connection, list, count, behavior);
			}

			_SqlQuery query = await _SqlQuery.CreateAsync(connection, (_SqlSelect) statement, _GetParameters(), cts.Token).ConfigureAwait(false);
			LastFilter = query.Filter;
			LastItemId = query.ItemId;
			return await SharepointDataReader._CreateAsync(connection, query, behavior, cts.Token).ConfigureAwait(false);
		}
		catch(OperationCanceledException) when (cts.IsCancellationRequested && (!cancellationToken.IsCancellationRequested))
		{
			throw new OperationCanceledException("The command was cancelled.");
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the Graph filter of the last statement, if any (for tests and diagnostics).</summary>
	internal string? LastFilter
	{
		get; private set;
	}


	/// <summary>Gets the item ID of the last statement, if it was loaded directly (for tests and diagnostics).</summary>
	internal int? LastItemId
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the IDs of the items inserted by the last <c>INSERT</c>, in the order of the values.</summary>
	public IReadOnlyList<int> InsertedIds
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the connection.</summary>
	public new SharepointConnection? Connection
	{
		get; set;
	}


	/// <summary>Gets the parameters.</summary>
	public new SharepointParameterCollection Parameters
	{
		get { return _Parameters; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes the statement and returns a reader.</summary>
	/// <returns>Returns the reader.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the statement is invalid or a request fails.</exception>
	public new SharepointDataReader ExecuteReader()
	{
		return ExecuteReader(CommandBehavior.Default);
	}


	/// <summary>Executes the statement and returns a reader.</summary>
	/// <param name="behavior">Behavior.</param>
	/// <returns>Returns the reader.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the statement is invalid or a request fails.</exception>
	public new SharepointDataReader ExecuteReader(CommandBehavior behavior)
	{
		return Task.Run(() => _ExecuteAsync(behavior, CancellationToken.None)).GetAwaiter().GetResult();
	}


	/// <summary>Executes the statement and returns a reader.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the reader.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the statement is invalid or a request fails.</exception>
	public new Task<SharepointDataReader> ExecuteReaderAsync(CancellationToken cancellationToken = default)
	{
		return _ExecuteAsync(CommandBehavior.Default, cancellationToken);
	}


	/// <summary>Executes the statement and returns a reader.</summary>
	/// <param name="behavior">Behavior.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the reader.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the statement is invalid or a request fails.</exception>
	public new Task<SharepointDataReader> ExecuteReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken = default)
	{
		return _ExecuteAsync(behavior, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbCommand                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override string CommandText
	{
		get { return _CommandText; }
		set { _CommandText = (value ?? string.Empty); }
	}


	/// <inheritdoc/>
	public override int CommandTimeout
	{
		get; set;
	} = 30;


	/// <inheritdoc/>
	public override CommandType CommandType
	{
		get { return CommandType.Text; }
		set { if(value != CommandType.Text) { throw new NotSupportedException("Only text commands are supported."); } }
	}


	/// <inheritdoc/>
	public override bool DesignTimeVisible
	{
		get; set;
	}


	/// <inheritdoc/>
	public override UpdateRowSource UpdatedRowSource
	{
		get; set;
	}


	/// <inheritdoc/>
	protected override DbConnection? DbConnection
	{
		get { return Connection; }
		set { Connection = ((value is null) ? null : ((value as SharepointConnection) ?? throw new ArgumentException("The connection must be a SharepointConnection."))); }
	}


	/// <inheritdoc/>
	protected override DbParameterCollection DbParameterCollection
	{
		get { return _Parameters; }
	}


	/// <inheritdoc/>
	/// <remarks>SharePoint lists do not support transactions; only NULL can be set.</remarks>
	protected override DbTransaction? DbTransaction
	{
		get { return null; }
		set { if(value is not null) { throw new NotSupportedException("SharePoint lists do not support transactions."); } }
	}


	/// <inheritdoc/>
	/// <remarks>Cancels the requests of the running statement and of readers that are still reading.</remarks>
	public override void Cancel()
	{
		lock(_CancelLock) { _Cancel?.Cancel(); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the number of changed items; a <c>SELECT</c> is executed and returns -1.</remarks>
	public override int ExecuteNonQuery()
	{
		return Task.Run(() => ExecuteNonQueryAsync(CancellationToken.None)).GetAwaiter().GetResult();
	}


	/// <inheritdoc/>
	/// <remarks>Returns the number of changed items; a <c>SELECT</c> is executed and returns -1.</remarks>
	public override async Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
	{
		await using SharepointDataReader r = await _ExecuteAsync(CommandBehavior.Default, cancellationToken).ConfigureAwait(false);
		return r.RecordsAffected;
	}


	/// <inheritdoc/>
	public override object? ExecuteScalar()
	{
		return Task.Run(() => ExecuteScalarAsync(CancellationToken.None)).GetAwaiter().GetResult();
	}


	/// <inheritdoc/>
	public override async Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
	{
		await using SharepointDataReader r = await _ExecuteAsync(CommandBehavior.SingleRow, cancellationToken).ConfigureAwait(false);
		if((!await r.ReadAsync(cancellationToken).ConfigureAwait(false)) || (r.FieldCount == 0)) { return null; }
		return r.GetValue(0);
	}


	/// <inheritdoc/>
	public override void Prepare()
	{}


	/// <inheritdoc/>
	protected override DbParameter CreateDbParameter()
	{
		return new SharepointParameter();
	}


	/// <inheritdoc/>
	protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
	{
		return ExecuteReader(behavior);
	}


	/// <inheritdoc/>
	protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
	{
		return await _ExecuteAsync(behavior, cancellationToken).ConfigureAwait(false);
	}
}
