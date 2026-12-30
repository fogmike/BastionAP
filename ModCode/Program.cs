using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace BastionAP
{
	internal static class Program
	{
		// This launcher must sit in the Bastion install folder, next to Bastion.exe, so that the game finds its DLLs and Content folder as usual.
		// The mod's own DLLs are in the BastionAP folder, so we have to say where to find them before anything uses them.
		[STAThread]
		private static void Main(string[] args)
		{
			AppDomain.CurrentDomain.AssemblyResolve += FindModAssembly;
			Run(args);
		}

		// Called by .NET when it cannot find a DLL itself. Returning null means "not one of ours".
		private static Assembly FindModAssembly(object sender, ResolveEventArgs missing)
		{
			string file = Path.Combine(Paths.ModFolder, new AssemblyName(missing.Name).Name + ".dll");
			// Windows marks downloaded files as coming from the internet, which plain LoadFrom refuses to load. "Unsafe" here means
			// "load it anyway", and applies only to the DLLs in our own folder.
			return File.Exists(file) ? Assembly.UnsafeLoadFrom(file) : null;
		}

		// Kept separate from Main, and never merged into it, so that no DLL is needed before the line above has run.
		[MethodImpl(MethodImplOptions.NoInlining)]
		private static void Run(string[] args)
		{
			try
			{
				string folder = Paths.GameFolder;
				Directory.SetCurrentDirectory(folder);
				// Tells Steam which game this is (107100 is Bastion), as we aren't launched from the Steam library.
				Environment.SetEnvironmentVariable("SteamAppId", "107100");
				Directory.CreateDirectory(Paths.ModFolder);
				// Wipe the old log whenever the game is freshly started.
				Log.Clear();
	
				// Find the vanilla game.
				// Loaded by name, so that it is the same copy of the game our own code is compiled against.
				Assembly game = Assembly.Load("Bastion");
				MethodInfo entry = game.EntryPoint;

				// The Mod holds all the stuff that patches or supplements the vanilla game code. It doesn't directly interact with the AP server.
				Mod.Apply();
				// The network code runs on a separate thread for performance/non-blocking reasons. It waits until the player connects from the menu. Thread safety is needed in Log calls given they share the same log file.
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
				Directory.CreateDirectory(Paths.ModFolder);
				File.WriteAllText(
					Path.Combine(Paths.ModFolder, "BastionAP-error.log"),
					ex.ToString());
			}

			Console.WriteLine("Press Enter to close.");
			Console.ReadLine();
		}
	}
}
