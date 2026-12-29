using System;
using System.Collections.Generic;
using GSGE;
using Microsoft.Xna.Framework;

namespace BastionAP
{
	// Loads the game's asset packages, so that a weapon's animations are in memory before it is given to the player. One package loads at a time, over many frames.
	// Vanilla does this anyway, but expects a certain ordering (e.g. when a given weapon might be available) that we can sequence-break when receiving Items from AP. 
	internal static class Packages
	{
		private static string loading;
		private static readonly HashSet<string> Loaded = new HashSet<string>();
	
		// Helper method to check if we're 'busy'; returns true while we're in the middle of loading. Prompts Mod.OnUpdate to call Continue every frame until we're done.  
		public static bool Busy
		{
			get { return loading != null; }
		}

		// A map change can unload packages, so they are requested again if needed.
		public static void Forget()
		{
			Loaded.Clear();
			loading = null;
		}

		// Returns true if the package is loaded; otherwise starts loading it.
		public static bool Ready(string name)
		{
			if (Loaded.Contains(name)) return true;
			if (Busy) return false;

			AssetManager.Instance.startLoadingPackage(name, CMID.WEAPON_LOADOUT, true);
			loading = name;
			Log.Write("Loading package " + name);
			return false;
		}

		// Call every frame while Busy. Returns true once the package has finished.
		public static bool Continue(GameTime gameTime)
		{
			try
			{
				AssetManager.Instance.update(gameTime, null);
				if (AssetManager.Instance.isLoadingAnyPackage()) return false;
				Log.Write("Loaded package " + loading);
			}
			catch (Exception ex)
			{
				// Carry on anyway: the next map change will fix any missing animations.
				Log.Write("Loading package FAILED for " + loading + ": " + ex);
			}

			Loaded.Add(loading);
			loading = null;
			return true;
		}
	}
}
