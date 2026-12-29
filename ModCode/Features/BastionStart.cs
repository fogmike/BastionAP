using System;
using GSGE;
using GSGE.Code.DataStructures;
using GSGE.Code.GUI;
using GSGE.Code.Players;

namespace BastionAP
{
	// Starts a new game in the Bastion instead of the tutorial.
	internal static class BastionStart
	{
		public static void Apply()
		{
			// Patch the game's startGame to jump in first with our own code. 
			Game.Patch(Game.Method(typeof(StoryStartScreen), nameof(StoryStartScreen.startGame)), typeof(BastionStart), prefix: nameof(BeforeStartGame));
		}

		// Because this is a Harmony prefix method, returning false skips the game's own startGame, while returning true allows it to continue.
		private static bool BeforeStartGame()
		{
			try
			{
				// Verify that a) you've never been to the Bastion, and b) you've never been anywhere, to confirm that this is a new game. 
				// (Same method the underlying game code used to determine to drop you into the tutorial level.)
				bool newGame = !StoryStartScreen.hasStartedHub() && ProgressHelper.getLastMapStarted() == null;
				// If it's not a new game, let the normal game start method run. 
				if (!newGame) return true;

				// New Game switches saving off, and only the opening level, which we skipped here, switches it back on. So we set it ourselves. 
				ProgressManager.AllowSave = true;
				// Start at the Bastion. 
				World.requestBegin(MapData.getDefaultMapPath() + Maps.Bastion + ".map");
				// Fade in the audio like the normal startGame method would.
				AudioManager.MusicFadeIn(0.5f);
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
