namespace Robbiblubber.Data.SharepointTables.UnitTests;

using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests <see cref="SharepointTokenProvider"/> without signing in.</summary>
[TestFixture]
public class TokenProviderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connections with the same sign-in configuration share one provider; secrets and settings separate them.</summary>
	[Test]
	public void Get_Shared()
	{
		string cs = _GraphData.CONNECTION_STRING + ";Authentication=ClientSecret;Client Secret=a";

		SharepointTokenProvider a = SharepointTokenProvider.Get(cs);
		SharepointTokenProvider b = SharepointTokenProvider.Get(cs + ";Page Size=10");
		SharepointTokenProvider c = SharepointTokenProvider.Get(_GraphData.CONNECTION_STRING + ";Authentication=ClientSecret;Client Secret=b");
		SharepointTokenProvider d = SharepointTokenProvider.Get(_GraphData.CONNECTION_STRING);

		Assert.That(b, Is.SameAs(a));
		Assert.That(c, Is.Not.SameAs(a));
		Assert.That(d, Is.Not.SameAs(a));
	}


	/// <summary>Invalid configurations throw when the provider is created.</summary>
	[Test]
	public void Get_Invalid()
	{
		Assert.That(() => SharepointTokenProvider.Get("Site=https://contoso.sharepoint.com"), Throws.ArgumentException);
		Assert.That(() => new SharepointTokenProvider("Client Id=33333333-3333-3333-3333-333333333333"), Throws.ArgumentException);
	}


	/// <summary>Signing out before signing in does nothing; without token cache there is no cache error.</summary>
	[Test]
	public async Task SignOut_Empty()
	{
		SharepointTokenProvider p = new(_GraphData.CONNECTION_STRING + ";Token Cache=false");
		await p.SignOutAsync();
		Assert.That(p.CacheError, Is.Null);
	}
}
