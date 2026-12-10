namespace Robbiblubber.Data.SharepointTables;



/// <summary>This enumeration defines the ways a connection signs in to Microsoft Entra ID.</summary>
public enum SharepointAuthentication: int
{
	/// <summary>The user signs in interactively; on Windows through the Web Account Manager (single sign-on with the Windows
	///          account), elsewhere in the system browser.</summary>
	INTERACTIVE = 0,

	/// <summary>The user signs in on another device with a code (for consoles and remote sessions).</summary>
	DEVICE_CODE = 1,

	/// <summary>The application signs in with a client secret (app-only, no user).</summary>
	CLIENT_SECRET = 2,

	/// <summary>The application signs in with a certificate (app-only, no user).</summary>
	CERTIFICATE = 3
}
