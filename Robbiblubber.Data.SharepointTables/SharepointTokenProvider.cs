namespace Robbiblubber.Data.SharepointTables;

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Broker;
using Microsoft.Identity.Client.Extensions.Msal;



/// <summary>This class provides access tokens through the Microsoft Authentication Library (MSAL).</summary>
/// <remarks><para>Connections with the same sign-in configuration share one instance (<see cref="Get(string)"/>), so additional
///          connections and clones do not ask the user again.</para>
///          <para>Interactive sign-in uses the Web Account Manager on Windows (<see cref="SharepointConnectionStringBuilder.UseBroker"/>);
///          the app registration then needs the redirect URI <c>ms-appx-web://microsoft.aad.brokerplugin/&lt;client ID&gt;</c>.
///          Without broker the system browser is used with <c>http://localhost</c>.</para></remarks>
public sealed class SharepointTokenProvider: ISharepointTokenProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the token cache.</summary>
	private const string _CACHE_FILE = "sharepointtables.msal.cache";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared providers by sign-in configuration.</summary>
	private static readonly ConcurrentDictionary<string, SharepointTokenProvider> _Providers = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings.</summary>
	private readonly SharepointConnectionStringBuilder _Settings;

	/// <summary>Serializes sign-ins, so that parallel requests do not open several prompts.</summary>
	private readonly SemaphoreSlim _Lock = new(1, 1);

	/// <summary>Public client application.</summary>
	private IPublicClientApplication? _Public;

	/// <summary>Confidential client application.</summary>
	private IConfidentialClientApplication? _Confidential;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <exception cref="ArgumentException">Thrown when the configuration is invalid.</exception>
	public SharepointTokenProvider(string connectionString)
	{
		_Settings = new(connectionString);
		_Settings.Validate();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if interactive sign-in uses the Web Account Manager.</summary>
	private bool _UsesBroker
	{
		get { return (_Settings.UseBroker && OperatingSystem.IsWindows() && (_Settings.Authentication == SharepointAuthentication.INTERACTIVE)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the foreground window.</summary>
	/// <returns>Returns the window handle.</returns>
	[SupportedOSPlatform("windows")]
	[DllImport("user32.dll", EntryPoint = "GetForegroundWindow")]
	private static extern IntPtr _GetForegroundWindow();


	/// <summary>Gets the parent window for the broker.</summary>
	/// <returns>Returns the window handle.</returns>
	private static IntPtr _GetParentWindow()
	{
		IntPtr rval = (ParentWindow?.Invoke() ?? IntPtr.Zero);
		if((rval == IntPtr.Zero) && OperatingSystem.IsWindows()) { rval = _GetForegroundWindow(); }
		return rval;
	}


	/// <summary>Writes a device code message to the standard error stream.</summary>
	/// <param name="message">Message.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the message is written.</returns>
	private static Task _WriteDeviceCode(string message, CancellationToken cancellationToken)
	{
		return Console.Error.WriteLineAsync(message);
	}


	/// <summary>Gets a hash of the secrets of a configuration.</summary>
	/// <param name="settings">Settings.</param>
	/// <returns>Returns the hash.</returns>
	private static string _HashSecrets(SharepointConnectionStringBuilder settings)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(settings.ClientSecret + "\n" + settings.CertificatePassword)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the persistent token cache.</summary>
	/// <param name="cache">Token cache of the application.</param>
	/// <returns>Returns a task that completes when the cache is registered.</returns>
	private async Task _RegisterCacheAsync(ITokenCache cache)
	{
		if(!_Settings.TokenCache) { return; }

		try
		{
			string dir = _Settings.TokenCacheDirectory;
			if(dir.Length == 0) { dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "robbiblubber.org", "SharepointTables"); }

			StorageCreationProperties p = new StorageCreationPropertiesBuilder(_CACHE_FILE, dir)
											  .WithMacKeyChain("Robbiblubber.Data.SharepointTables", "MSALCache")
											  .WithLinuxKeyring("org.robbiblubber.sharepointtables.cache", MsalCacheHelper.LinuxKeyRingDefaultCollection,
																"Robbiblubber SharePoint Tables token cache",
																new KeyValuePair<string, string>("Version", "1"),
																new KeyValuePair<string, string>("Product", "Robbiblubber.Data.SharepointTables"))
											  .Build();
			MsalCacheHelper helper = await MsalCacheHelper.CreateAsync(p).ConfigureAwait(false);
			helper.VerifyPersistence();
			helper.RegisterCache(cache);
			CacheError = null;
		}
		catch(Exception ex) { CacheError = ex.Message; }
	}


	/// <summary>Gets the public client application.</summary>
	/// <returns>Returns the application.</returns>
	private async Task<IPublicClientApplication> _GetPublicAsync()
	{
		if(_Public is not null) { return _Public; }

		PublicClientApplicationBuilder b = PublicClientApplicationBuilder.Create(_Settings.ClientId).WithAuthority(_Settings._Authority);
		if(_UsesBroker)
		{
			b = b.WithBroker(new BrokerOptions(BrokerOptions.OperatingSystems.Windows)).WithParentActivityOrWindow(_GetParentWindow);
		}
		else { b = b.WithRedirectUri((_Settings.RedirectUri.Length > 0) ? _Settings.RedirectUri : "http://localhost"); }

		IPublicClientApplication rval = b.Build();
		await _RegisterCacheAsync(rval.UserTokenCache).ConfigureAwait(false);
		return (_Public = rval);
	}


	/// <summary>Gets the confidential client application.</summary>
	/// <returns>Returns the application.</returns>
	/// <exception cref="SharepointException">Thrown when the certificate cannot be loaded.</exception>
	private IConfidentialClientApplication _GetConfidential()
	{
		if(_Confidential is not null) { return _Confidential; }

		ConfidentialClientApplicationBuilder b = ConfidentialClientApplicationBuilder.Create(_Settings.ClientId).WithAuthority(_Settings._Authority);
		if(_Settings.Authentication == SharepointAuthentication.CLIENT_SECRET) { b = b.WithClientSecret(_Settings.ClientSecret); }
		else { b = b.WithCertificate(_LoadCertificate()); }

		return (_Confidential = b.Build());
	}


	/// <summary>Loads the certificate.</summary>
	/// <returns>Returns the certificate.</returns>
	/// <exception cref="SharepointException">Thrown when the certificate cannot be loaded.</exception>
	private X509Certificate2 _LoadCertificate()
	{
		try
		{
			if(_Settings.CertificateFile.Length > 0)
			{
				string? pwd = ((_Settings.CertificatePassword.Length == 0) ? null : _Settings.CertificatePassword);
#if NET9_0_OR_GREATER
				return X509CertificateLoader.LoadPkcs12FromFile(_Settings.CertificateFile, pwd);
#else
				return new X509Certificate2(_Settings.CertificateFile, pwd);
#endif
			}

			using X509Store store = new(StoreName.My, StoreLocation.CurrentUser);
			store.Open(OpenFlags.ReadOnly);
			X509Certificate2Collection found = store.Certificates.Find(X509FindType.FindByThumbprint, _Settings.CertificateThumbprint.Replace(" ", string.Empty), false);
			if(found.Count == 0) { throw new SharepointException($"Certificate not found: {_Settings.CertificateThumbprint}"); }
			return found[0];
		}
		catch(CryptographicException ex) { throw new SharepointException("The certificate cannot be loaded: " + ex.Message, ex); }
	}


	/// <summary>Gets a token for the user.</summary>
	/// <param name="scopes">Scopes.</param>
	/// <param name="interactive">Determines if the user may be asked to sign in.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the authentication result.</returns>
	/// <exception cref="SharepointException">Thrown when the user has to sign in, but interaction is not allowed.</exception>
	private async Task<AuthenticationResult> _GetUserTokenAsync(IReadOnlyList<string> scopes, bool interactive, CancellationToken cancellationToken)
	{
		IPublicClientApplication app = await _GetPublicAsync().ConfigureAwait(false);

		IAccount? account = (await app.GetAccountsAsync().ConfigureAwait(false)).FirstOrDefault();
		if((account is null) && _UsesBroker) { account = PublicClientApplication.OperatingSystemAccount; }

		if(account is not null)
		{
			try
			{
				return await app.AcquireTokenSilent(scopes, account).ExecuteAsync(cancellationToken).ConfigureAwait(false);
			}
			catch(MsalUiRequiredException) {}
			catch(MsalServiceException) when (interactive)
			{
				// The broker can fail silently for the operating system account (for example ApiContractViolation);
				// the interactive sign-in below then asks for the account.
			}
		}

		if(!interactive) { throw new SharepointException("The user has to sign in."); }

		if(_Settings.Authentication == SharepointAuthentication.DEVICE_CODE)
		{
			Func<string, CancellationToken, Task> handler = (DeviceCodeHandler ?? _WriteDeviceCode);
			return await app.AcquireTokenWithDeviceCode(scopes, m => handler(m.Message, cancellationToken)).ExecuteAsync(cancellationToken).ConfigureAwait(false);
		}

		AcquireTokenInteractiveParameterBuilder b = app.AcquireTokenInteractive(scopes);
		if((account is not null) && (!ReferenceEquals(account, PublicClientApplication.OperatingSystemAccount))) { b = b.WithAccount(account); }
		else { b = b.WithPrompt(Prompt.SelectAccount); }
		if(_UsesBroker) { b = b.WithParentActivityOrWindow(_GetParentWindow()); }

		return await b.ExecuteAsync(cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets a function that returns the window that owns interactive sign-in dialogs; when it is NULL or returns
	///          zero, the foreground window is used.</summary>
	public static Func<IntPtr>? ParentWindow
	{
		get; set;
	}


	/// <summary>Gets or sets a function that shows the device code message to the user; when it is NULL, the message is written
	///          to the standard error stream.</summary>
	public static Func<string, CancellationToken, Task>? DeviceCodeHandler
	{
		get; set;
	}


	/// <summary>Gets why the persistent token cache could not be used, or NULL when it works or is switched off.</summary>
	public string? CacheError
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the shared provider for a sign-in configuration.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the provider.</returns>
	/// <exception cref="ArgumentException">Thrown when the configuration is invalid.</exception>
	public static SharepointTokenProvider Get(string connectionString)
	{
		SharepointConnectionStringBuilder s = new(connectionString);
		s.Validate();
		return _Providers.GetOrAdd(s._GetSignInKey() + "|" + _HashSecrets(s), _ => new SharepointTokenProvider(connectionString));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISharepointTokenProvider                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async ValueTask<string> GetTokenAsync(IReadOnlyList<string> scopes, bool interactive, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(scopes);

		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			AuthenticationResult r;
			if(_Settings.IsAppOnly) { r = await _GetConfidential().AcquireTokenForClient(scopes).ExecuteAsync(cancellationToken).ConfigureAwait(false); }
			else { r = await _GetUserTokenAsync(scopes, interactive, cancellationToken).ConfigureAwait(false); }

			return r.AccessToken;
		}
		catch(MsalException ex) { throw new SharepointException(ex.Message, ex); }
		finally { _Lock.Release(); }
	}


	/// <inheritdoc/>
	public async ValueTask SignOutAsync(CancellationToken cancellationToken = default)
	{
		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			_Confidential = null;
			if(_Settings.IsAppOnly) { return; }

			IPublicClientApplication app = await _GetPublicAsync().ConfigureAwait(false);
			foreach(IAccount i in await app.GetAccountsAsync().ConfigureAwait(false))
			{
				await app.RemoveAsync(i).ConfigureAwait(false);
			}
		}
		catch(MsalException ex) { throw new SharepointException(ex.Message, ex); }
		finally { _Lock.Release(); }
	}
}
