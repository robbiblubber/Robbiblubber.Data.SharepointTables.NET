namespace Robbiblubber.Data.SharepointTables;

using System.Collections;
using System.Collections.ObjectModel;
using System.Data;
using System.Data.Common;
using System.Globalization;



/// <summary>This class reads the rows of a <c>SELECT</c> statement.</summary>
/// <remarks><para>Items are loaded page by page while reading (see <see cref="SharepointConnectionStringBuilder.PageSize"/>);
///          statements with <c>ORDER BY</c> load all matching items before the first row.</para>
///          <para>The column schema (<see cref="GetColumnSchema"/>) names the list as base table and the internal column name as
///          base column, and marks the <c>ID</c> column as key, so that tools can edit the rows.</para>
///          <para>Values: numbers are <see cref="double"/>, currency is <see cref="decimal"/>, dates are <see cref="DateTime"/> in
///          UTC, lookup and person columns return the ID of the item or user, and multiple values are joined with
///          <c>"; "</c>.</para></remarks>
public sealed class SharepointDataReader: DbDataReader, IDbColumnSchemaGenerator
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Query, or NULL for a statement without result columns.</summary>
	private readonly _SqlQuery? _Query;

	/// <summary>List.</summary>
	private readonly SharepointList _List;

	/// <summary>Number of changed items, or -1 for a query.</summary>
	private readonly int _RecordsAffected = -1;

	/// <summary>Behavior.</summary>
	private readonly CommandBehavior _Behavior;

	/// <summary>Rows.</summary>
	private IAsyncEnumerator<object?[]>? _Rows;

	/// <summary>Row that was loaded in advance, if any.</summary>
	private object?[]? _Pending;

	/// <summary>Current row.</summary>
	private object?[]? _Current;

	/// <summary>Determines if the statement has rows.</summary>
	private bool _HasRows;

	/// <summary>Determines if the reader is closed.</summary>
	private bool _Closed;

	/// <summary>Number of rows read.</summary>
	private int _Count;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="query">Query, or NULL for a statement without result columns.</param>
	/// <param name="list">List.</param>
	/// <param name="behavior">Behavior.</param>
	/// <param name="rows">Rows, or NULL for no rows.</param>
	/// <param name="recordsAffected">Number of changed items, or -1 for a query.</param>
	private SharepointDataReader(_SqlQuery? query, SharepointList list, CommandBehavior behavior, IAsyncEnumerator<object?[]>? rows, int recordsAffected): base()
	{
		_Query = query;
		_List = list;
		_Behavior = behavior;
		_Rows = rows;
		_RecordsAffected = recordsAffected;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a reader and loads the first row.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="query">Query.</param>
	/// <param name="behavior">Behavior.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the reader.</returns>
	/// <exception cref="SharepointException">Thrown when a request fails.</exception>
	internal static async Task<SharepointDataReader> _CreateAsync(SharepointConnection connection, _SqlQuery query, CommandBehavior behavior, CancellationToken cancellationToken)
	{
		bool schemaOnly = behavior.HasFlag(CommandBehavior.SchemaOnly);
		SharepointDataReader rval = new(query, query.List, behavior, (schemaOnly ? null : query.GetRowsAsync(cancellationToken).GetAsyncEnumerator(cancellationToken)), -1)
		{
			Connection = connection
		};

		try
		{
			if((rval._Rows is not null) && (await rval._Rows.MoveNextAsync().ConfigureAwait(false)))
			{
				rval._Pending = rval._Rows.Current;
				rval._HasRows = true;
			}
		}
		catch
		{
			await rval.CloseAsync().ConfigureAwait(false);
			throw;
		}
		return rval;
	}



	/// <summary>Creates a reader for a statement that changed items; it has no columns and no rows.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="list">List.</param>
	/// <param name="count">Number of changed items.</param>
	/// <param name="behavior">Behavior.</param>
	/// <returns>Returns the reader.</returns>
	internal static SharepointDataReader _CreateForChange(SharepointConnection connection, SharepointList list, int count, CommandBehavior behavior)
	{
		return new SharepointDataReader(null, list, behavior, null, count) { Connection = connection };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the next row from the source.</summary>
	/// <returns>Returns TRUE if a row was read, otherwise returns FALSE.</returns>
	private async Task<bool> _ReadNextAsync()
	{
		_Current = null;
		if((_Rows is null) || (_Behavior.HasFlag(CommandBehavior.SingleRow) && (_Count >= 1))) { return false; }

		if(!await _Rows.MoveNextAsync().ConfigureAwait(false))
		{
			await _Rows.DisposeAsync().ConfigureAwait(false);
			_Rows = null;
			return false;
		}
		_Current = _Rows.Current;
		_Count++;
		return true;
	}


	/// <summary>Gets the current row or throws.</summary>
	/// <returns>Returns the row.</returns>
	/// <exception cref="InvalidOperationException">Thrown when there is no current row.</exception>
	private object?[] _Row()
	{
		if(_Closed) { throw new InvalidOperationException("The reader is closed."); }
		return (_Current ?? throw new InvalidOperationException("There is no current row."));
	}


	/// <summary>Checks a column index.</summary>
	/// <param name="ordinal">Index.</param>
	/// <exception cref="IndexOutOfRangeException">Thrown when the index is out of range.</exception>
	private void _Check(int ordinal)
	{
		if((ordinal < 0) || (ordinal >= FieldCount)) { throw new IndexOutOfRangeException($"There is no column {ordinal}."); }
	}


	/// <summary>Gets a value or throws when it is NULL.</summary>
	/// <param name="ordinal">Index.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="InvalidCastException">Thrown when the value is NULL.</exception>
	private object _NotNull(int ordinal)
	{
		_Check(ordinal);
		return (_Row()[ordinal] ?? throw new InvalidCastException($"The value of column {GetName(ordinal)} is NULL."));
	}


	/// <summary>Gets the text of a value.</summary>
	/// <param name="ordinal">Index.</param>
	/// <returns>Returns the text.</returns>
	private string _GetText(int ordinal)
	{
		object v = _NotNull(ordinal);
		return ((v is string s) ? s : _SqlEvaluator.ToText(v));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the connection.</summary>
	internal SharepointConnection? Connection
	{
		get; private init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the list that is read.</summary>
	public SharepointList List
	{
		get { return _List; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SharePoint column of a result column.</summary>
	/// <param name="ordinal">Index.</param>
	/// <returns>Returns the column.</returns>
	/// <exception cref="IndexOutOfRangeException">Thrown when the index is out of range.</exception>
	public SharepointColumn GetSharepointColumn(int ordinal)
	{
		_Check(ordinal);
		return _Query!.GetColumn(ordinal);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbDataReader                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override object this[int ordinal]
	{
		get { return GetValue(ordinal); }
	}


	/// <inheritdoc/>
	public override object this[string name]
	{
		get { return GetValue(GetOrdinal(name)); }
	}


	/// <inheritdoc/>
	public override int Depth
	{
		get { return 0; }
	}


	/// <inheritdoc/>
	public override int FieldCount
	{
		get { return (_Query?.FieldCount ?? 0); }
	}


	/// <inheritdoc/>
	public override bool HasRows
	{
		get { return _HasRows; }
	}


	/// <inheritdoc/>
	public override bool IsClosed
	{
		get { return _Closed; }
	}


	/// <inheritdoc/>
	public override int RecordsAffected
	{
		get { return _RecordsAffected; }
	}


	/// <inheritdoc/>
	public override bool GetBoolean(int ordinal)
	{
		object v = _NotNull(ordinal);
		return ((v is bool b) ? b : Convert.ToBoolean(v, CultureInfo.InvariantCulture));
	}


	/// <inheritdoc/>
	public override byte GetByte(int ordinal)
	{
		return Convert.ToByte(_NotNull(ordinal), CultureInfo.InvariantCulture);
	}


	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">Always thrown; lists have no binary columns.</exception>
	public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length)
	{
		throw new NotSupportedException("SharePoint lists have no binary columns.");
	}


	/// <inheritdoc/>
	public override char GetChar(int ordinal)
	{
		string s = _GetText(ordinal);
		return ((s.Length > 0) ? s[0] : throw new InvalidCastException($"The value of column {GetName(ordinal)} is empty."));
	}


	/// <inheritdoc/>
	public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length)
	{
		string s = _GetText(ordinal);
		if(buffer is null) { return s.Length; }

		int n = (int) Math.Max(0, Math.Min(length, (s.Length - dataOffset)));
		if(n > 0) { s.CopyTo((int) dataOffset, buffer, bufferOffset, n); }
		return n;
	}


	/// <inheritdoc/>
	public override string GetDataTypeName(int ordinal)
	{
		return GetSharepointColumn(ordinal).DataTypeName;
	}


	/// <inheritdoc/>
	public override DateTime GetDateTime(int ordinal)
	{
		object v = _NotNull(ordinal);
		return ((v is DateTime t) ? t : Convert.ToDateTime(v, CultureInfo.InvariantCulture));
	}


	/// <inheritdoc/>
	public override decimal GetDecimal(int ordinal)
	{
		return Convert.ToDecimal(_NotNull(ordinal), CultureInfo.InvariantCulture);
	}


	/// <inheritdoc/>
	public override double GetDouble(int ordinal)
	{
		return Convert.ToDouble(_NotNull(ordinal), CultureInfo.InvariantCulture);
	}


	/// <inheritdoc/>
	public override IEnumerator GetEnumerator()
	{
		return new DbEnumerator(this, _Behavior.HasFlag(CommandBehavior.CloseConnection));
	}


	/// <inheritdoc/>
	public override Type GetFieldType(int ordinal)
	{
		return GetSharepointColumn(ordinal).ClrType;
	}


	/// <inheritdoc/>
	public override float GetFloat(int ordinal)
	{
		return Convert.ToSingle(_NotNull(ordinal), CultureInfo.InvariantCulture);
	}


	/// <inheritdoc/>
	public override Guid GetGuid(int ordinal)
	{
		return Guid.Parse(_GetText(ordinal));
	}


	/// <inheritdoc/>
	public override short GetInt16(int ordinal)
	{
		return Convert.ToInt16(_NotNull(ordinal), CultureInfo.InvariantCulture);
	}


	/// <inheritdoc/>
	public override int GetInt32(int ordinal)
	{
		return Convert.ToInt32(_NotNull(ordinal), CultureInfo.InvariantCulture);
	}


	/// <inheritdoc/>
	public override long GetInt64(int ordinal)
	{
		return Convert.ToInt64(_NotNull(ordinal), CultureInfo.InvariantCulture);
	}


	/// <inheritdoc/>
	public override string GetName(int ordinal)
	{
		_Check(ordinal);
		return _Query!.GetName(ordinal);
	}


	/// <inheritdoc/>
	/// <remarks>Names are compared case-insensitive; the first matching column is returned.</remarks>
	public override int GetOrdinal(string name)
	{
		for(int i = 0; i < FieldCount; i++) { if(_Query!.GetName(i).Equals(name, StringComparison.Ordinal)) { return i; } }
		for(int i = 0; i < FieldCount; i++) { if(_Query!.GetName(i).Equals(name, StringComparison.OrdinalIgnoreCase)) { return i; } }
		throw new IndexOutOfRangeException($"There is no column {name}.");
	}


	/// <inheritdoc/>
	public override string GetString(int ordinal)
	{
		return _GetText(ordinal);
	}


	/// <inheritdoc/>
	public override object GetValue(int ordinal)
	{
		_Check(ordinal);
		return (_Row()[ordinal] ?? DBNull.Value);
	}


	/// <inheritdoc/>
	public override int GetValues(object[] values)
	{
		ArgumentNullException.ThrowIfNull(values);

		object?[] row = _Row();
		int rval = Math.Min(values.Length, row.Length);
		for(int i = 0; i < rval; i++) { values[i] = (row[i] ?? DBNull.Value); }
		return rval;
	}


	/// <inheritdoc/>
	public override bool IsDBNull(int ordinal)
	{
		_Check(ordinal);
		return (_Row()[ordinal] is null);
	}


	/// <inheritdoc/>
	public override bool NextResult()
	{
		_Current = null;
		return false;
	}


	/// <inheritdoc/>
	public override bool Read()
	{
		ValueTask<bool> rval = new(ReadAsync(CancellationToken.None));
		return (rval.IsCompletedSuccessfully ? rval.Result : rval.AsTask().GetAwaiter().GetResult());
	}


	/// <inheritdoc/>
	public override Task<bool> ReadAsync(CancellationToken cancellationToken)
	{
		if(_Closed) { throw new InvalidOperationException("The reader is closed."); }
		cancellationToken.ThrowIfCancellationRequested();

		if(_Pending is not null)
		{
			_Current = _Pending;
			_Pending = null;
			_Count++;
			return Task.FromResult(true);
		}
		return _ReadNextAsync();
	}


	/// <inheritdoc/>
	public override DataTable GetSchemaTable()
	{
		DataTable rval = new("SchemaTable");
		void add(string name, Type type) { rval.Columns.Add(name, type); }

		add(SchemaTableColumn.ColumnName, typeof(string));
		add(SchemaTableColumn.ColumnOrdinal, typeof(int));
		add(SchemaTableColumn.ColumnSize, typeof(int));
		add(SchemaTableColumn.NumericPrecision, typeof(short));
		add(SchemaTableColumn.NumericScale, typeof(short));
		add(SchemaTableColumn.DataType, typeof(Type));
		add(SchemaTableColumn.ProviderType, typeof(int));
		add(SchemaTableColumn.IsLong, typeof(bool));
		add(SchemaTableColumn.AllowDBNull, typeof(bool));
		add(SchemaTableOptionalColumn.IsReadOnly, typeof(bool));
		add(SchemaTableOptionalColumn.IsRowVersion, typeof(bool));
		add(SchemaTableColumn.IsUnique, typeof(bool));
		add(SchemaTableColumn.IsKey, typeof(bool));
		add(SchemaTableOptionalColumn.IsAutoIncrement, typeof(bool));
		add(SchemaTableOptionalColumn.IsHidden, typeof(bool));
		add(SchemaTableOptionalColumn.BaseCatalogName, typeof(string));
		add(SchemaTableColumn.BaseSchemaName, typeof(string));
		add(SchemaTableColumn.BaseTableName, typeof(string));
		add(SchemaTableColumn.BaseColumnName, typeof(string));
		add(SchemaTableColumn.IsAliased, typeof(bool));
		add(SchemaTableColumn.IsExpression, typeof(bool));
		add("DataTypeName", typeof(string));
		add("DisplayName", typeof(string));

		foreach(DbColumn i in GetColumnSchema())
		{
			SharepointColumn c = GetSharepointColumn(i.ColumnOrdinal ?? 0);
			DataRow r = rval.NewRow();
			r[SchemaTableColumn.ColumnName] = i.ColumnName;
			r[SchemaTableColumn.ColumnOrdinal] = (i.ColumnOrdinal ?? 0);
			r[SchemaTableColumn.ColumnSize] = (i.ColumnSize ?? -1);
			r[SchemaTableColumn.NumericPrecision] = DBNull.Value;
			r[SchemaTableColumn.NumericScale] = DBNull.Value;
			r[SchemaTableColumn.DataType] = i.DataType;
			r[SchemaTableColumn.ProviderType] = (int) c.Type;
			r[SchemaTableColumn.IsLong] = (i.IsLong == true);
			r[SchemaTableColumn.AllowDBNull] = (i.AllowDBNull == true);
			r[SchemaTableOptionalColumn.IsReadOnly] = (i.IsReadOnly == true);
			r[SchemaTableOptionalColumn.IsRowVersion] = false;
			r[SchemaTableColumn.IsUnique] = (i.IsUnique == true);
			r[SchemaTableColumn.IsKey] = (i.IsKey == true);
			r[SchemaTableOptionalColumn.IsAutoIncrement] = (i.IsAutoIncrement == true);
			r[SchemaTableOptionalColumn.IsHidden] = false;
			r[SchemaTableOptionalColumn.BaseCatalogName] = DBNull.Value;
			r[SchemaTableColumn.BaseSchemaName] = DBNull.Value;
			r[SchemaTableColumn.BaseTableName] = i.BaseTableName;
			r[SchemaTableColumn.BaseColumnName] = i.BaseColumnName;
			r[SchemaTableColumn.IsAliased] = (i.IsAliased == true);
			r[SchemaTableColumn.IsExpression] = false;
			r["DataTypeName"] = i.DataTypeName;
			r["DisplayName"] = c.DisplayName;
			rval.Rows.Add(r);
		}
		return rval;
	}


	/// <inheritdoc/>
	public override void Close()
	{
		if(_Closed) { return; }
		CloseAsync().GetAwaiter().GetResult();
	}


	/// <inheritdoc/>
	public override async Task CloseAsync()
	{
		if(_Closed) { return; }
		_Closed = true;
		_Current = null;
		_Pending = null;

		if(_Rows is not null)
		{
			IAsyncEnumerator<object?[]> rows = _Rows;
			_Rows = null;
			await rows.DisposeAsync().ConfigureAwait(false);
		}
		if(_Behavior.HasFlag(CommandBehavior.CloseConnection)) { Connection?.Close(); }
	}


	/// <inheritdoc/>
	public override async ValueTask DisposeAsync()
	{
		await CloseAsync().ConfigureAwait(false);
		GC.SuppressFinalize(this);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { Close(); }
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbColumnSchemaGenerator                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public ReadOnlyCollection<DbColumn> GetColumnSchema()
	{
		List<DbColumn> rval = [];
		for(int i = 0; i < FieldCount; i++) { rval.Add(new _SchemaColumn(_Query!.GetColumn(i), _List, _Query.GetName(i), i, _Query.IsAliased(i))); }
		return rval.AsReadOnly();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SchemaColumn                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes a result column.</summary>
	private sealed class _SchemaColumn: DbColumn
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Column.</summary>
		private readonly SharepointColumn _Column;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="column">Column.</param>
		/// <param name="list">List.</param>
		/// <param name="name">Result name.</param>
		/// <param name="ordinal">Index.</param>
		/// <param name="aliased">Determines if the name is an alias.</param>
		public _SchemaColumn(SharepointColumn column, SharepointList list, string name, int ordinal, bool aliased): base()
		{
			_Column = column;
			ColumnName = name;
			ColumnOrdinal = ordinal;
			BaseTableName = list.Name;
			BaseColumnName = column.Name;
			BaseSchemaName = null;
			BaseCatalogName = null;
			BaseServerName = null;
			DataType = column.ClrType;
			DataTypeName = column.DataTypeName;
			ColumnSize = column.MaxLength;
			IsKey = column.IsKey;
			IsUnique = column.IsUnique;
			IsAutoIncrement = column.IsKey;
			IsReadOnly = (!_GraphValue.IsWritable(column));
			AllowDBNull = (!column.IsRequired);
			IsLong = (column.Type == SharepointColumnType.NOTE);
			IsAliased = aliased;
			IsExpression = false;
			IsHidden = false;
			IsIdentity = column.IsKey;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] DbColumn                                                                                          //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		/// <remarks>In addition to the standard properties, <c>DisplayName</c>, <c>SharepointType</c> and <c>IsSystem</c>
		///          are available.</remarks>
		public override object? this[string property]
		{
			get
			{
				switch(property)
				{
					case "DisplayName": return _Column.DisplayName;
					case "SharepointType": return _Column.Type;
					case "IsSystem": return _Column.IsSystem;
				}
				return base[property];
			}
		}
	}
}
