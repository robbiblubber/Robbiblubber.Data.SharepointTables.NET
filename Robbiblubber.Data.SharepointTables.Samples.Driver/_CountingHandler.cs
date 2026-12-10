namespace Robbiblubber.Data.SharepointTables.Samples.Driver;

using System.Diagnostics;
using System.Runtime.Versioning;



/// <summary>This class counts the HTTP requests of the driver.</summary>
/// <remarks>The class is marked as non-user code, so that the debugger does not stop at cancelled requests (Just My Code).</remarks>
[SupportedOSPlatform("windows"), DebuggerNonUserCode]
internal sealed class _CountingHandler: DelegatingHandler
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of requests.</summary>
	private int _Count;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _CountingHandler(): base(new SocketsHttpHandler() { PooledConnectionLifetime = TimeSpan.FromMinutes(5), AutomaticDecompression = System.Net.DecompressionMethods.All })
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the function that logs requests, if any.</summary>
	internal Action<string>? Logger
	{
		get; set;
	}


	/// <summary>Gets the number of requests so far.</summary>
	internal int Count
	{
		get { return _Count; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DelegatingHandler                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref _Count);
		HttpResponseMessage rval = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

		if(Logger is Action<string> log)
		{
			string prefer = (request.Headers.TryGetValues("Prefer", out IEnumerable<string>? p) ? ("  [Prefer: " + string.Join(",", p) + "]") : string.Empty);
			log(request.Method.Method + " " + Uri.UnescapeDataString(request.RequestUri?.PathAndQuery ?? string.Empty) + prefer + " → " + ((int) rval.StatusCode));
		}
		return rval;
	}
}
