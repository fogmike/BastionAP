using Archipelago.MultiClient.Net.Enums;
using Newtonsoft.Json.Linq;

namespace BastionAP
{
	internal enum NoticeKind
	{
		Sent,       // our location held someone else's item
		Found,      // our location held our own item
		Received,
	}

	// One thing to tell the player about an item. Never changed once made.
	internal sealed class Notice
	{
		public readonly NoticeKind Kind;
		public readonly string Item;
		public readonly ItemFlags Flags;        // progression, useful, trap, or none of these
		public readonly string Player;          // who it went to or came from, or null if nobody else

		public Notice(NoticeKind kind, string item, ItemFlags flags, string player)
		{
			Kind = kind;
			Item = item;
			Flags = flags;
			Player = player;
		}

		// For the run record on disk.
		public JObject ToJson()
		{
			return new JObject
			{
				{ "kind", (int)Kind }, { "item", Item }, { "flags", (int)Flags }, { "player", Player },
			};
		}

		public static Notice FromJson(JToken json)
		{
			return new Notice((NoticeKind)(int)json["kind"], (string)json["item"], (ItemFlags)(int)json["flags"],
				(string)json["player"]);
		}
	}
}
