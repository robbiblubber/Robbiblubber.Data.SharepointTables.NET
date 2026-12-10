namespace Robbiblubber.Data.SharepointTables;



/// <summary>Classes that implement this interface provide access tokens for Microsoft Graph.</summary>
/// <remarks><para>The default implementation is <see cref="SharepointTokenProvider"/> (MSAL). Own implementations can be set with
///          <see cref="SharepointConnection.TokenProvider"/>, for example for tests or for tokens from another source.</para>
///          <para>Implementations must be thread-safe; several connections can share one provider.</para></remarks>
public interface ISharepointTokenProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an access token.</summary>
	/// <param name="scopes">Scopes.</param>
	/// <param name="interactive">Determines if the user may be asked to sign in. When FALSE and no token is cached, the
	///                           method throws a <see cref="SharepointException"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the access token.</returns>
	/// <exception cref="SharepointException">Thrown when no token can be obtained.</exception>
	public ValueTask<string> GetTokenAsync(IReadOnlyList<string> scopes, bool interactive, CancellationToken cancellationToken = default);


	/// <summary>Removes cached accounts and tokens, so that the next request signs in again.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the accounts are removed.</returns>
	public ValueTask SignOutAsync(CancellationToken cancellationToken = default);
}
