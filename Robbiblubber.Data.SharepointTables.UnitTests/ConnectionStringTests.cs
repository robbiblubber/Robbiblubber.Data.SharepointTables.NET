namespace Robbiblubber.Data.SharepointTables.UnitTests;

using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests <see cref="SharepointConnectionStringBuilder"/>.</summary>
[TestFixture]
public class ConnectionStringTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords compare without case, spaces and underscores; synonyms work.</summary>
	[Test]
	public void Keywords_Normalized()
	{
		SharepointConnectionStringBuilder b = new("url=https://contoso.sharepoint.com/sites/a;clientid=33333333-3333-3333-3333-333333333333;client_secret=s3cret;AUTHENTICATION=client secret;page_size=50");

		Assert.That(b.Site, Is.EqualTo("https://contoso.sharepoint.com/sites/a"));
		Assert.That(b.ClientId, Is.EqualTo("33333333-3333-3333-3333-333333333333"));
		Assert.That(b.ClientSecret, Is.EqualTo("s3cret"));
		Assert.That(b.Authentication, Is.EqualTo(SharepointAuthentication.CLIENT_SECRET));
		Assert.That(b.PageSize, Is.EqualTo(50));
		Assert.That(b.ContainsKey("Client Id"), Is.True);
		Assert.That(b.ContainsKey("ClientID"), Is.True);
	}


	/// <summary>Unset settings return their defaults; setting a default removes the keyword.</summary>
	[Test]
	public void Defaults()
	{
		SharepointConnectionStringBuilder b = new();

		Assert.That(b.Authentication, Is.EqualTo(SharepointAuthentication.INTERACTIVE));
		Assert.That(b.PageSize, Is.EqualTo(500));
		Assert.That(b.Timeout, Is.EqualTo(100));
		Assert.That(b.RetryCount, Is.EqualTo(5));
		Assert.That(b.UseBroker, Is.False);
		Assert.That(b.TokenCache, Is.True);
		Assert.That(b.GraphEndpoint, Is.EqualTo("https://graph.microsoft.com/v1.0/"));

		b.Site = "https://contoso.sharepoint.com";
		b.PageSize = 100;
		b.UseBroker = true;
		b.Authentication = SharepointAuthentication.DEVICE_CODE;
		Assert.That(b.ConnectionString, Does.Contain("Page Size=100").And.Contain("Use Broker=true").And.Contain("Authentication=DEVICE_CODE"));

		b.PageSize = 500;
		b.UseBroker = false;
		b.Authentication = SharepointAuthentication.INTERACTIVE;
		b.Site = "";
		Assert.That(b.ConnectionString, Is.Empty);
	}


	/// <summary>Authentication accepts names with and without underscores and spaces.</summary>
	[TestCase("DeviceCode", SharepointAuthentication.DEVICE_CODE)]
	[TestCase("device_code", SharepointAuthentication.DEVICE_CODE)]
	[TestCase("Certificate", SharepointAuthentication.CERTIFICATE)]
	[TestCase("interactive", SharepointAuthentication.INTERACTIVE)]
	public void Authentication_Parse(string text, SharepointAuthentication expected)
	{
		Assert.That(new SharepointConnectionStringBuilder("Authentication=" + text).Authentication, Is.EqualTo(expected));
	}


	/// <summary>Unknown authentication throws.</summary>
	[Test]
	public void Authentication_Unknown()
	{
		Assert.Throws<ArgumentException>(() => _ = new SharepointConnectionStringBuilder("Authentication=Magic").Authentication);
	}


	/// <summary>The tenant is derived from the site host when it is not set.</summary>
	[TestCase("https://contoso.sharepoint.com/sites/a", "", "contoso.onmicrosoft.com")]
	[TestCase("https://contoso-my.sharepoint.com/personal/x", "", "contoso.onmicrosoft.com")]
	[TestCase("https://intranet.example.com/sites/a", "", "organizations")]
	[TestCase("https://contoso.sharepoint.com/sites/a", "fabrikam.com", "fabrikam.com")]
	public void Tenant_Effective(string site, string tenant, string expected)
	{
		SharepointConnectionStringBuilder b = new() { Site = site, Tenant = tenant };
		Assert.That(b._EffectiveTenant, Is.EqualTo(expected));
		Assert.That(b._Authority, Is.EqualTo("https://login.microsoftonline.com/" + expected));
	}


	/// <summary>The Graph path of the site is built from the URL or taken from a site ID.</summary>
	[TestCase("https://contoso.sharepoint.com/sites/test", "sites/contoso.sharepoint.com:/sites/test")]
	[TestCase("https://contoso.sharepoint.com/sites/test/", "sites/contoso.sharepoint.com:/sites/test")]
	[TestCase("https://contoso.sharepoint.com/sites/My Site", "sites/contoso.sharepoint.com:/sites/My%20Site")]
	[TestCase("https://contoso.sharepoint.com", "sites/contoso.sharepoint.com")]
	[TestCase("contoso.sharepoint.com,1,2", "sites/contoso.sharepoint.com,1,2")]
	public void SitePath(string site, string expected)
	{
		Assert.That(new SharepointConnectionStringBuilder() { Site = site }._SitePath, Is.EqualTo(expected));
	}


	/// <summary>Scopes default to .default of the Graph endpoint.</summary>
	[Test]
	public void Scopes()
	{
		SharepointConnectionStringBuilder b = new();
		Assert.That(b._ScopeList, Is.EqualTo(new[] { "https://graph.microsoft.com/.default" }));

		b.GraphEndpoint = "https://graph.microsoft.us/v1.0";
		Assert.That(b.GraphEndpoint, Is.EqualTo("https://graph.microsoft.us/v1.0/"));
		Assert.That(b._ScopeList, Is.EqualTo(new[] { "https://graph.microsoft.us/.default" }));

		b.Scopes = "Sites.Read.All, User.Read";
		Assert.That(b._ScopeList, Is.EqualTo(new[] { "Sites.Read.All", "User.Read" }));
	}


	/// <summary>A valid configuration passes the validation.</summary>
	[Test]
	public void Validate_Valid()
	{
		Assert.DoesNotThrow(() => new SharepointConnectionStringBuilder(_GraphData.CONNECTION_STRING).Validate());
		Assert.DoesNotThrow(() => new SharepointConnectionStringBuilder(_GraphData.CONNECTION_STRING + ";Authentication=ClientSecret;Client Secret=x").Validate());
	}


	/// <summary>Invalid configurations throw.</summary>
	[TestCase("Client Id=33333333-3333-3333-3333-333333333333", typeof(ArgumentException))]
	[TestCase("Site=nonsense;Client Id=33333333-3333-3333-3333-333333333333", typeof(ArgumentException))]
	[TestCase("Site=https://contoso.sharepoint.com", typeof(ArgumentException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=abc", typeof(ArgumentException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=33333333-3333-3333-3333-333333333333;Authentication=ClientSecret", typeof(ArgumentException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=33333333-3333-3333-3333-333333333333;Authentication=Certificate", typeof(ArgumentException))]
	[TestCase("Site=https://intranet.example.com;Client Id=33333333-3333-3333-3333-333333333333;Authentication=ClientSecret;Client Secret=x", typeof(ArgumentException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=33333333-3333-3333-3333-333333333333;Page Size=0", typeof(ArgumentOutOfRangeException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=33333333-3333-3333-3333-333333333333;Page Size=5001", typeof(ArgumentOutOfRangeException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=33333333-3333-3333-3333-333333333333;Retry Count=11", typeof(ArgumentOutOfRangeException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=33333333-3333-3333-3333-333333333333;Page Size=abc", typeof(ArgumentException))]
	[TestCase("Site=https://contoso.sharepoint.com;Client Id=33333333-3333-3333-3333-333333333333;Graph Endpoint=http://graph", typeof(ArgumentException))]
	public void Validate_Invalid(string connectionString, Type exception)
	{
		Assert.That(() => new SharepointConnectionStringBuilder(connectionString).Validate(), Throws.TypeOf(exception));
	}
}
