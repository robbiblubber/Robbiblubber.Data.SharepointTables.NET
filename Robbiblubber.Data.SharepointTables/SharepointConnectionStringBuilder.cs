namespace Robbiblubber.Data.SharepointTables;

using System.ComponentModel;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;



/// <summary>This class builds and parses connection strings for <see cref="SharepointConnection"/>.</summary>
/// <remarks><para>Keywords compare case-insensitively and without spaces and underscores, so <c>Client Id</c>, <c>ClientId</c> and
///          <c>client_id</c> are the same keyword. Unknown keywords are kept.</para>
///          <para>Example: <c>Site=https://contoso.sharepoint.com/sites/test;Client Id=…;Authentication=Interactive</c>.</para></remarks>
public sealed class SharepointConnectionStringBuilder: DbConnectionStringBuilder
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default page size.</summary>
	private const int _DEFAULT_PAGE_SIZE = 500;

	/// <summary>Maximum page size.</summary>
	private const int _MAX_PAGE_SIZE = 5000;

	/// <summary>Default timeout in seconds.</summary>
	private const int _DEFAULT_TIMEOUT = 100;

	/// <summary>Default number of retries.</summary>
	private const int _DEFAULT_RETRY_COUNT = 5;

	/// <summary>Maximum number of retries.</summary>
	private const int _MAX_RETRY_COUNT = 10;

	/// <summary>Default Graph endpoint.</summary>
	private const string _DEFAULT_GRAPH_ENDPOINT = "https://graph.microsoft.com/v1.0/";

	/// <summary>Default authority host.</summary>
	private const string _DEFAULT_AUTHORITY_HOST = "https://login.microsoftonline.com/";

	/// <summary>Site keyword.</summary>
	private const string _SITE = "Site";

	/// <summary>Tenant keyword.</summary>
	private const string _TENANT = "Tenant";

	/// <summary>Client ID keyword.</summary>
	private const string _CLIENT_ID = "Client Id";

	/// <summary>Authentication keyword.</summary>
	private const string _AUTHENTICATION = "Authentication";

	/// <summary>Client secret keyword.</summary>
	private const string _CLIENT_SECRET = "Client Secret";

	/// <summary>Certificate file keyword.</summary>
	private const string _CERTIFICATE_FILE = "Certificate File";

	/// <summary>Certificate password keyword.</summary>
	private const string _CERTIFICATE_PASSWORD = "Certificate Password";

	/// <summary>Certificate thumbprint keyword.</summary>
	private const string _CERTIFICATE_THUMBPRINT = "Certificate Thumbprint";

	/// <summary>Redirect URI keyword.</summary>
	private const string _REDIRECT_URI = "Redirect Uri";

	/// <summary>Scopes keyword.</summary>
	private const string _SCOPES = "Scopes";

	/// <summary>Use broker keyword.</summary>
	private const string _USE_BROKER = "Use Broker";

	/// <summary>Token cache keyword.</summary>
	private const string _TOKEN_CACHE = "Token Cache";

	/// <summary>Token cache directory keyword.</summary>
	private const string _TOKEN_CACHE_DIRECTORY = "Token Cache Directory";

	/// <summary>Page size keyword.</summary>
	private const string _PAGE_SIZE = "Page Size";

	/// <summary>Timeout keyword.</summary>
	private const string _TIMEOUT = "Timeout";

	/// <summary>Retry count keyword.</summary>
	private const string _RETRY_COUNT = "Retry Count";

	/// <summary>Graph endpoint keyword.</summary>
	private const string _GRAPH_ENDPOINT = "Graph Endpoint";

	/// <summary>Authority host keyword.</summary>
	private const string _AUTHORITY_HOST = "Authority Host";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Canonical keywords by normalized keyword.</summary>
	private static readonly Dictionary<string, string> _Keywords = _CreateKeywords();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SharepointConnectionStringBuilder(): base()
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connectionString">Connection string.</param>
	public SharepointConnectionStringBuilder(string? connectionString): base()
	{
		ConnectionString = (connectionString ?? string.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the keyword map.</summary>
	/// <returns>Returns the map.</returns>
	private static Dictionary<string, string> _CreateKeywords()
	{
		Dictionary<string, string> rval = new(StringComparer.OrdinalIgnoreCase);
		foreach(string i in new[] { _SITE, _TENANT, _CLIENT_ID, _AUTHENTICATION, _CLIENT_SECRET, _CERTIFICATE_FILE, _CERTIFICATE_PASSWORD,
									_CERTIFICATE_THUMBPRINT, _REDIRECT_URI, _SCOPES, _USE_BROKER, _TOKEN_CACHE, _TOKEN_CACHE_DIRECTORY,
									_PAGE_SIZE, _TIMEOUT, _RETRY_COUNT, _GRAPH_ENDPOINT, _AUTHORITY_HOST })
		{
			rval[_Normalize(i)] = i;
		}
		rval["url"] = _SITE;
		rval["datasource"] = _SITE;
		rval["applicationid"] = _CLIENT_ID;
		rval["appid"] = _CLIENT_ID;
		rval["tenantid"] = _TENANT;
		return rval;
	}


	/// <summary>Normalizes a keyword.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns the keyword without spaces and underscores.</returns>
	private static string _Normalize(string keyword)
	{
		return keyword.Replace(" ", string.Empty).Replace("_", string.Empty).ToLowerInvariant();
	}


	/// <summary>Gets the canonical form of a keyword.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns the canonical keyword, or the keyword itself when it is unknown.</returns>
	private static string _Canonical(string keyword)
	{
		ArgumentNullException.ThrowIfNull(keyword);
		return (_Keywords.TryGetValue(_Normalize(keyword), out string? rval) ? rval : keyword);
	}


	/// <summary>Checks if a tenant is a common endpoint rather than a specific tenant.</summary>
	/// <param name="tenant">Tenant.</param>
	/// <returns>Returns TRUE if the tenant is not specific, otherwise returns FALSE.</returns>
	private static bool _IsCommonTenant(string tenant)
	{
		return (tenant.Equals("organizations", StringComparison.OrdinalIgnoreCase) || tenant.Equals("common", StringComparison.OrdinalIgnoreCase) ||
				tenant.Equals("consumers", StringComparison.OrdinalIgnoreCase));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a string value.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns the value, or an empty string when it is not set.</returns>
	private string _GetString(string keyword)
	{
		if(base.TryGetValue(keyword, out object? v) && (v is not null)) { return (Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty).Trim(); }
		return string.Empty;
	}


	/// <summary>Gets an integer value.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <param name="defaultValue">Default value.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="ArgumentException">Thrown when the value is not a number.</exception>
	private int _GetInt(string keyword, int defaultValue)
	{
		string v = _GetString(keyword);
		if(v.Length == 0) { return defaultValue; }
		if(int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rval)) { return rval; }
		throw new ArgumentException($"The value of \"{keyword}\" is not a number: {v}");
	}


	/// <summary>Gets a boolean value.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <param name="defaultValue">Default value.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="ArgumentException">Thrown when the value is not a boolean.</exception>
	private bool _GetBool(string keyword, bool defaultValue)
	{
		string v = _GetString(keyword).ToLowerInvariant();
		switch(v)
		{
			case "": return defaultValue;
			case "true": case "yes": case "1": case "on": return true;
			case "false": case "no": case "0": case "off": return false;
		}
		throw new ArgumentException($"The value of \"{keyword}\" is not a boolean: {v}");
	}


	/// <summary>Sets a value; NULL or an empty string removes the keyword.</summary>
	/// <param name="keyword">Keyword.</param>
	/// <param name="value">Value.</param>
	private void _Set(string keyword, object? value)
	{
		if((value is null) || ((value is string s) && (s.Length == 0))) { base.Remove(keyword); }
		else { base[keyword] = value; }
	}


	/// <summary>Gets the host of the site URL.</summary>
	/// <returns>Returns the host, or NULL when the site is no URL.</returns>
	private string? _GetSiteHost()
	{
		if(Uri.TryCreate(Site, UriKind.Absolute, out Uri? uri) && ((uri.Scheme == Uri.UriSchemeHttps) || (uri.Scheme == Uri.UriSchemeHttp))) { return uri.Host; }
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tenant used to sign in: <see cref="Tenant"/> or, when it is empty, the tenant derived from the site host
	///          (<c>contoso.sharepoint.com</c> → <c>contoso.onmicrosoft.com</c>), or <c>organizations</c>.</summary>
	internal string _EffectiveTenant
	{
		get
		{
			if(Tenant.Length > 0) { return Tenant; }

			string? host = _GetSiteHost();
			if((host is not null) && host.EndsWith(".sharepoint.com", StringComparison.OrdinalIgnoreCase))
			{
				string name = host[..^".sharepoint.com".Length];
				if(name.EndsWith("-my", StringComparison.OrdinalIgnoreCase) || name.EndsWith("-admin", StringComparison.OrdinalIgnoreCase)) { name = name[..name.LastIndexOf('-')]; }
				if((name.Length > 0) && (!name.Contains('.'))) { return (name + ".onmicrosoft.com"); }
			}
			return "organizations";
		}
	}


	/// <summary>Gets the authority URL.</summary>
	internal string _Authority
	{
		get { return (AuthorityHost.TrimEnd('/') + "/" + _EffectiveTenant); }
	}


	/// <summary>Gets the scopes: <see cref="Scopes"/> or, when it is empty, <c>.default</c> of the Graph endpoint.</summary>
	internal IReadOnlyList<string> _ScopeList
	{
		get
		{
			string[] rval = Scopes.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if(rval.Length > 0) { return rval; }

			Uri uri = new(GraphEndpoint);
			return new[] { uri.GetLeftPart(UriPartial.Authority) + "/.default" };
		}
	}


	/// <summary>Gets the Graph path of the site, for example <c>sites/contoso.sharepoint.com:/sites/test</c>.</summary>
	/// <exception cref="ArgumentException">Thrown when the site is neither a URL nor a site ID.</exception>
	internal string _SitePath
	{
		get
		{
			string site = Site;
			if(Uri.TryCreate(site, UriKind.Absolute, out Uri? uri) && ((uri.Scheme == Uri.UriSchemeHttps) || (uri.Scheme == Uri.UriSchemeHttp)))
			{
				string path = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
				return ((path.Length == 0) ? ("sites/" + uri.Host) : ("sites/" + uri.Host + ":" + Uri.EscapeDataString(path).Replace("%2F", "/")));
			}
			if((site.Length > 0) && (site.Split(',').Length == 3)) { return ("sites/" + site); }
			throw new ArgumentException("The site must be a URL (https://contoso.sharepoint.com/sites/name) or a Graph site ID.");
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a key that identifies the sign-in configuration (without secrets).</summary>
	/// <returns>Returns the key.</returns>
	internal string _GetSignInKey()
	{
		return string.Join("|", _Authority.ToLowerInvariant(), ClientId.ToLowerInvariant(), Authentication, CertificateFile, CertificateThumbprint, RedirectUri,
						   string.Join(" ", _ScopeList), UseBroker, TokenCache, TokenCacheDirectory);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the site: a URL like <c>https://contoso.sharepoint.com/sites/test</c> or a Graph site ID.</summary>
	[Category("Connection")]
	[Description("Site URL (https://contoso.sharepoint.com/sites/name) or Graph site ID.")]
	[DefaultValue("")]
	public string Site
	{
		get { return _GetString(_SITE); }
		set { _Set(_SITE, value); }
	}


	/// <summary>Gets or sets the tenant (domain or ID); empty derives it from the site host.</summary>
	[Category("Sign-in")]
	[Description("Tenant domain or ID. Empty derives it from the site host.")]
	[DefaultValue("")]
	public string Tenant
	{
		get { return _GetString(_TENANT); }
		set { _Set(_TENANT, value); }
	}


	/// <summary>Gets or sets the client ID of the app registration in Microsoft Entra ID.</summary>
	[Category("Sign-in")]
	[Description("Application (client) ID of the app registration.")]
	[DefaultValue("")]
	public string ClientId
	{
		get { return _GetString(_CLIENT_ID); }
		set { _Set(_CLIENT_ID, value); }
	}


	/// <summary>Gets or sets the way the connection signs in.</summary>
	/// <exception cref="ArgumentException">Thrown when the value in the connection string is unknown.</exception>
	[Category("Sign-in")]
	[Description("Sign-in method.")]
	[DefaultValue(SharepointAuthentication.INTERACTIVE)]
	public SharepointAuthentication Authentication
	{
		get
		{
			string v = _GetString(_AUTHENTICATION).Replace("_", string.Empty).Replace(" ", string.Empty);
			if(v.Length == 0) { return SharepointAuthentication.INTERACTIVE; }

			foreach(SharepointAuthentication i in Enum.GetValues<SharepointAuthentication>())
			{
				if(i.ToString().Replace("_", string.Empty).Equals(v, StringComparison.OrdinalIgnoreCase)) { return i; }
			}
			throw new ArgumentException($"Unknown authentication: {v}");
		}
		set { _Set(_AUTHENTICATION, ((value == SharepointAuthentication.INTERACTIVE) ? null : value.ToString())); }
	}


	/// <summary>Gets or sets the client secret (for <see cref="SharepointAuthentication.CLIENT_SECRET"/>).</summary>
	[Category("Sign-in")]
	[Description("Client secret for app-only sign-in.")]
	[DefaultValue("")]
	[PasswordPropertyText(true)]
	public string ClientSecret
	{
		get { return _GetString(_CLIENT_SECRET); }
		set { _Set(_CLIENT_SECRET, value); }
	}


	/// <summary>Gets or sets the path of a PFX file (for <see cref="SharepointAuthentication.CERTIFICATE"/>).</summary>
	[Category("Sign-in")]
	[Description("PFX file for app-only sign-in with a certificate.")]
	[DefaultValue("")]
	public string CertificateFile
	{
		get { return _GetString(_CERTIFICATE_FILE); }
		set { _Set(_CERTIFICATE_FILE, value); }
	}


	/// <summary>Gets or sets the password of the PFX file.</summary>
	[Category("Sign-in")]
	[Description("Password of the PFX file.")]
	[DefaultValue("")]
	[PasswordPropertyText(true)]
	public string CertificatePassword
	{
		get { return _GetString(_CERTIFICATE_PASSWORD); }
		set { _Set(_CERTIFICATE_PASSWORD, value); }
	}


	/// <summary>Gets or sets the thumbprint of a certificate in the store of the current user (instead of a file).</summary>
	[Category("Sign-in")]
	[Description("Thumbprint of a certificate in the store of the current user.")]
	[DefaultValue("")]
	public string CertificateThumbprint
	{
		get { return _GetString(_CERTIFICATE_THUMBPRINT); }
		set { _Set(_CERTIFICATE_THUMBPRINT, value); }
	}


	/// <summary>Gets or sets the redirect URI for interactive sign-in without broker; empty uses <c>http://localhost</c>.</summary>
	[Category("Sign-in")]
	[Description("Redirect URI for interactive sign-in without broker.")]
	[DefaultValue("")]
	public string RedirectUri
	{
		get { return _GetString(_REDIRECT_URI); }
		set { _Set(_REDIRECT_URI, value); }
	}


	/// <summary>Gets or sets the scopes, separated by spaces; empty requests <c>.default</c> (the permissions of the app
	///          registration).</summary>
	[Category("Sign-in")]
	[Description("Scopes separated by spaces. Empty requests the permissions of the app registration.")]
	[DefaultValue("")]
	public string Scopes
	{
		get { return _GetString(_SCOPES); }
		set { _Set(_SCOPES, value); }
	}


	/// <summary>Gets or sets if interactive sign-in uses the Web Account Manager on Windows (single sign-on with the Windows
	///          account); the app registration then needs the redirect URI <c>ms-appx-web://microsoft.aad.brokerplugin/&lt;client ID&gt;</c>.</summary>
	[Category("Sign-in")]
	[Description("Use the Web Account Manager for interactive sign-in on Windows.")]
	[DefaultValue(false)]
	public bool UseBroker
	{
		get { return _GetBool(_USE_BROKER, false); }
		set { _Set(_USE_BROKER, (value ? "true" : null)); }
	}


	/// <summary>Gets or sets if tokens are cached in a file of the user, so that the user does not have to sign in again after a
	///          restart.</summary>
	[Category("Sign-in")]
	[Description("Cache tokens in a protected file of the user.")]
	[DefaultValue(true)]
	public bool TokenCache
	{
		get { return _GetBool(_TOKEN_CACHE, true); }
		set { _Set(_TOKEN_CACHE, (value ? null : "false")); }
	}


	/// <summary>Gets or sets the directory of the token cache; empty uses the local application data of the user.</summary>
	[Category("Sign-in")]
	[Description("Directory of the token cache. Empty uses the local application data of the user.")]
	[DefaultValue("")]
	public string TokenCacheDirectory
	{
		get { return _GetString(_TOKEN_CACHE_DIRECTORY); }
		set { _Set(_TOKEN_CACHE_DIRECTORY, value); }
	}


	/// <summary>Gets or sets the number of items requested per page.</summary>
	[Category("Behavior")]
	[Description("Number of items requested per page (1 to 5000).")]
	[DefaultValue(_DEFAULT_PAGE_SIZE)]
	public int PageSize
	{
		get { return _GetInt(_PAGE_SIZE, _DEFAULT_PAGE_SIZE); }
		set { _Set(_PAGE_SIZE, ((value == _DEFAULT_PAGE_SIZE) ? null : value.ToString(CultureInfo.InvariantCulture))); }
	}


	/// <summary>Gets or sets the timeout of a request in seconds.</summary>
	[Category("Behavior")]
	[Description("Timeout of a request in seconds.")]
	[DefaultValue(_DEFAULT_TIMEOUT)]
	public int Timeout
	{
		get { return _GetInt(_TIMEOUT, _DEFAULT_TIMEOUT); }
		set { _Set(_TIMEOUT, ((value == _DEFAULT_TIMEOUT) ? null : value.ToString(CultureInfo.InvariantCulture))); }
	}


	/// <summary>Gets or sets how often a throttled or unavailable request is repeated.</summary>
	[Category("Behavior")]
	[Description("Number of retries for throttled or unavailable requests (0 to 10).")]
	[DefaultValue(_DEFAULT_RETRY_COUNT)]
	public int RetryCount
	{
		get { return _GetInt(_RETRY_COUNT, _DEFAULT_RETRY_COUNT); }
		set { _Set(_RETRY_COUNT, ((value == _DEFAULT_RETRY_COUNT) ? null : value.ToString(CultureInfo.InvariantCulture))); }
	}


	/// <summary>Gets or sets the Graph endpoint including the version (for national clouds).</summary>
	[Category("Advanced")]
	[Description("Graph endpoint including the version.")]
	[DefaultValue(_DEFAULT_GRAPH_ENDPOINT)]
	public string GraphEndpoint
	{
		get
		{
			string rval = _GetString(_GRAPH_ENDPOINT);
			if(rval.Length == 0) { return _DEFAULT_GRAPH_ENDPOINT; }
			return (rval.EndsWith('/') ? rval : (rval + "/"));
		}
		set { _Set(_GRAPH_ENDPOINT, ((value == _DEFAULT_GRAPH_ENDPOINT) ? null : value)); }
	}


	/// <summary>Gets or sets the authority host (for national clouds).</summary>
	[Category("Advanced")]
	[Description("Authority host for the sign-in.")]
	[DefaultValue(_DEFAULT_AUTHORITY_HOST)]
	public string AuthorityHost
	{
		get
		{
			string rval = _GetString(_AUTHORITY_HOST);
			return ((rval.Length == 0) ? _DEFAULT_AUTHORITY_HOST : rval);
		}
		set { _Set(_AUTHORITY_HOST, ((value == _DEFAULT_AUTHORITY_HOST) ? null : value)); }
	}


	/// <summary>Gets if the configuration signs in without a user.</summary>
	[Browsable(false)]
	public bool IsAppOnly
	{
		get { return ((Authentication == SharepointAuthentication.CLIENT_SECRET) || (Authentication == SharepointAuthentication.CERTIFICATE)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks the configuration.</summary>
	/// <exception cref="ArgumentException">Thrown when a required setting is missing or a setting is invalid.</exception>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when a number is out of range.</exception>
	public void Validate()
	{
		if(Site.Length == 0) { throw new ArgumentException("The site is missing."); }
		_ = _SitePath;

		if(!Guid.TryParse(ClientId, out _)) { throw new ArgumentException("The client ID is missing or not a GUID."); }

		switch(Authentication)
		{
			case SharepointAuthentication.CLIENT_SECRET:
				if(ClientSecret.Length == 0) { throw new ArgumentException("The client secret is missing."); }
				break;
			case SharepointAuthentication.CERTIFICATE:
				if((CertificateFile.Length == 0) && (CertificateThumbprint.Length == 0))
				{
					throw new ArgumentException("The certificate file or thumbprint is missing.");
				}
				break;
		}
		if(IsAppOnly && _IsCommonTenant(_EffectiveTenant)) { throw new ArgumentException("App-only sign-in needs a specific tenant."); }

		if((PageSize < 1) || (PageSize > _MAX_PAGE_SIZE))
		{
			throw new ArgumentOutOfRangeException(nameof(PageSize), PageSize, $"The page size must be between 1 and {_MAX_PAGE_SIZE}.");
		}
		if(Timeout < 1) { throw new ArgumentOutOfRangeException(nameof(Timeout), Timeout, "The timeout must be at least one second."); }
		if((RetryCount < 0) || (RetryCount > _MAX_RETRY_COUNT))
		{
			throw new ArgumentOutOfRangeException(nameof(RetryCount), RetryCount, $"The retry count must be between 0 and {_MAX_RETRY_COUNT}.");
		}

		if((!Uri.TryCreate(GraphEndpoint, UriKind.Absolute, out Uri? g)) || (g.Scheme != Uri.UriSchemeHttps))
		{
			throw new ArgumentException("The Graph endpoint must be an HTTPS URL.");
		}
		if((!Uri.TryCreate(AuthorityHost, UriKind.Absolute, out Uri? a)) || (a.Scheme != Uri.UriSchemeHttps))
		{
			throw new ArgumentException("The authority host must be an HTTPS URL.");
		}
		if((RedirectUri.Length > 0) && (!Uri.TryCreate(RedirectUri, UriKind.Absolute, out _))) { throw new ArgumentException("The redirect URI is invalid."); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbConnectionStringBuilder                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override object this[string keyword]
	{
		get { return base[_Canonical(keyword)]; }
		set { base[_Canonical(keyword)] = value; }
	}


	/// <inheritdoc/>
	public override bool ContainsKey(string keyword)
	{
		return base.ContainsKey(_Canonical(keyword));
	}


	/// <inheritdoc/>
	public override bool Remove(string keyword)
	{
		return base.Remove(_Canonical(keyword));
	}


	/// <inheritdoc/>
	public override bool ShouldSerialize(string keyword)
	{
		return base.ShouldSerialize(_Canonical(keyword));
	}


	/// <inheritdoc/>
	public override bool TryGetValue(string keyword, [NotNullWhen(true)] out object? value)
	{
		return base.TryGetValue(_Canonical(keyword), out value);
	}
}
