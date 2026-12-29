using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Models;
using Archipelago.MultiClient.Net.Packets;
using Newtonsoft.Json.Linq;

namespace BastionAP
{
	internal enum ConnectionState
	{
		Disconnected,
		Connecting,
		Connected,
	}

	// Everything that talks to the Archipelago server. Knows nothing about Bastion's code.
	//
	// A connection is only made when the player asks for one (see the Connection screen), and is not retried if it fails or drops.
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
			// What is at each of our locations, as the server told us on connecting. Each is ready to use as a notice.
			public Dictionary<long, Notice> Contents = new Dictionary<long, Notice>();
			// Things the player has not been told about yet, oldest first.
			public List<Notice> Notices = new List<Notice>();

			// Records a completed location, and queues a notice the first time.
			public bool Complete(long locationId)
			{
				if (!Locations.Add(locationId)) return false;

				Notice notice;
				if (Contents.TryGetValue(locationId, out notice)) Notices.Add(notice);
				return true;
			}
		}

		// Supplied by the game side, so that the run is remembered inside each save.
		public static Func<string> ReadSaveRun;          // null if the save has none yet
		public static Action<string> WriteSaveRun;
		public static Func<long[]> ReadSaveLocations;       // locations made before it had a run
		public static Action<long> WriteSaveLocation;

		// The name of our game, as the APWorld declares it.
		private const string GameName = "Bastion";

		// The APWorld versions this build works with. Any with this major.minor version is compatible (e.g. 0.1.2, 0.1.3, 0.1.4 all match against "0.1").
		// Later, when connecting, a mismatched version will cause a connection to be refused.
		private const string ApWorldVersion = "0.1";

		private const int PingSeconds = 10, PingTimeoutSeconds = 5, ScoutTimeoutSeconds = 5;
		// Longer than the library's own limits, so those normally apply first.
		private const int AttemptSeconds = 12;

		private static readonly object Gate = new object();
		private static readonly Dictionary<string, Run> Runs = new Dictionary<string, Run>();
		private static readonly AutoResetEvent Wake = new AutoResetEvent(false);

		// Set by the connection thread. Both are only meaningful while connected.
		private static volatile ArchipelagoSession session;
		private static volatile string liveRun;

		// What the game thread is asking of the connection thread. Only touch these while holding Gate.
		private static Settings wanted;          // connect using these
		private static bool disconnectWanted;

		private static volatile ConnectionState state = ConnectionState.Disconnected;
		private static volatile string problem;

		// The Problem when a working connection drops, rather than an attempt failing.
		public const string ConnectionLost = "Connection lost.";

		private static string lastFailure, reportedMismatch;

		// ---- What the menus can ask. All are safe to call from the game thread, and return straight away. ----

		public static ConnectionState State
		{
			get { return state; }
		}

		// Why the last connection attempt failed or ended, or null if there is nothing to report.
		public static string Problem
		{
			get { return problem; }
		}

		// The seed and slot connected to, or null if not connected.
		public static string LiveRun
		{
			get { return liveRun; }
		}

		// True if the loaded save belongs to a different run from the one connected to.
		public static bool SaveIsForAnotherRun
		{
			get
			{
				string live = liveRun, run = SavedRun();
				return live != null && run != null && run != live;
			}
		}

		// What is at one of our locations in the current save's run, or null if we have never been told.
		public static Notice ContentsOf(long locationId)
		{
			string run = SavedRun() ?? liveRun;
			if (run == null) return null;
			lock (Gate)
			{
				Notice notice;
				return Load(run).Contents.TryGetValue(locationId, out notice) ? notice : null;
			}
		}

		// The oldest things still to be shown for the current save's run, up to "most". "run" says whose they are.
		public static Notice[] PendingNotices(int most, out string run)
		{
			run = SavedRun() ?? liveRun;
			if (run == null) return new Notice[0];
			lock (Gate) return Load(run).Notices.Take(most).ToArray();
		}

		// Call once the oldest has been shown, so that it is not shown again.
		public static void DismissNotice(string run)
		{
			lock (Gate)
			{
				Run record = Load(run);
				if (record.Notices.Count == 0) return;
				record.Notices.RemoveAt(0);
				Save(run, record);
			}
		}

		public static void Connect(Settings settings)
		{
			lock (Gate)
			{
				if (state != ConnectionState.Disconnected) return;
				wanted = settings.Copy();
				problem = null;
				state = ConnectionState.Connecting;
			}
			Wake.Set();
		}

		public static void Disconnect()
		{
			lock (Gate) disconnectWanted = true;
			Wake.Set();
		}

		// Initialization of the dedicated separate network thread. It waits until asked to connect.
		public static void Start()
		{
			var thread = new Thread(Work) { IsBackground = true, Name = "BastionAPClient" };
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
				if (record.Complete(locationId)) Save(run, record);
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
				foreach (long id in carried) record.Complete(id);
				Save(run, record);
			}
			Log.Write("This save now belongs to " + run);
			Wake.Set();
			return run;
		}

		// The connection thread: connects and disconnects when asked, and sends what the server is missing.
		private static void Work()
		{
			var sent = new HashSet<long>();   // sent on the present connection
			bool goalSent = false;
			DateTime nextPing = DateTime.MinValue;
			while (true)
			{
				try
				{
					Settings connectTo;
					bool disconnect;
					lock (Gate)
					{
						connectTo = wanted;
						disconnect = disconnectWanted;
						wanted = null;
						disconnectWanted = false;
					}

					if (disconnect && session != null)
					{
						// Send anything still waiting before closing.
						SendPendingLocations(session, liveRun, sent);
						Close();
						Log.Write("Disconnected.");
					}

					if (connectTo != null)
					{
						sent.Clear();
						goalSent = false;
						nextPing = DateTime.MinValue;
						TryConnect(connectTo);
					}

					ArchipelagoSession current = session;
					if (current != null)
					{
						bool lost = !current.Socket.Connected;
						if (!lost && DateTime.UtcNow >= nextPing)
						{
							nextPing = DateTime.UtcNow.AddSeconds(PingSeconds);
							lost = !Answers(current);
						}

						if (lost)
						{
							Close();
							Fail(ConnectionLost);
						}
						else
						{
							CopyItems(liveRun);
							SendPendingLocations(current, liveRun, sent);
							if (!goalSent) goalSent = SendGoal(current, liveRun);
						}
					}
					lastFailure = null;
				}
				catch (Exception ex)
				{
					// Logged once, as the same error could otherwise repeat every couple of seconds.
					if (ex.Message != lastFailure) Log.Write("Connection thread FAILED: " + ex);
					lastFailure = ex.Message;
					if (session == null && state == ConnectionState.Connecting)
						Fail("Could not connect: " + ex.Message);
				}

				// While connected, look around every couple of seconds. Otherwise sleep until asked for something.
				Wake.WaitOne(session == null ? Timeout.Infinite : 2000);
			}
		}

		private static void TryConnect(Settings settings)
		{
			int port;
			if (!int.TryParse(settings.Port, out port) || port < 1 || port > 65535)
			{
				Fail("The port must be a number from 1 to 65535.");
				return;
			}
			if (settings.Host.Length == 0 || settings.Slot.Length == 0)
			{
				Fail("Enter a host and a slot name first.");
				return;
			}

			string address = settings.Host + ":" + port + " as " + settings.Slot;
			Log.Write("Connecting to " + address + "...");

			Attempt attempt = Attempt.Start(settings, port);
			if (!attempt.Finished(AttemptSeconds))
			{
				Log.Write("Gave up waiting while " + attempt.Stage + ".");
				Fail("Could not connect to " + address + ": Connection timed out.");
				return;
			}
			if (attempt.Error is UriFormatException)
			{
				Fail("\"" + settings.Host + "\" is not a valid host name.");
				return;
			}
			if (attempt.Error != null)
			{
				Log.Write("Connection attempt FAILED: " + attempt.Error);
				Fail("Could not connect to " + address + ": " + attempt.Error.Message);
				return;
			}

			LoginResult result = attempt.Result;
			if (!result.Successful)
			{
				Fail("Could not connect to " + address + ": " + string.Join("; ", ((LoginFailure)result).Errors));
				return;
			}

			string mismatch = Mismatch(((LoginSuccessful)result).SlotData);
			if (mismatch != null)
			{
				attempt.Session.Socket.DisconnectAsync();
				Fail("Version mismatch: " + mismatch);
				return;
			}

			string run = Clean(attempt.Session.RoomState.Seed) + "_" + Clean(settings.Slot);
			// Before the game can complete anything, so that there is something to say about it.
			Scout(attempt.Session, run);
			session = attempt.Session;
			liveRun = run;
			state = ConnectionState.Connected;
			Log.Write("Connected to " + run);
		}

		// One try at connecting and logging in, on a thread of its own so that we can stop waiting for it. The library has
		// its own time limit, but on Windows an attempt has been seen to never come back, leaving the menus on "Connecting...".
		private sealed class Attempt
		{
			private readonly object gate = new object();
			private Thread thread;
			private bool abandoned;

			public ArchipelagoSession Session;
			public LoginResult Result;
			public Exception Error;
			public volatile string Stage = "starting";

			public static Attempt Start(Settings settings, int port)
			{
				var attempt = new Attempt();
				attempt.thread = new Thread(() => attempt.Run(settings, port)) { IsBackground = true, Name = "BastionAPConnect" };
				attempt.thread.Start();
				return attempt;
			}

			// False if it did not finish in time. After that, anything it goes on to connect is closed again.
			public bool Finished(int seconds)
			{
				if (thread.Join(TimeSpan.FromSeconds(seconds))) return true;
				lock (gate) abandoned = true;
				return false;
			}

			private void Run(Settings settings, int port)
			{
				try
				{
					Stage = "setting up the session";
					Session = ArchipelagoSessionFactory.CreateSession(settings.Host, port);

					Stage = "opening the connection and logging in";
					Result = Session.TryConnectAndLogin(GameName, settings.Slot, ItemsHandlingFlags.AllItems,
						password: settings.Password.Length == 0 ? null : settings.Password);

					bool unwanted;
					lock (gate) unwanted = abandoned || !Result.Successful;
					if (unwanted)
					{
						Stage = "closing the failed connection";
						Session.Socket.DisconnectAsync();
					}
				}
				catch (Exception ex)
				{
					Error = ex;
				}
			}
		}

		private static void Close()
		{
			ArchipelagoSession current = session;
			session = null;
			liveRun = null;
			state = ConnectionState.Disconnected;
			if (current != null) current.Socket.DisconnectAsync();
		}

		// Records why there is no connection, for the Connection screen and the log.
		private static void Fail(string why)
		{
			Log.Write(why);
			problem = why;
			state = ConnectionState.Disconnected;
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

			ItemInfo[] items = current.Items.AllItemsReceived.ToArray();
			int me = current.ConnectionInfo.Slot;
			lock (Gate)
			{
				Run record = Load(run);
				if (items.Length <= record.Items.Count) return;

				foreach (ItemInfo item in items.Skip(record.Items.Count))
				{
					// Our own item from our own location was announced when the location was completed.
					int sender = item.Player.Slot;
					if (sender == me && record.Contents.ContainsKey(item.LocationId) && record.Locations.Contains(item.LocationId))
						continue;

					// Slot 0 is the server itself: items made by /send, and starting inventory.
					string from = sender == 0 ? "Server" : sender == me ? null : item.Player.Alias ?? item.Player.Name;
					record.Notices.Add(new Notice(NoticeKind.Received, item.ItemDisplayName, item.Flags, from));
				}
				record.Items = items.Select(item => (long)item.ItemId).ToList();
				Save(run, record);
			}
		}

		// Asks the server what is at each of our locations. This does not create hints.
		private static void Scout(ArchipelagoSession current, string run)
		{
			try
			{
				long[] ids = current.Locations.AllLocations.ToArray();
				Task<Dictionary<long, ScoutedItemInfo>> scouting = current.Locations.ScoutLocationsAsync(false, ids);
				if (!scouting.Wait(TimeSpan.FromSeconds(ScoutTimeoutSeconds)))
				{
					Log.Write("The server did not say what is at our locations.");
					return;
				}

				int me = current.ConnectionInfo.Slot;
				lock (Gate)
				{
					Run record = Load(run);
					foreach (KeyValuePair<long, ScoutedItemInfo> found in scouting.Result)
					{
						ScoutedItemInfo item = found.Value;
						bool mine = item.Player.Slot == me;
						record.Contents[found.Key] = new Notice(mine ? NoticeKind.Found : NoticeKind.Sent,
							item.ItemDisplayName, item.Flags, mine ? null : item.Player.Alias ?? item.Player.Name);
					}
					Save(run, record);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Looking up our locations FAILED: " + ex);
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

		private static string FileFor(string run)
		{
			return Path.Combine(Paths.ModFolder, "BastionAP.saves", run + ".json");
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
					// Records from before there were notifications have neither of these.
					var contents = root["contents"] as JObject;
					if (contents != null)
						foreach (JProperty entry in contents.Properties())
							record.Contents[long.Parse(entry.Name)] = Notice.FromJson(entry.Value);
					var notices = root["notices"] as JArray;
					if (notices != null) record.Notices = notices.Select(Notice.FromJson).ToList();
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
					{ "notices", new JArray(record.Notices.Select(notice => notice.ToJson()).ToArray()) },
					{ "contents", new JObject(record.Contents.Select(entry => new JProperty(entry.Key.ToString(), entry.Value.ToJson())).ToArray()) },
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
	}
}
