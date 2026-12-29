using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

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
		private const string Icon = "GUI\\Icons\\Icon_MonumentPiece01";

		// Only Rucks in the Bastion has this topic, so it identifies him.
		private const string RucksTopic = "Narrator_CitySeal";

		// The narration line belongs to the opening level, whose sounds the Bastion does not normally load.
		private const string NarrationBank = "Content\\Audio\\ProtoIntro01WaveBank.xwb";

		private static Type conversationType, textType;
		private static FieldInfo conversations, texts, audioManager, audioEngine;
		private static PropertyInfo interactData;
		private static ConstructorInfo waveBank;
		private static object loadedFor;

		public static void Apply()
		{
			Type interact = Game.Find("GSGE.Code.Things.Interact");
			Type data = Game.Find("GSGE.GameDataManager");
			Type audio = Game.Find("GSGE.AudioManager");
			conversationType = Game.Find("GSGE.ConversationData");
			textType = Game.Find("GSGE.TextData");

			conversations = Game.Field(data, "m_conversationData");
			texts = Game.Field(data, "m_textData");
			interactData = Game.Property(interact, "Data");
			audioManager = Game.Field(audio, "audioManager");
			audioEngine = Game.Field(audio, "audioEngine");

			// Patch methods the game calls when loading conversation topics, to run some extra code of our own beforehand to inject the bonus topic.
			Game.Patch(Game.Method(interact, "checkNextConversation"), typeof(StartingItems),
				prefix: nameof(BeforeTopics));
			Game.Patch(Game.Method(interact, "getAvailableConversations"), typeof(StartingItems),
				prefix: nameof(BeforeTopics));
		}

		// Runs before the game looks at a speaker's topics.
		private static void BeforeTopics(object __instance)
		{
			try
			{
				object data = interactData.GetValue(__instance, null);
				var topics = (List<string>)AccessTools.Property(data.GetType(), "Conversations").GetValue(data, null);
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
			var names = (IDictionary)texts.GetValue(null);
			if (!names.Contains(Topic))
			{
				object text = Activator.CreateInstance(textType);
				Set(text, "m_name", Topic);
				Set(text, "DisplayName", Title);
				Set(text, "Description", Description);
				names[Topic] = text;
			}

			var all = (IList)conversations.GetValue(null);
			FieldInfo name = AccessTools.Field(conversationType, "m_name");
			foreach (object existing in all)
				if ((string)name.GetValue(existing) == Topic) return;

			object topic = Activator.CreateInstance(conversationType);
			Set(topic, "m_name", Topic);
			Set(topic, "Animation", "");
			Set(topic, "Sound", "");
			Set(topic, "Narration", Narration);
			Set(topic, "IconGraphic", Icon);
			all.Add(topic);
			Log.Write("Added the starting items topic for Rucks.");
		}

		private static void Set(object target, string member, object value)
		{
			PropertyInfo property = AccessTools.Property(target.GetType(), member);
			if (property != null) property.SetValue(target, value, null);
			else AccessTools.Field(target.GetType(), member).SetValue(target, value);
		}

		// Loads the opening level's sounds alongside the Bastion's, once, to allow the game to access the narration line.
		private static void LoadNarration()
		{
			try
			{
				object manager = audioManager.GetValue(null);
				if (manager == null) return;
				object engine = audioEngine.GetValue(manager);
				if (engine == null || ReferenceEquals(engine, loadedFor)) return;
				loadedFor = engine;

				if (waveBank == null)
					waveBank = AccessTools.Constructor(
						AccessTools.TypeByName("Supergiant.MonoGame.Audio.WaveBank"),
						new[] { engine.GetType(), typeof(string) });
				// The bank adds itself to the engine and loads in the background.
				waveBank.Invoke(new[] { engine, (object)NarrationBank });
				Log.Write("Loaded the narration for the starting items.");
			}
			catch (Exception ex)
			{
				// The topic still works, without its line.
				Log.Write("Starting items narration FAILED: " + ex);
			}
		}
	}
}
