using System;
using System.Collections.Generic;
using System.Reflection;

namespace BastionAP
{
	// Loads the game's asset packages, so that a weapon's animations are in memory before it is given to the player. One package loads at a time, over many frames.
	// Vanilla does this anyway, but expects a certain ordering (e.g. when a given weapon might be available) that we can sequence-break when receiving Items from AP. 
	internal static class Packages
	{
		private static PropertyInfo assetManager;
		private static object weaponContent;
		private static MethodInfo startLoading, isLoading, updateAssets;
		private static string loading;
		private static readonly HashSet<string> Loaded = new HashSet<string>();
	
		// Helper method to check if we're 'busy'; returns true while we're in the middle of loading. Prompts Mod.OnUpdate to call Continue every frame until we're done.  
		public static bool Busy
		{
			get { return loading != null; }
		}

		public static void Apply()
		{
			assetManager = Game.Property(Game.Find("GSGE.AssetManager"), "Instance");
			weaponContent = Enum.Parse(Game.Find("GSGE.CMID"), "WEAPON_LOADOUT");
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

			object assets = assetManager.GetValue(null, null);
			if (startLoading == null)
			{
				// The object doing the loading only exists once the game is running.
				Type type = assets.GetType();
				startLoading = Game.Method(type, "startLoadingPackage",
					new[] { typeof(string), weaponContent.GetType(), typeof(bool) });
				isLoading = Game.Method(type, "isLoadingAnyPackage");
				updateAssets = Game.Method(type, "update");
			}

			startLoading.Invoke(assets, new[] { name, weaponContent, true });
			loading = name;
			Log.Write("Loading package " + name);
			return false;
		}

		// Call every frame while Busy. Returns true once the package has finished.
		public static bool Continue(object gameTime)
		{
			try
			{
				object assets = assetManager.GetValue(null, null);
				updateAssets.Invoke(assets, new[] { gameTime, null });
				if ((bool)isLoading.Invoke(assets, null)) return false;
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
