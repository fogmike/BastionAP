using System;
using System.Reflection;
using HarmonyLib;

namespace BastionAP
{
	// When we pick up something in-game (like a weapon or an item) that is an Archipelago location, send the location, and block the pickup itself.
	internal static class Pickups
	{
		private static MethodInfo makePermanent;

		public static void Apply()
		{
			// This is the game's method that prevents a pickup from respawning. (Wild that they called it a 'death'.) We grab it here for later use in BlockReward. 
			makePermanent = Game.Method(Game.Find("GSGE.World"), "makeDeathPermanent");
			// Patch the ...Loot.onUsed (that the game fires when picking up an object) with our own before/after code. 
			Game.Patch(Game.Method(Game.Find("GSGE.Code.Things.Loot"), "onUsed"), typeof(Pickups),
				prefix: nameof(BeforeUsed), finalizer: nameof(AfterUsed));
		}
		
		// Our own pickup-handling code that fires before the game's. 
		// __instance refers to what object onUsed is being called on, i.e. our relevant pickup item. 
		// __state is passed on to AfterUsed (to handle our cleanup).
		private static void BeforeUsed(object __instance, out Action __state)
		{
			__state = null;
			try
			{
				// Pull the internal game's name of the pickup. 
				string name = Game.NameOf(__instance);
				long id;
				// Verify if the pickup is associated with a location. Return true/false, and return the location id if true. 
				// "name" is going to end up matching on the apdata.json's entry for "code_name", which therefore must be correct. 
				// Matching the map too is required to distinguish between non-unique pickups like upgrade components, or 'not real' pickups like temporary weapon pickups from Proving Grounds. 
				// If the attempt fails, just return out of BeforeUsed. The regular game pickup code will now fire without modification. Since BeforeUsed completed with __state as null, AfterUsed will also do nothing. 
				if (!ApData.TryGetPickup(Maps.Current, name, out id)) return;

				Log.Write("Location found: " + Maps.Current + "/" + name + " (ID: " + id + ")");
				// Record the location as having been checked. 
				ApClient.Check(id);
				// Now that the pickup did what we want, interfere with the game's default pickup behaviour, to prevent getting the vanilla item as well. 
				// The BlockReward method will render the game's normal onUsed mechanically impotent. It will still fire, giving us the usual animations/sounds/etc. 
				// After the below BlockReward call, BeforeUsed exits, so the game's onUsed happens next. 
				__state = BlockReward(__instance);
			}
			catch (Exception ex)
			{
				Log.Write("Check detection FAILED: " + ex);
			}
		}

		// Makes this pickup give nothing, and returns an action that undoes the change.
		private static Action BlockReward(object loot)
		{
			// Grab Bastion's inbuilt "Type Of Loot" for the pickup and save it for later. 
			object data = AccessTools.Property(loot.GetType(), "Data").GetValue(loot, null);
			PropertyInfo typeOfLoot = AccessTools.Property(data.GetType(), "TypeOfLoot");
			object original = typeOfLoot.GetValue(data, null);

			// Change it to EXTRA_LIFE. This appears to now be unused in Bastion's code and the main onUsed function has no reward for EXTRA_LIFE, but still does its usual tidying up, saving us from re-implementing animations etc.. 
			object extraLifeType = Enum.Parse(typeOfLoot.PropertyType, "EXTRA_LIFE");

			// Most reward branches normally do the below, so the pickup does not come back. (Health and ammo do not.) We need to re-do it given there is no "EXTRA_LIFE" branch. 
			makePermanent.Invoke(null, new[] { loot });
			// This is the actual change, overriding the value of "Type Of Loot" for our pickup to be EXTRA_LIFE. 
			typeOfLoot.SetValue(data, extraLifeType, null);
			Log.Write("Blocked the normal reward (Type: " + original + ").");

			// Create a function to restore the original data, since the pickup data is shared between all instances of a given object name, and we don't guaranteeably want to modify the full set. 
			return () => typeOfLoot.SetValue(data, original, null);
		}
		
		// Runs after the game's onUsed code, even if that code threw an error.
		// If BeforeUsed gave us a __state to run, do so, i.e. revert the data change back to its original type.
		private static void AfterUsed(Action __state)
		{
			if (__state != null) __state();
		}
	}
}
