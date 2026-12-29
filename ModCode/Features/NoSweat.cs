using System.Collections.Generic;
using GSGE;
using static GSGE.ProgressManager;

namespace BastionAP
{
	// Implement No-Sweat Mode (unlimited revives) as a switch that can be flipped at any time.
	//
	// The game decides this from a flag in the save, CASUAL_MODE, which it normally sets only when a No-Sweat game is started. We make that flag follow our setting instead. 
	// While the flag is present, dying does not use up a retry, so switching it off again leaves you with exactly as many as you had, to avoid 'farming' retries by toggling the switch.
	internal static class NoSweat
	{
		public static bool On
		{
			get { return ModMenu.Settings.NoSweat; }
		}

		public static void Toggle()
		{
			ModMenu.Settings.NoSweat = !On;
			ModMenu.Settings.Save();
			Update();
		}

		// Makes the save being played agree with the setting. The list is changed directly, so no game scripts react.
		public static void Update()
		{
			HashSet<string> flags = Game.Flags(FlagSet.FLAGS);
			if (flags == null) return;

			if (On) flags.Add(CASUAL_MODE);
			else flags.Remove(CASUAL_MODE);
		}
	}
}
