using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Packets;
using Newtonsoft.Json.Linq;

namespace BastionAP
{
	// Everything that talks to the Archipelago server. Knows nothing about Bastion's code.
	//
	// A "run" is one seed and slot. For each one, the items received and the locations completed are kept on disk, so the game carries on without a connection and anything the server has not heard about is sent later.
	internal static class ApClient
	{
		// Class to hold data for a given run. 
		// The Items/Locations here do not necessarily align with the server's view - the below class is about our local copy. Keeping it in sync is part of what we need to then do.
		private sealed class Run
		{
			// What Items have been received. 
			public List<long> Items = new List<long>();
			// What Locations have been completed. 
			public HashSet<long> Locations = new HashSet<long>();
			// Whether we have goaled our game.
			public bool Goal;
		}

		// Supplied by the game side, so that the run is remembered inside each save.
		public static Func<string> ReadSaveRun;          // null if the save has none yet
		public static Action<string> WriteSaveRun;
		public static Func<long[]> ReadSaveLocations;       // locations made before it had a run
		public static Action<long> WriteSaveLocation;

		// The APWorld versions this build works with. Any with this major.minor version is compatible (e.g. 0.1.2, 0.1.3, 0.1.4 all match against "0.1").
		// Later, when connecting, a mismatched version will cause a connection to be refused.
		private const string ApWorldVersion = "0.1";

		private const int RetrySeconds = 10, PingSeconds = 10, PingTimeoutSeconds = 5;

		private static readonly object Gate = new object();
		private static readonly Dictionary<string, Run> Runs = new Dictionary<string, Run>();
		private static readonly AutoResetEvent Wake = new AutoResetEvent(false);

		// Set by the connection thread. Both are only meaningful while connected.
		private static volatile ArchipelagoSession session;
		private static volatile string liveRun;

		private static string lastProblem, reportedMismatch;

		// Initialization of the dedicated separate network thread.
		public static void Start()
		{
			// Read configuration settings (e.g. host, port...) from disk. 
			Dictionary<string, string> settings = LoadSettings();
			// Construct a new thread and begin running it.
			var thread = new Thread(() => Work(settings)) { IsBackground = true, Name = "BastionAPClient" };
			thread.Start();
		}

		// Call from the game thread while a save is being played. A save with no run takes the one connected to.
		public static void SyncSave()
		{
			// Run determined from the server connection.
			string live = liveRun;
			// Run from the save-data. 
			string run = SavedRun();
			if (run == null)
			{
				// If there's no connected run at all, there's nothing to do.
				if (live == null) return;
				// Otherwise, set the saved run to the connected run.
				Bind(live);
				return;
			}
			
			// If there's a connected run that conflicts with the saved run, report a mismatch. 
			string mismatch = live != null && live != run ? run + " / " + live : null;
			if (mismatch != null && mismatch != reportedMismatch)
				Log.Write("WARNING: this save belongs to " + run + " but the server is " + live +
					". Nothing will be exchanged with the server while it is loaded.");
			reportedMismatch = mismatch;
		}

		// Item IDs received so far by the current save's run, oldest first.
		public static long[] ReceivedItems()
		{
			string run = SavedRun() ?? liveRun;
			if (run == null) return new long[0];
			lock (Gate) return Load(run).Items.ToArray();
		}

		// True if this location is already recorded for the current save's run.
		public static bool IsLocationDone(long locationId)
		{
			string run = SavedRun() ?? liveRun;
			if (run == null) return SaveLocations().Contains(locationId);

			lock (Gate)
				if (Load(run).Locations.Contains(locationId)) return true;

			ArchipelagoSession current = session;
			return current != null && run == liveRun
				&& current.Locations.AllLocationsChecked.Contains(locationId);
		}

		public static void SendLocation(long locationId)
		{
			string run = SavedRun();
			if (run == null && liveRun != null) run = Bind(liveRun);

			if (run == null)
			{
				// No server yet for this save, so the location travels in the save itself.
				if (WriteSaveLocation != null) WriteSaveLocation(locationId);
				Log.Write("Not connected: location kept in the save.");
				return;
			}

			lock (Gate)
			{
				Run record = Load(run);
				if (record.Locations.Add(locationId)) Save(run, record);
			}
			if (session == null) Log.Write("Not connected: location will be sent once connected.");
			Wake.Set();
		}

		// Kept on disk like a location, so it still reaches the server if finished offline.
		public static void ReachGoal()
		{
			string run = SavedRun();
			if (run == null && liveRun != null) run = Bind(liveRun);
			if (run == null)
			{
				Log.Write("This save has never connected, so there is no goal to report.");
				return;
			}

			lock (Gate)
			{
				Run record = Load(run);
				if (record.Goal) return;
				record.Goal = true;
				Save(run, record);
			}
			if (session == null) Log.Write("Not connected: goal will be sent once connected.");
			Wake.Set();
		}

		// Retrieve the save-data stored run.
		private static string SavedRun()
		{
			return ReadSaveRun == null ? null : ReadSaveRun();
		}

		private static long[] SaveLocations()
		{
			return ReadSaveLocations == null ? new long[0] : ReadSaveLocations();
		}

		private static string Bind(string run)
		{
			if (WriteSaveRun == null) return null;
			WriteSaveRun(run);
			long[] carried = SaveLocations();
			lock (Gate)
			{
				Run record = Load(run);
				foreach (long id in carried) record.Locations.Add(id);
				Save(run, record);
			}
			Log.Write("This save now belongs to " + run);
			Wake.Set();
			return run;
		}

		// The connection thread: keeps a connection up and sends what the server is missing.
		private static void Work(Dictionary<string, string> settings)
		{
			var sent = new HashSet<long>();   // sent on the present connection
			bool goalSent = false;
			DateTime nextPing = DateTime.MinValue;
			while (true)
			{
				try
				{
					ArchipelagoSession current = session;
					bool lost = current != null && !current.Socket.Connected;
					if (current != null && !lost && DateTime.UtcNow >= nextPing)
					{
						nextPing = DateTime.UtcNow.AddSeconds(PingSeconds);
						lost = !Answers(current);
					}
					if (lost)
					{
						Log.Write("Connection lost. Retrying every " + RetrySeconds + " seconds.");
						session = null;
						liveRun = null;
						current.Socket.DisconnectAsync();
						current = null;
					}

					if (current == null)
					{
						sent.Clear();
						goalSent = false;
						Connect(settings);
					}

					current = session;
					string run = liveRun;
					if (current != null && run != null)
					{
						CopyItems(run);
						SendPendingLocations(current, run, sent);
						if (!goalSent) goalSent = SendGoal(current, run);
					}
				}
				catch (Exception ex)
				{
					Report("Connection FAILED: " + ex.Message);
				}

				Wake.WaitOne(TimeSpan.FromSeconds(session == null ? RetrySeconds : 2));
			}
		}

		private static void Connect(Dictionary<string, string> settings)
		{
			string host = settings["host"];
			int port = int.Parse(settings["port"]);
			string password = settings["password"].Length == 0 ? null : settings["password"];

			ArchipelagoSession attempt = ArchipelagoSessionFactory.CreateSession(host, port);
			LoginResult result = attempt.TryConnectAndLogin(
				settings["game"], settings["slot"], ItemsHandlingFlags.AllItems, password: password);

			if (!result.Successful)
			{
				Report("Could not connect to " + host + ":" + port + " as " + settings["slot"] + ": " +
					string.Join("; ", ((LoginFailure)result).Errors));
				attempt.Socket.DisconnectAsync();
				return;
			}

			string mismatch = Mismatch(((LoginSuccessful)result).SlotData);
			if (mismatch != null)
			{
				Report("NOT CONNECTED, version mismatch: " + mismatch +
					" Nothing will be exchanged with this server.");
				attempt.Socket.DisconnectAsync();
				return;
			}

			string run = Clean(attempt.RoomState.Seed) + "_" + Clean(settings["slot"]);
			session = attempt;
			liveRun = run;
			lastProblem = null;
			Log.Write("Connected to " + run);
		}

		// Why this mod cannot play the generated game, or null if it can.
		private static string Mismatch(Dictionary<string, object> slotData)
		{
			string version = Text(slotData, "apworld_version");
			if (version == null || !version.StartsWith(ApWorldVersion + ".", StringComparison.Ordinal))
				return "the game was generated with APWorld " + (version ?? "(no version sent)") +
					", but this mod needs " + ApWorldVersion + ".x.";

			string hash = Text(slotData, "apdata_hash");
			if (hash != ApData.Hash)
				return hash == null
					? "the APWorld sent no apdata fingerprint."
					: "apdata.json in the game folder is not the one the game was generated with.";

			return null;
		}

		private static string Text(Dictionary<string, object> slotData, string key)
		{
			object value;
			return slotData != null && slotData.TryGetValue(key, out value) && value != null
				? value.ToString() : null;
		}

		// The library can go on reporting a dead connection as open, so send something
		// small and check that it goes. It is a message addressed to this slot alone.
		private static bool Answers(ArchipelagoSession current)
		{
			try
			{
				Task ping = current.Socket.SendPacketAsync(
					new BouncePacket { Slots = new List<int> { current.ConnectionInfo.Slot } });
				return ping.Wait(TimeSpan.FromSeconds(PingTimeoutSeconds));
			}
			catch (Exception)
			{
				return false;
			}
		}

		// Keeps the copy on disk up to date. The server's list only ever grows.
		private static void CopyItems(string run)
		{
			ArchipelagoSession current = session;
			if (current == null || run != liveRun) return;

			long[] items = current.Items.AllItemsReceived.Select(item => (long)item.ItemId).ToArray();
			lock (Gate)
			{
				Run record = Load(run);
				if (items.Length <= record.Items.Count) return;
				record.Items = items.ToList();
				Save(run, record);
			}
		}

		private static void SendPendingLocations(ArchipelagoSession current, string run, HashSet<long> sent)
		{
			long[] ids;
			lock (Gate) ids = Load(run).Locations.ToArray();
			ids = ids.Where(id => !sent.Contains(id) && !current.Locations.AllLocationsChecked.Contains(id))
				.ToArray();
			if (ids.Length == 0) return;

			// Not the blocking form: that never returns if the connection has dropped.
			current.Locations.CompleteLocationChecksAsync(ids);
			foreach (long id in ids) sent.Add(id);
			Log.Write("Sent locations: " + string.Join(", ", ids));
		}

		// True once the goal has been sent. Sending it again after reconnecting is harmless.
		private static bool SendGoal(ArchipelagoSession current, string run)
		{
			lock (Gate)
				if (!Load(run).Goal) return false;

			current.Socket.SendPacketAsync(
				new StatusUpdatePacket { Status = ArchipelagoClientState.ClientGoal });
			Log.Write("Sent goal.");
			return true;
		}

		// Logs a connection problem once, not on every retry.
		private static void Report(string problem)
		{
			if (problem != lastProblem) Log.Write(problem);
			lastProblem = problem;
		}

		private static string FileFor(string run)
		{
			return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BastionAP.saves", run + ".json");
		}

		// Call only while holding Gate.
		private static Run Load(string run)
		{
			Run record;
			if (Runs.TryGetValue(run, out record)) return record;

			record = new Run();
			try
			{
				string path = FileFor(run);
				if (File.Exists(path))
				{
					JObject root = JObject.Parse(File.ReadAllText(path));
					record.Items = root["items"].Select(id => (long)id).ToList();
					record.Locations = new HashSet<long>(root["locations"].Select(id => (long)id));
					record.Goal = (bool?)root["goal"] ?? false;
				}
			}
			catch (Exception ex)
			{
				Log.Write("Reading the record for " + run + " FAILED: " + ex);
			}
			Runs[run] = record;
			return record;
		}

		// Call only while holding Gate. Writes a new file first, so a crash cannot
		// leave a half-written record.
		private static void Save(string run, Run record)
		{
			try
			{
				string path = FileFor(run);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				var root = new JObject
				{
					{ "items", new JArray(record.Items.Cast<object>().ToArray()) },
					{ "locations", new JArray(record.Locations.Cast<object>().ToArray()) },
					{ "goal", record.Goal },
				};
				File.WriteAllText(path + ".new", root.ToString());
				if (File.Exists(path)) File.Replace(path + ".new", path, null);
				else File.Move(path + ".new", path);
			}
			catch (Exception ex)
			{
				Log.Write("Writing the record for " + run + " FAILED: " + ex);
			}
		}

		// Makes text safe to use in a file name and a save flag.
		private static string Clean(string text)
		{
			return new string(text.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
		}

		private static Dictionary<string, string> LoadSettings()
		{
			string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BastionAP.cfg");
			if (!File.Exists(path))
			{
				File.WriteAllLines(path, new[]
				{
					"host=localhost", "port=38281", "slot=Player1", "password=", "game=Bastion"
				});
			}

			var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
			{
				{ "host", "localhost" }, { "port", "38281" }, { "slot", "Player1" },
				{ "password", "" }, { "game", "Bastion" }
			};

			foreach (string line in File.ReadAllLines(path))
			{
				int split = line.IndexOf('=');
				if (split > 0) settings[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
			}
			return settings;
		}
	}
}
