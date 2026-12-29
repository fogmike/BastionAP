using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace BastionAP
{
	// ---- For parsing the Archipelago data stored externally in apdata.json. ----
	
	// The kinds of Item. Each entry here matches an item "category" in apdata.json, without spaces.
	internal enum ItemKind
	{
		Unknown,
		Weapon, 
		Shield, 
		SecretSkill,
		UpgradeComponent, 
		Memento, 
		Money,
		Spirit, 
		Idol,
		Core, 
		Level, 
		Building, 
		Roll,
	}

	// The kinds of Location. Each entry here matches a location "category". The kind determines what the location's "code_name" refers to.
	internal enum LocationKind
	{
		Unknown,
		Pickup,         // code_name is the code's reference to the pickup, on the location's "map"
		Level,          // code_name is irrelevant and is a duplicate of the "map" field: the location fires when that map is completed
		Shop,           // code_name is the original shop item in the Lost-and-Found that this entry replaces
		Upgrade,        // code_name is the code's name of the building that has to be upgraded
		Cores,          // code_name is an integer number of Cores that have to be banked
		Conversation,   // code_name is the code's reference name for the conversation topic that has to be heard
		Flag,           // code_name is the code's reference name for the script flag that is marked true when some event has been completed
	}

	// Loads apdata.json, the data file shared with the APWorld, and answers questions about it.
	internal static class ApData
	{
		
		// A helper class that stores data from an Item parsed from apdata.json.
		internal sealed class Item
		{
			public string Name;
			public string CodeName;
			public ItemKind Kind;
			public string[] Groups;

			// Held in the game as a weapon: it can be equipped, and (other than the Shield) can be equipped at an Arsenal.
			public bool IsWeapon
			{
				get { return Kind == ItemKind.Weapon || Kind == ItemKind.Shield || Kind == ItemKind.SecretSkill; }
			}

			// The game code calls both spirits and idols "upgrades".
			public bool IsSpiritOrIdol
			{
				get { return Kind == ItemKind.Spirit || Kind == ItemKind.Idol; }
			}
		}

		// A helper class for our special locations that are visible in the Lost-and-Found dependent on rules, so we make a class that contains those rules, rather than just a lookup dictionary. 
		internal sealed class ShopSlot
		{
			public long Id;
			public string Name;
			public string Region;
			public string CodeName;
			// From the "rules" list in apdata.json. All must hold for the entry to show.
			public readonly List<JToken> Rules = new List<JToken>();
		}
		
		// All Items can be held in a single dictionary (just need to map incoming ID from Archipelago to the locally constructed Item). 
		public static readonly Dictionary<long, Item> Items = new Dictionary<long, Item>();

		// While Locations get split into several types, each with appropriate dictionaries as below.
		
		// Lost-and-Found purchase slots are stored in the first dictionary. 
		// Items available for vanilla sale are unique and so had a unique shop name. Therefore these slots are keyed by the code name of the thing each Lost-and-Found entry replaces.
		public static readonly Dictionary<string, ShopSlot> ShopSlots = new Dictionary<string, ShopSlot>();

		// Simple dictionaries for mapping location IDs to "what has to happen", for locations that are parsed from the save (in Milestones). 
		// "What has to happen" could be the name of a checked flag, or a count for cores banked. 
		public static readonly Dictionary<long, string> UpgradeLocations = new Dictionary<long, string>();
		public static readonly Dictionary<long, int> CoreLocations = new Dictionary<long, int>();
		public static readonly Dictionary<long, string> ConversationLocations = new Dictionary<long, string>();
		public static readonly Dictionary<long, string> FlagLocations = new Dictionary<long, string>();

		// Simple dictionary for the PickupLocations, but this time from name -> ID instead of ID -> name, as the result of pickup code firing will be the name of the pickup. 
		// private instead of public so that only ApData is the source of truth for handling the construction of the unique PickupKey name.
		private static readonly Dictionary<string, long> PickupLocations = new Dictionary<string, long>();
		
		// Similarly for the dictionary for LevelLocations, but additionally this has to map a list of IDs rather than just one ID, since multiple locations are keyed off the same map. 
		// Also private instead of public just to match PickupLocations, since both are 'hooked from the game code' locations rather than 'parsed from the save data' locations. 
		private static readonly Dictionary<string, List<long>> LevelLocations = new Dictionary<string, List<long>>();

		// Store a hash fingerprint of the loaded apdata.json file, which is compared with a hash the APWorld sends, to confirm that both mod and apworld are using the same underlying data.
		public static string Hash;
		
		// Helper method to calculate said fingerprint. 
		// SHA-256 ignoring a byte order mark and carriage returns, as the APWorld does, so that only the line-ending style can differ between the two copies.
		// The actual comparison check is done by ApClient, after server connection. 
		// If we were feeling snazzy, we could ignore differences in sections that do not affect the mod, like Regions or Entrances. We are not feeling snazzy. 
		private static string Fingerprint(byte[] bytes)
		{
			int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
			byte[] text = bytes.Skip(start).Where(b => b != (byte)'\r').ToArray();

			using (SHA256 sha = SHA256.Create())
			{
				var hex = new StringBuilder();
				foreach (byte b in sha.ComputeHash(text)) hex.Append(b.ToString("x2"));
				return hex.ToString();
			}
		}

		// Actual method to read the file. Assumes the apdata.json is in the same folder as BastionAP.exe. 
		public static void Load()
		{
			string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "apdata.json");
			JObject root = JObject.Parse(File.ReadAllText(path));
			Hash = Fingerprint(File.ReadAllBytes(path));

			// Parse all Items. 
			foreach (JToken entry in root["items"]) AddItem(entry);
			// Parse all Locations. 
			foreach (JToken entry in root["locations"]) AddLocation(entry);

			// Parse all Rules (which are inherently location rules, not entrance rules). 
			// Only shop locations need their location rules known to the mod, as it uses these to block access to shop locations until logically available. 
			// Other location types are ignored here. The AP generator has access to all rules. 
			// TODO: This will likely need revisiting once there is an in-game tracker, which may need all rules to be known. 
			foreach (JToken entry in root["rules"] ?? new JArray())
				foreach (JToken name in entry["locations"])
					foreach (ShopSlot slot in ShopSlots.Values)
						if (slot.Name == (string)name) slot.Rules.AddRange(entry["rules"]);
			
			// By similar logic, Regions and Entrances are not needed by the mod, and are exclusively used by the apworld. 
			// (This is separate to the fact that Lost-and-Found Locations do store their associated Region, for disambiguation.)
			
			// Log counts for all parsed data. 
			Log.Write("Loaded " + Items.Count + " items, " + PickupLocations.Count + " pickup locations, " +
				LevelLocations.Values.Sum(ids => ids.Count) + " level locations, " +
				UpgradeLocations.Count + " upgrade locations, " + CoreLocations.Count + " Core locations, " +
				ConversationLocations.Count + " conversation locations, " + FlagLocations.Count +
				" flag locations and " + ShopSlots.Count + " shop locations.");
		}
		
		// Parsing for Items. 
		private static void AddItem(JToken entry)
		{
			long id = (long)entry["id"];
			// Shouldn't occur (is a bug in apdata.json if so), but log if there's a duplicated Item id. 
			if (Items.ContainsKey(id)) Log.Write("apdata.json: duplicate item ID " + id);

			var item = new Item
			{
				Name = (string)entry["name"],
				CodeName = (string)entry["code_name"],
				Groups = entry["groups"] == null ? new string[0]
					: entry["groups"].Select(g => (string)g).ToArray(),
			};
			
			// Derive the "Kind" field on the Item based on the apdata.json's "category" field, and complain if unmatchable. 
			string category = (string)entry["category"];
			if (category == null || !Enum.TryParse(category.Replace(" ", ""), out item.Kind))
				Log.Write("apdata.json: unknown category on item " + id);
			Items[id] = item;
		}
		
		// Parsing for Locations. 
		private static void AddLocation(JToken entry)
		{
			long id = (long)entry["id"];
			string codeName = (string)entry["code_name"];
			string map = (string)entry["map"];
			
			// Derive the "Kind" field on the Location based on the apdata.json's "category" field, and then do slightly different things based on answer. 
			LocationKind kind;
			// If Kind isn't matchable, set to Unknown. 
			if (!Enum.TryParse((string)entry["category"], true, out kind)) kind = LocationKind.Unknown;

			switch (kind)
			{
				case LocationKind.Pickup:
					// Determine unique name for the pickup (i.e. use the map value to disambiguate). 
					string key = PickupKey(map, codeName);
					// And then complain if it's actually a true duplicate (bug in input data if so). 
					if (PickupLocations.ContainsKey(key)) Log.Write("apdata.json: duplicate location " + key);
					PickupLocations[key] = id;
					break;

				case LocationKind.Level:
					// If the location data had no map, log an error. 
					if (map == null)
					{
						Log.Write("apdata.json: missing map on level location " + id);
						break;
					}
					List<long> ids;
					// Determine list of applicable locations based on map name and add to it, or create if the list doesn't exist i.e. this is the first one. 
					if (!LevelLocations.TryGetValue(map, out ids)) LevelLocations[map] = ids = new List<long>();
					ids.Add(id);
					break;

				case LocationKind.Shop:
					// Uniquely identify shop locations based on the name of what used to be there. Complain if a duplicate. 
					if (codeName == null || ShopSlots.ContainsKey(codeName))
					{
						Log.Write("apdata.json: missing or repeated code name on shop location " + id);
						break;
					}
					// Populate a new ShopSlot object with appropriate data.
					ShopSlots[codeName] = new ShopSlot
					{
						Id = id,
						Name = (string)entry["name"],
						Region = (string)entry["region"],
						CodeName = codeName,
					};
					break;

				// And the rest are just simple mappings of the ID to code_name. 
				case LocationKind.Upgrade: UpgradeLocations[id] = codeName; break;
				case LocationKind.Cores: CoreLocations[id] = int.Parse(codeName); break;
				case LocationKind.Conversation: ConversationLocations[id] = codeName; break;
				case LocationKind.Flag: FlagLocations[id] = codeName; break;

				default:
					// Hit only if Kind was earlier set to Unknown. 
					Log.Write("apdata.json: unknown category on location " + id);
					break;
			}
		}

		// ---- Methods for other code to ask about items. ----

		// Takes a list of item IDs including repeats (i.e. the list sent by the server), and returns a matching group of the Item objects we've constructed. Will not return anything for item IDs that apdata.json doesn't have an entry for. 
		public static IEnumerable<Item> Known(long[] received)
		{
			return received.Where(Items.ContainsKey).Select(id => Items[id]);
		}

		// Method that returns true if apdata.json has an item with this code_name that passes a provided boolean test.
		public static bool AnyItem(string codeName, Func<Item, bool> test)
		{
			return Items.Values.Any(item => item.CodeName == codeName && test(item));
		}

		// Return the game's name for every weapon, shield, and secret skill that is a known AP item.
		public static IEnumerable<string> WeaponNames()
		{
			return Items.Values.Where(item => item.IsWeapon).Select(item => item.CodeName).Distinct();
		}

		// ---- Methods for other code to ask about locations. ----

		// Wrapper around TryGetValue that constructs our unique identifier for pickups. 
		public static bool TryGetPickup(string map, string codeName, out long id)
		{
			return PickupLocations.TryGetValue(PickupKey(map, codeName), out id);
		}
		
		// Nothing special needed for the levels, but a wrapper needed anyway because LevelLocations is private. 
		public static bool TryGetLevel(string map, out List<long> ids)
		{
			return LevelLocations.TryGetValue(map, out ids);
		}
		
		// Helper method to return a unique key for a pickup, created as a combination of its name and its source map. 
		// Individual pickups may be duplicates (e.g. "Something Stringy"), but within each map, there are no duplicates, so the combination of both pieces of information is a unique identifier. 
		private static string PickupKey(string map, string codeName)
		{
			return map + "/" + codeName;
		}

		// Helper method to check whether the overall collection state satisfy a shop entry's rules, as the APWorld's logic would. 
		// Used to determine whether a given shop slot should be shown in the game.
		public static bool IsOpen(ShopSlot slot, long[] received)
		{
			return slot.Rules.All(rule => Holds(rule, received));
		}

		// Mod code to understand the Rule Builder rules that above shop entries use.
		private static bool Holds(JToken rule, long[] received)
		{
			string type = (string)rule["rule"];
			JToken args = rule["args"];
			int count = (int?)args["count"] ?? 1;
			IEnumerable<Item> owned = Known(received);

			switch (type)
			{
				case "Has":
					return owned.Count(item => item.Name == (string)args["item_name"]) >= count;
				case "HasGroup":
					return owned.Count(item => item.Groups.Contains((string)args["item_name_group"])) >= count;
				case "HasGroupUnique":
					return owned.Where(item => item.Groups.Contains((string)args["item_name_group"]))
						.Distinct().Count() >= count;
				default:
					// Show the entry rather than lock it for good.
					Log.Write("Shop: the mod does not understand the rule " + type);
					return true;
			}
		}
	}
}
