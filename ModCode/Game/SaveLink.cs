using System;
using System.Collections.Generic;
using System.Linq;

namespace BastionAP
{
	// Keeps the run (seed and slot) inside the Bastion save, as flags.
	internal static class SaveLink
	{
		private const string RunPrefix = "AP_Run_", LocationPrefix = "AP_Location_";

		private const string FlagSet = "GLOBAL_SCRIPTS";

		public static void Apply()
		{
			ApClient.ReadSaveRun = () => Flags(RunPrefix).FirstOrDefault();
			ApClient.WriteSaveRun = run => Game.SetFlag(FlagSet, RunPrefix + run);
			ApClient.ReadSaveLocations = () => Flags(LocationPrefix).Select(long.Parse).ToArray();
			ApClient.WriteSaveLocation = id => Game.SetFlag(FlagSet, LocationPrefix + id);
		}

		// The rest of each flag starting with the prefix.
		private static IEnumerable<string> Flags(string prefix)
		{
			HashSet<string> flags = Game.Flags(FlagSet);
			if (flags == null) return new string[0];

			return flags
				.Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
				.Select(name => name.Substring(prefix.Length));
		}
	}
}
