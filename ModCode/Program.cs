using System;
using System.IO;
using System.Reflection;

namespace BastionAP
{
	internal static class Program
	{
		// This launcher must sit in the Bastion install folder, next to Bastion.exe, so that the game finds its DLLs and Content folder as usual.
		[STAThread]
		private static void Main(string[] args)
		{
			try
			{
				string folder = AppDomain.CurrentDomain.BaseDirectory;
				Directory.SetCurrentDirectory(folder);
				// Tells Steam which game this is, as we aren't launched from the Steam library.
				string appIdFile = Path.Combine(folder, "steam_appid.txt");
				if (!File.Exists(appIdFile)) File.WriteAllText(appIdFile, "107100");
				// Wipe the old log whenever the game is freshly started.
				Log.Clear();
	
				// Find the vanilla game.
				Assembly game = Assembly.LoadFrom(Path.Combine(folder, "Bastion.exe"));
				MethodInfo entry = game.EntryPoint;

				// The Mod holds all the stuff that patches or supplements the vanilla game code. It doesn't directly interact with the AP server.
				Mod.Apply(game);
				// The network code runs on a separate thread for performance/non-blocking reasons. Thread safety is needed in Log calls given they share the same log file.
				ApClient.Start();

				object[] parameters = entry.GetParameters().Length == 0
					? null
					: new object[] { args };
				entry.Invoke(null, parameters);

				Console.WriteLine("Game exited normally.");
			}
			catch (Exception ex)
			{
				Console.WriteLine(ex);
				File.WriteAllText(
					Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BastionAP-error.log"),
					ex.ToString());
			}

			Console.WriteLine("Press Enter to close.");
			Console.ReadLine();
		}
	}
}
