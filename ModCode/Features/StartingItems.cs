using System;
using System.Collections.Generic;
using System.Reflection;
using Archipelago.MultiClient.Net.Enums;
using GSGE;
using GSGE.Code.GUI;
using GSGE.Code.Things;
using HarmonyLib;
using Supergiant.MonoGame.Audio;

namespace BastionAP
{
	// Adds a topic to Rucks in the Bastion, "The Archipelago", with no prerequisites. Hearing it sends the Conversation locations in apdata.json.
	internal static class StartingItems
	{
		// Topic has to match the code_name for Conversation locations in apdata.json
		private const string Topic = "AP_StartingItems";
		private const string Title = "The Archipelago";
		private const string Description = "Rucks heard that you come from a strange land. He has a few things to get you started.";
		private const string Narration = "1-1Narration3";
		private const string Icon = "GUI\\Icons\\Icon_MonumentPiece01";     // only seen if our own icon can't be loaded
		private const float IconWidth = 75f;        // about the size of the other topics' icons

		// Only Rucks in the Bastion has this topic, so it identifies him.
		private const string RucksTopic = "Narrator_CitySeal";

		// The narration line belongs to the opening level, whose sounds the Bastion does not normally load.
		private const string NarrationBank = "Content\\Audio\\ProtoIntro01WaveBank.xwb";

		// The parts of the game's data and sound systems that it keeps private.
		private static FieldInfo conversations, texts, audioManager, audioEngine, waveBanks;
		private static FieldInfo topicIcon;         // and of one entry in the list of topics
		private static AudioEngine loadedFor;
		private static WaveBank narration;

		public static void Apply()
		{
			conversations = Game.Field(typeof(GameDataManager), "m_conversationData");
			texts = Game.Field(typeof(GameDataManager), "m_textData");
			audioManager = Game.Field(typeof(AudioManager), "audioManager");
			audioEngine = Game.Field(typeof(AudioManager), "audioEngine");
			waveBanks = Game.Field(typeof(AudioEngine), "Wavebanks");

			// The game keeps the class for an entry in the list of topics private, so find it by name.
			Type entry = AccessTools.Inner(typeof(ConversationInventoryScreen), "ConversationComponent");
			topicIcon = Game.Field(entry, "Icon");
			Game.Patch(Game.Constructor(entry), typeof(StartingItems), postfix: nameof(AfterTopicEntry));

			// The game releases its own sounds when the sound system shuts down, so release ours just before.
			Game.Patch(Game.Method(typeof(AudioManager), "Dispose", new[] { typeof(bool) }), typeof(StartingItems),
				prefix: nameof(BeforeSoundShutdown));

			// Patch methods the game calls when loading conversation topics, to run some extra code of our own beforehand to inject the bonus topic.
			Game.Patch(Game.Method(typeof(Interact), nameof(Interact.checkNextConversation)), typeof(StartingItems),
				prefix: nameof(BeforeTopics));
			Game.Patch(Game.Method(typeof(Interact), nameof(Interact.getAvailableConversations)), typeof(StartingItems),
				prefix: nameof(BeforeTopics));
		}

		// Runs when an entry in the list of topics is made. __0 is the topic's name.
		private static void AfterTopicEntry(GUIComponent __instance, string __0)
		{
			if (__0 != Topic) return;
			try
			{
				// Ours isn't one of the game's pictures, so it can't be named in the topic's data.
				TextureHandle? picture = ItemStyle.Icon(ItemFlags.Advancement);
				if (picture == null) return;
				var icon = (GUIComponentImage)topicIcon.GetValue(__instance);
				icon.setTexture(picture.Value);
				icon.setScale(IconWidth / picture.Value.Width);
			}
			catch (Exception ex)
			{
				Log.Write("Starting items icon FAILED: " + ex);
			}
		}

		// Runs before the game looks at a speaker's topics.
		private static void BeforeTopics(Interact __instance)
		{
			try
			{
				List<string> topics = __instance.Data.Conversations;
				if (!topics.Contains(RucksTopic)) return;

				Register();
				// First in the list, so it is the first thing Rucks offers.
				if (!topics.Contains(Topic)) topics.Insert(0, Topic);
				LoadNarration();
			}
			catch (Exception ex)
			{
				Log.Write("Starting items topic FAILED: " + ex);
			}
		}

		// The game reloads its data from time to time, so check on every call of BeforeTopics, to ensure we don't lose data we injected earlier.
		private static void Register()
		{
			var names = (Dictionary<string, TextData>)texts.GetValue(null);
			if (!names.ContainsKey(Topic))
			{
				var text = new TextData();
				text.m_name = Topic;
				Set(text, "DisplayName", Title);
				Set(text, "Description", Description);
				names[Topic] = text;
			}

			var all = (List<ConversationData>)conversations.GetValue(null);
			foreach (ConversationData existing in all)
				if (existing.m_name == Topic) return;

			var topic = new ConversationData();
			topic.m_name = Topic;
			Set(topic, "Animation", "");
			Set(topic, "Sound", "");
			Set(topic, "Narration", Narration);
			Set(topic, "IconGraphic", Icon);
			all.Add(topic);
			Log.Write("Added the starting items topic for Rucks.");
		}

		// Sets a property that the game only lets its own classes change.
		private static void Set(object target, string property, string value)
		{
			AccessTools.Property(target.GetType(), property).SetValue(target, value, null);
		}

		// Loads the opening level's sounds alongside the Bastion's, once, to allow the game to access the narration line.
		private static void LoadNarration()
		{
			try
			{
				object manager = audioManager.GetValue(null);
				if (manager == null) return;
				var engine = (AudioEngine)audioEngine.GetValue(manager);
				if (engine == null || ReferenceEquals(engine, loadedFor)) return;
				loadedFor = engine;

				// The bank adds itself to the engine and loads in the background.
				narration = new WaveBank(engine, NarrationBank);
				Log.Write("Loaded the narration for the starting items.");
			}
			catch (Exception ex)
			{
				// The topic still works, without its line.
				Log.Write("Starting items narration FAILED: " + ex);
			}
		}

		// The game crashes on exit if a sound bank it does not know about is still loaded at this point.
		private static void BeforeSoundShutdown()
		{
			if (narration == null) return;

			WaveBank bank = narration;
			AudioEngine engine = loadedFor;
			narration = null;
			loadedFor = null;

			// Releasing it can fail if it had not finished loading.
			Log.Guard("Releasing the narration", bank.Dispose);
			// Make sure it is off the list either way, as that is what causes the crash.
			Log.Guard("Removing the narration", () => ((List<WaveBank>)waveBanks.GetValue(engine)).Remove(bank));
		}
	}
}
