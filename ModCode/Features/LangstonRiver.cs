using System;
using System.Collections.Generic;
using System.Linq;
using GSGE;

namespace BastionAP
{
	// Adjusts the level script for Langston River as the game reads it. No game content files on disk are changed (to allow clean uninstallation of the mod without affecting the vanilla game).
	// Langston River normally leads straight into Prosper Bluff, and vanilla does them both back to back. 
	// Prosper Bluff is a true separate level for us (since it has an overworld map entry), so we want to keep them separate, so we override Langston River's ending behaviour to return to the Bastion instead.
	internal static class LangstonRiver
	{
		// Only Langston River's script contains this line, so use it as an identifier.
		private const string Marker = "LoadMap Survivor02";

		public static void Apply()
		{
			// Harmony patch at the point of the game's own code where it's about to read the level scripts, where we jump in first.
			Game.Patch(Game.Method(typeof(ScriptManager), nameof(ScriptManager.parseScripts)), typeof(LangstonRiver),
				prefix: nameof(BeforeParse));
		}

		// __0 is the argument the game is using, which is the list of script lines about to be parsed.
		private static void BeforeParse(ref List<string> __0)
		{
			try
			{
				// Don't interfere if it's not the Langston River level script we're reading. 
				if (!__0.Any(line => line.Contains(Marker))) return;

				List<string> edited = __0.ToList();
				// Update the script line that governs the next-level target on completion of Langston River.
				ReturnToBastion(edited);
				// Update the script that the game's code is about to read, and let it then get on with parsing our newly modified version.
				__0 = edited;
			}
			catch (Exception ex)
			{
				Log.Write("Langston River script changes FAILED: " + ex);
			}
		}

		// When finishing the level, come back to the Bastion instead of Prosper Bluff. 
		private static void ReturnToBastion(List<string> lines)
		{
			// Find the line that controls the next level, and record which line of the script that is. 
			int line = lines.FindIndex(l => l.Trim().StartsWith(Marker));
			
			// Complain if we can't identify a correct-looking line. 
			if (line < 0)
			{
				Log.Write("Langston River script: could not find the right line to edit.");
				return;
			}

			// Replace the normal ending line with our own, changing only the target map. 
			// Original target map is "Survivor02".
			lines[line] = lines[line].Replace("Survivor02", Maps.Bastion);
			Log.Write("Langston River script: overwriting next-level target.");
		}
	}
}
