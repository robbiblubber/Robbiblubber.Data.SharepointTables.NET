namespace Robbiblubber.Data.SharepointTables;

using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Text.Json;



/// <summary>This class represents a connection to a SharePoint site; its lists are the tables.</summary>
/// <remarks><para>The connection talks to Microsoft Graph. It signs in when it is opened (see
///          <see cref="SharepointConnectionStringBuilder.Authentication"/>); connections with the same sign-in configuration share
///          their tokens.</para>
///          <para>SharePoint lists do not support transactions; <see cref="DbConnection.BeginTransaction()"/> throws a
///          <see cref="NotSupportedException"/>.</para></remarks>
public sealed class SharepointConnection: DbConnection
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Selected properties of a site.</summary>
	private const string _SITE_SELECT = "?$select=id,name,displayName,description,webUrl";

	/// <summary>Selected properties of a list.</summary>
	private const string _LIST_SELECT = "?$select=id,name,displayName,description,webUrl,createdDateTime,lastModifiedDateTime,list,system";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection string.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Connection state.</summary>
	private ConnectionState _State = ConnectionState.Closed;

	/// <summary>Token provider.</summary>
	private ISharepointTokenProvider? _TokenProvider;

	/// <summary>HTTP message handler.</summary>
	private HttpMessageHandler? _MessageHandler;

	/// <summary>Lists of the site, loaded on demand.</summary>
	private List<SharepointList>? _Lists;

	/// <summary>Columns by list ID, loaded on demand.</summary>
	private readonly Dictionary<string, IReadOnlyList<SharepointColumn>> _Columns = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Synchronizes the caches.</summary>
	private readonly object _CacheLock = new();

	/// <summary>Page size of the open connection.</summary>
	private int _PageSize = 500;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SharepointConnection(): base()
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connectionString">Connection string.</param>
	public SharepointConnection(string connectionString): base()
	{
		_ConnectionString = (connectionString ?? string.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the user may be asked to sign in, while the connection is closed.</summary>
	private bool _InteractiveDefault
	{
		get; set;
	} = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves a site.</summary>
	/// <param name="client">Graph client.</param>
	/// <param name="settings">Settings.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the site.</returns>
	private static async Task<SharepointSite> _GetSiteAsync(_GraphClient client, SharepointConnectionStringBuilder settings, CancellationToken cancellationToken)
	{
		JsonElement json = await client.GetAsync(settings._SitePath + _SITE_SELECT, cancellationToken).ConfigureAwait(false);
		return SharepointSite._FromJson(json);
	}


	/// <summary>Creates the columns from a collection.</summary>
	/// <param name="items">Graph objects.</param>
	/// <returns>Returns the columns.</returns>
	private static List<SharepointColumn> _CreateColumns(IEnumerable<JsonElement> items)
	{
		List<SharepointColumn> rval = [];
		foreach(JsonElement i in items) { rval.Add(SharepointColumn._FromJson(i, rval.Count)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Changes the state.</summary>
	/// <param name="state">New state.</param>
	private void _SetState(ConnectionState state)
	{
		if(state == _State) { return; }

		ConnectionState old = _State;
		_State = state;
		OnStateChange(new StateChangeEventArgs(old, state));
	}


	/// <summary>Throws when the connection is not open.</summary>
	/// <returns>Returns the Graph client.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	private _GraphClient _EnsureOpen()
	{
		if((_State != ConnectionState.Open) || (_Client is null) || (CurrentSite is null)) { throw new InvalidOperationException("The connection is not open."); }
		return _Client;
	}


	/// <summary>Throws when the connection is not closed.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not closed.</exception>
	private void _EnsureClosed()
	{
		if(_State != ConnectionState.Closed) { throw new InvalidOperationException("The connection has to be closed."); }
	}


	/// <summary>Loads the lists, if they are not cached.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns all lists.</returns>
	private async Task<List<SharepointList>> _LoadListsAsync(CancellationToken cancellationToken)
	{
		_GraphClient client = _EnsureOpen();
		lock(_CacheLock) { if(_Lists is not null) { return _Lists; } }

		List<SharepointList> rval = [];
		await foreach(JsonElement i in client.GetCollectionAsync("sites/" + CurrentSite!.Id + "/lists" + _LIST_SELECT, cancellationToken).ConfigureAwait(false))
		{
			rval.Add(SharepointList._FromJson(i));
		}
		rval.Sort((m, n) => string.Compare(m.Name, n.Name, StringComparison.OrdinalIgnoreCase));

		lock(_CacheLock) { _Lists = rval; }
		return rval;
	}


	/// <summary>Gets a list or throws.</summary>
	/// <param name="list">Name, URL name or ID.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the list.</returns>
	/// <exception cref="SharepointException">Thrown when the list does not exist.</exception>
	private async Task<SharepointList> _RequireListAsync(string list, CancellationToken cancellationToken)
	{
		SharepointList? rval = await GetListAsync(list, cancellationToken).ConfigureAwait(false);
		return (rval ?? throw new SharepointException($"List not found: {list}", System.Net.HttpStatusCode.NotFound, "itemNotFound", null));
	}


	/// <summary>Loads the columns of lists that are not cached; several lists are loaded in batches.</summary>
	/// <param name="lists">Lists.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the columns are loaded.</returns>
	/// <exception cref="SharepointException">Thrown when a request fails.</exception>
	private async Task _LoadColumnsAsync(IReadOnlyList<SharepointList> lists, CancellationToken cancellationToken)
	{
		_GraphClient client = _EnsureOpen();

		List<SharepointList> missing;
		lock(_CacheLock) { missing = lists.Where(m => !_Columns.ContainsKey(m.Id)).DistinctBy(m => m.Id).ToList(); }
		if(missing.Count == 0) { return; }

		List<_GraphRequest> requests = missing.Select(m => new _GraphRequest(HttpMethod.Get, "sites/" + CurrentSite!.Id + "/lists/" + m.Id + "/columns")).ToList();
		IReadOnlyList<_GraphResponse> responses = ((requests.Count == 1) ? [await client.SendAsync(requests[0], cancellationToken).ConfigureAwait(false)]
																	   : await client.BatchAsync(requests, cancellationToken).ConfigureAwait(false));

		for(int i = 0; i < missing.Count; i++)
		{
			_GraphResponse r = responses[i];
			if(!r.IsSuccess) { throw r._CreateException(); }

			List<JsonElement> items = [];
			JsonElement body = (r.Body ?? default);
			if((_Json.Get(body, "value") is JsonElement v) && (v.ValueKind == JsonValueKind.Array)) { items.AddRange(v.EnumerateArray()); }
			if(_Json.GetString(body, "@odata.nextLink") is string next)
			{
				await foreach(JsonElement j in client.GetCollectionAsync(next, cancellationToken).ConfigureAwait(false)) { items.Add(j); }
			}

			List<SharepointColumn> columns = _CreateColumns(items);
			lock(_CacheLock) { _Columns[missing[i].Id] = columns; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the Graph client while the connection is open.</summary>
	internal _GraphClient? _Client
	{
		get; private set;
	}


	/// <summary>Gets the page size (items per request).</summary>
	internal int _ItemPageSize
	{
		get { return _PageSize; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the Graph client and the site, or throws when the connection is not open.</summary>
	/// <returns>Returns the client and the site.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	internal (_GraphClient Client, SharepointSite Site) _RequireOpen()
	{
		return (_EnsureOpen(), CurrentSite!);
	}


	/// <summary>Raises the <see cref="InfoMessage"/> event.</summary>
	/// <param name="message">Message.</param>
	internal void _OnInfoMessage(string message)
	{
		InfoMessage?.Invoke(this, new SharepointInfoMessageEventArgs(message));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the driver reports a message, for example when a condition could not be sent to the server and
	///          is evaluated on the client.</summary>
	public event EventHandler<SharepointInfoMessageEventArgs>? InfoMessage;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the token provider; NULL uses the shared <see cref="SharepointTokenProvider"/> of the sign-in
	///          configuration.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not closed.</exception>
	public ISharepointTokenProvider? TokenProvider
	{
		get { return _TokenProvider; }
		set
		{
			_EnsureClosed();
			_TokenProvider = value;
		}
	}


	/// <summary>Gets or sets the HTTP message handler (for proxies and tests); NULL uses a shared handler.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not closed.</exception>
	public HttpMessageHandler? MessageHandler
	{
		get { return _MessageHandler; }
		set
		{
			_EnsureClosed();
			_MessageHandler = value;
		}
	}


	/// <summary>Gets or sets if the user may be asked to sign in; when FALSE and no token is cached, requests fail.</summary>
	public bool Interactive
	{
		get { return (_Client?.Interactive ?? _InteractiveDefault); }
		set
		{
			_InteractiveDefault = value;
			if(_Client is not null) { _Client.Interactive = value; }
		}
	}


	/// <summary>Gets the site while the connection is open.</summary>
	public SharepointSite? CurrentSite
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the lists of the site.</summary>
	/// <param name="includeHidden">Determines if hidden lists and system lists are included.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lists, sorted by name.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the request fails.</exception>
	public async Task<IReadOnlyList<SharepointList>> GetListsAsync(bool includeHidden = false, CancellationToken cancellationToken = default)
	{
		List<SharepointList> rval = await _LoadListsAsync(cancellationToken).ConfigureAwait(false);
		return (includeHidden ? rval.ToList() : rval.Where(m => (!m.IsHidden) && (!m.IsSystem)).ToList());
	}


	/// <summary>Gets a list.</summary>
	/// <param name="list">Name, URL name or ID (compared in this order, case-insensitive).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the list, or NULL when it does not exist.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the request fails.</exception>
	public async Task<SharepointList?> GetListAsync(string list, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(list);

		List<SharepointList> lists = await _LoadListsAsync(cancellationToken).ConfigureAwait(false);
		return (lists.FirstOrDefault(m => m.Name.Equals(list, StringComparison.OrdinalIgnoreCase)) ??
				lists.FirstOrDefault(m => m.UrlName.Equals(list, StringComparison.OrdinalIgnoreCase)) ??
				lists.FirstOrDefault(m => m.Id.Trim('{', '}').Equals(list.Trim('{', '}'), StringComparison.OrdinalIgnoreCase)));
	}


	/// <summary>Gets the columns of a list.</summary>
	/// <param name="list">List.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns in the order of the list, including hidden columns.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the request fails.</exception>
	public async Task<IReadOnlyList<SharepointColumn>> GetColumnsAsync(SharepointList list, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(list);

		await _LoadColumnsAsync([list], cancellationToken).ConfigureAwait(false);
		lock(_CacheLock) { return _Columns[list.Id]; }
	}


	/// <summary>Gets the columns of a list.</summary>
	/// <param name="list">Name, URL name or ID of the list.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns in the order of the list, including hidden columns.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when the list does not exist or the request fails.</exception>
	public async Task<IReadOnlyList<SharepointColumn>> GetColumnsAsync(string list, CancellationToken cancellationToken = default)
	{
		return await GetColumnsAsync(await _RequireListAsync(list, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the columns of several lists; lists that are not cached are loaded in batches.</summary>
	/// <param name="lists">Lists.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns by list ID.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the connection is not open.</exception>
	/// <exception cref="SharepointException">Thrown when a request fails.</exception>
	public async Task<IReadOnlyDictionary<string, IReadOnlyList<SharepointColumn>>> GetColumnsAsync(IEnumerable<SharepointList> lists, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(lists);

		List<SharepointList> l = lists.ToList();
		await _LoadColumnsAsync(l, cancellationToken).ConfigureAwait(false);

		Dictionary<string, IReadOnlyList<SharepointColumn>> rval = new(StringComparer.OrdinalIgnoreCase);
		lock(_CacheLock) { foreach(SharepointList i in l) { rval[i.Id] = _Columns[i.Id]; } }
		return rval;
	}


	/// <summary>Clears the cached lists and columns, so that they are loaded again.</summary>
	public void ClearCache()
	{
		lock(_CacheLock)
		{
			_Lists = null;
			_Columns.Clear();
		}
	}


	/// <summary>Signs out: removes the cached accounts and tokens of the token provider.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the user is signed out.</returns>
	public async Task SignOutAsync(CancellationToken cancellationToken = default)
	{
		ISharepointTokenProvider tokens = (_TokenProvider ?? SharepointTokenProvider.Get(_ConnectionString));
		await tokens.SignOutAsync(cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbConnection                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override string ConnectionString
	{
		get { return _ConnectionString; }
		set
		{
			_EnsureClosed();
			_ConnectionString = (value ?? string.Empty);
		}
	}


	/// <inheritdoc/>
	/// <remarks>Returns the URL name of the site while the connection is open, otherwise an empty string.</remarks>
	public override string Database
	{
		get { return (CurrentSite?.Name ?? string.Empty); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the site of the connection string.</remarks>
	public override string DataSource
	{
		get
		{
			try { return new SharepointConnectionStringBuilder(_ConnectionString).Site; }
			catch(ArgumentException) { return string.Empty; }
		}
	}


	/// <inheritdoc/>
	public override string ServerVersion
	{
		get
		{
			Uri? uri = _Client?.BaseUri;
			return ((uri is null) ? string.Empty : ("Microsoft Graph " + uri.AbsolutePath.Trim('/')));
		}
	}


	/// <inheritdoc/>
	public override ConnectionState State
	{
		get { return _State; }
	}


	/// <inheritdoc/>
	public override int ConnectionTimeout
	{
		get
		{
			try { return new SharepointConnectionStringBuilder(_ConnectionString).Timeout; }
			catch(ArgumentException) { return 0; }
		}
	}


	/// <inheritdoc/>
	protected override DbProviderFactory DbProviderFactory
	{
		get { return SharepointProviderFactory.Instance; }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the connection string is invalid.</exception>
	/// <exception cref="SharepointException">Thrown when the sign-in or the site request fails.</exception>
	public override void Open()
	{
		Task.Run(() => OpenAsync(CancellationToken.None)).GetAwaiter().GetResult();
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the connection string is invalid.</exception>
	/// <exception cref="SharepointException">Thrown when the sign-in or the site request fails.</exception>
	public override async Task OpenAsync(CancellationToken cancellationToken)
	{
		_EnsureClosed();

		SharepointConnectionStringBuilder settings = new(_ConnectionString);
		settings.Validate();

		ISharepointTokenProvider tokens = (_TokenProvider ?? SharepointTokenProvider.Get(_ConnectionString));
		_GraphClient client = new(settings, tokens, _MessageHandler) { Interactive = _InteractiveDefault };

		_SetState(ConnectionState.Connecting);
		try
		{
			CurrentSite = await _GetSiteAsync(client, settings, cancellationToken).ConfigureAwait(false);
		}
		catch
		{
			client.Dispose();
			_SetState(ConnectionState.Closed);
			throw;
		}

		_Client = client;
		_PageSize = settings.PageSize;
		ClearCache();
		_SetState(ConnectionState.Open);
	}


	/// <inheritdoc/>
	public override void Close()
	{
		if(_State == ConnectionState.Closed) { return; }

		_Client?.Dispose();
		_Client = null;
		CurrentSite = null;
		ClearCache();
		_SetState(ConnectionState.Closed);
	}


	/// <inheritdoc/>
	/// <remarks>Switches to another site (URL or Graph site ID). When the connection is open, the site is resolved first; the
	///          connection string is changed accordingly.</remarks>
	/// <exception cref="SharepointException">Thrown when the site cannot be resolved.</exception>
	public override void ChangeDatabase(string databaseName)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);

		SharepointConnectionStringBuilder settings = new(_ConnectionString) { Site = databaseName };
		if(_State == ConnectionState.Open)
		{
			_GraphClient client = _EnsureOpen();
			CurrentSite = Task.Run(() => _GetSiteAsync(client, settings, CancellationToken.None)).GetAwaiter().GetResult();
			ClearCache();
		}
		_ConnectionString = settings.ConnectionString;
	}


	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">Always thrown; SharePoint lists do not support transactions.</exception>
	protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
	{
		throw new NotSupportedException("SharePoint lists do not support transactions.");
	}


	/// <inheritdoc/>
	protected override DbCommand CreateDbCommand()
	{
		return new SharepointCommand() { Connection = this };
	}


	/// <inheritdoc/>
	public override DataTable GetSchema()
	{
		return GetSchema(_Schema.META_DATA_COLLECTIONS);
	}


	/// <inheritdoc/>
	public override DataTable GetSchema(string collectionName)
	{
		return GetSchema(collectionName, []);
	}


	/// <inheritdoc/>
	public override DataTable GetSchema(string collectionName, string?[] restrictionValues)
	{
		return Task.Run(() => GetSchemaAsync(collectionName, restrictionValues, CancellationToken.None)).GetAwaiter().GetResult();
	}


	/// <inheritdoc/>
	/// <remarks><para>Collections: <c>MetaDataCollections</c>, <c>Lists</c> (also <c>Tables</c>, restriction: list name) and
	///          <c>Columns</c> (restrictions: list name, column name).</para>
	///          <para><c>Lists</c> returns all lists including hidden and system lists. <c>Columns</c> without list name returns the
	///          columns of the lists that are neither hidden nor system lists.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the collection is unknown.</exception>
	/// <exception cref="SharepointException">Thrown when a request fails.</exception>
	public override async Task<DataTable> GetSchemaAsync(string collectionName, string?[] restrictionValues, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(collectionName);
		restrictionValues ??= [];
		string? r0 = ((restrictionValues.Length > 0) ? restrictionValues[0] : null);
		string? r1 = ((restrictionValues.Length > 1) ? restrictionValues[1] : null);

		if(collectionName.Equals(_Schema.META_DATA_COLLECTIONS, StringComparison.OrdinalIgnoreCase)) { return _Schema.CreateCollections(); }

		if(collectionName.Equals(_Schema.LISTS, StringComparison.OrdinalIgnoreCase) || collectionName.Equals(_Schema.TABLES, StringComparison.OrdinalIgnoreCase))
		{
			IReadOnlyList<SharepointList> lists = await GetListsAsync(true, cancellationToken).ConfigureAwait(false);
			if(r0 is not null) { lists = lists.Where(m => m.Name.Equals(r0, StringComparison.OrdinalIgnoreCase)).ToList(); }
			return _Schema.CreateLists(Database, lists);
		}

		if(collectionName.Equals(_Schema.COLUMNS, StringComparison.OrdinalIgnoreCase))
		{
			List<SharepointList> lists;
			if(r0 is null) { lists = (await GetListsAsync(false, cancellationToken).ConfigureAwait(false)).ToList(); }
			else
			{
				SharepointList? l = await GetListAsync(r0, cancellationToken).ConfigureAwait(false);
				lists = ((l is null) ? [] : [l]);
			}

			IReadOnlyDictionary<string, IReadOnlyList<SharepointColumn>> columns = await GetColumnsAsync(lists, cancellationToken).ConfigureAwait(false);
			IEnumerable<(SharepointList, SharepointColumn)> rows = lists.SelectMany(m => columns[m.Id].Select(n => (m, n)));
			if(r1 is not null) { rows = rows.Where(m => m.Item2.Name.Equals(r1, StringComparison.OrdinalIgnoreCase)); }
			return _Schema.CreateColumns(Database, rows);
		}

		throw new ArgumentException($"Unknown schema collection: {collectionName}");
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { Close(); }
		base.Dispose(disposing);
	}
}
