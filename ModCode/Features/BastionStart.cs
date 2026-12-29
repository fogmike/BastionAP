using System;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// Starts a new game in the Bastion instead of the tutorial.
	internal static class BastionStart
	{
		private static MethodInfo hasStartedHub, lastMapStarted, mapPath, requestBegin, musicFadeIn;
		private static FieldInfo allowSave;
		
		// Grab a bunch of the game's own methods/fields that we plan to read or patch. 
		public static void Apply()
		{
			Type screen = Game.Find("GSGE.Code.GUI.StoryStartScreen");
			hasStartedHub = Game.Method(screen, "hasStartedHub");
			lastMapStarted = Game.Method(Game.Find("GSGE.Code.Players.ProgressHelper"), "getLastMapStarted");
			mapPath = Game.Method(Game.Find("GSGE.Code.DataStructures.MapData"), "getDefaultMapPath");
			requestBegin = Game.Method(Game.Find("GSGE.World"), "requestBegin", new[] { typeof(string) });
			allowSave = Game.Field(Game.Find("GSGE.ProgressManager"), "AllowSave");
			// Only a nicety, so the mod still starts without it.
			musicFadeIn = AccessTools.Method(Game.Find("GSGE.AudioManager"), "MusicFadeIn", new[] { typeof(float) });
			
			// Patch the game's startGame to jump in first with our own code. 
			Game.Patch(Game.Method(screen, "startGame"), typeof(BastionStart), prefix: nameof(BeforeStartGame));
		}

		// Because this is a Harmony prefix method, returning false skips the game's own startGame, while returning true allows it to continue.
		private static bool BeforeStartGame()
		{
			try
			{
				// Verify that a) you've never been to the Bastion, and b) you've never been anywhere, to confirm that this is a new game. 
				// (Same method the underlying game code used to determine to drop you into the tutorial level.)
				bool newGame = !(bool)hasStartedHub.Invoke(null, null) && lastMapStarted.Invoke(null, null) == null;
				// If it's not a new game, let the normal game start method run. 
				if (!newGame) return true;

				// New Game switches saving off, and only the opening level, which we skipped here, switches it back on. So we set it ourselves. 
				allowSave.SetValue(null, true);
				// Start at the Bastion. 
				requestBegin.Invoke(null, new object[] { (string)mapPath.Invoke(null, null) + Maps.Bastion + ".map" });
				// Fade in the audio like the normal startGame method would.
				if (musicFadeIn != null) musicFadeIn.Invoke(null, new object[] { 0.5f });
				Log.Write("New game: starting in the Bastion.");
				return false;
			}
			catch (Exception ex)
			{
				Log.Write("Bastion start FAILED: " + ex);
				// Fail safe and start the game normally. 
				return true;
			}
		}
	}
}
