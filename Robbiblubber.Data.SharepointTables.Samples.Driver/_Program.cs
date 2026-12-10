namespace Robbiblubber.Data.SharepointTables.Samples.Driver;

using System.Runtime.Versioning;



/// <summary>This class contains the entry point of the sample.</summary>
[SupportedOSPlatform("windows")]
internal static class _Program
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Starts the application.</summary>
	[STAThread]
	private static void Main()
	{
		ApplicationConfiguration.Initialize();
		Application.Run(new MainWindow());
	}
}
