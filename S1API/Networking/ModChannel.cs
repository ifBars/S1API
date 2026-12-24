using System;
using System.Collections.Generic;
using System.Reflection;
using S1API.Entities;
using S1API.Internal.Networking;
using S1API.Lifecycle;
using S1API.Logging;

namespace S1API.Networking
{
    /// <summary>
    /// A named co-op message channel. Clients send to the server, the server sends to every client or to one player.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Messages are strings. Serialize your own data into the payload, for example as JSON or as fields joined by a
    /// separator. Use a channel id that names your mod, such as <c>"author.modname"</c>, so channels of different
    /// mods never meet. Messages travel as a FishNet broadcast on the reliable channel, in the order they were sent.
    /// </para>
    /// <para>
    /// There is no queue and no retry. A message is dropped when the receiving side has not loaded into the session
    /// yet, has not called <see cref="Get"/> for this channel, has no handler subscribed, or runs an S1API version
    /// without <see cref="ModChannel"/>. A client that has not finished joining cannot send yet either. Mods that
    /// talk right after a join need their own ready handshake: the client sends a hello with
    /// <see cref="SendToServer"/> once it is loaded (for example from <see cref="GameLifecycle.OnLoadComplete"/>),
    /// and the server answers that player with <see cref="SendTo"/>.
    /// </para>
    /// <para>
    /// The <see cref="ModChannelMessageArgs.Sender"/> of <see cref="OnServerReceive"/> comes from the network
    /// connection the message arrived on, never from the payload. <see cref="OnClientReceive"/> only fires for messages the server sent; clients cannot send
    /// to each other.
    /// </para>
    /// <para>
    /// On the host, <see cref="SendToServer"/> is handled locally and <see cref="SendToClients"/> also reaches the
    /// host's own <see cref="OnClientReceive"/>. In single player every send is handled locally.
    /// </para>
    /// <para>
    /// Each handler runs in its own try/catch. A handler that throws is logged with the channel and its mod; the
    /// other handlers still run.
    /// </para>
    /// </remarks>
    public sealed class ModChannel
    {
        /// <summary>
        /// The longest payload a send accepts and a receive delivers, counted in UTF-16 characters
        /// (<see cref="string.Length"/>), not bytes. On the wire a character takes one to three bytes of UTF-8.
        /// Longer payloads are dropped with a log line.
        /// </summary>
        public static readonly int MaxPayloadChars = 60000;

        /// <summary>
        /// The longest channel id <see cref="Get"/> accepts, counted in UTF-16 characters (<see cref="string.Length"/>).
        /// Messages that arrive with a longer id are dropped.
        /// </summary>
        public static readonly int MaxChannelIdChars = 128;

        private const string ConditionSeparator = "\n";
        private const string UnknownChannelCondition = "receive.unknown-channel";

        // A peer can send any number of distinct unknown channel ids. Only the first few get their own warning, so
        // a misbehaving peer cannot grow Reported or flood the log.
        private const int MaxUnknownChannelReports = 8;

        private static readonly Log Logger = new Log("ModChannel");
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, ModChannel> Channels = new Dictionary<string, ModChannel>(StringComparer.Ordinal);
        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);
        private static int _unknownChannelReports;
        private static bool _lifecycleHooked;

        private ModChannel(string id)
        {
            Id = id;
        }

        /// <summary>
        /// The channel id passed to <see cref="Get"/>.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Raised on the server when a client (or the host itself) sent a message with <see cref="SendToServer"/>.
        /// <see cref="ModChannelMessageArgs.Sender"/> is the sending player, taken from the connection the message
        /// arrived on, or null when that connection has no player yet.
        /// </summary>
        public event Action<ModChannelMessageArgs>? OnServerReceive;

        /// <summary>
        /// Raised on a client (the host included) when the server sent a message with <see cref="SendToClients"/>
        /// or <see cref="SendTo"/>. <see cref="ModChannelMessageArgs.Sender"/> is always null here.
        /// </summary>
        public event Action<ModChannelMessageArgs>? OnClientReceive;

        /// <summary>
        /// Returns the channel with this id, created on first use. Every call with the same id returns the same channel.
        /// </summary>
        /// <remarks>
        /// Call it when the mod starts, before a session is joined, so messages that arrive early find the channel.
        /// </remarks>
        /// <param name="id">
        /// A non-empty id of at most <see cref="MaxChannelIdChars"/> characters, for example <c>"author.modname"</c>.
        /// Ids are compared case-sensitively.
        /// </param>
        /// <exception cref="ArgumentException">The id is null, empty or longer than <see cref="MaxChannelIdChars"/>.</exception>
        public static ModChannel Get(string id)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentException("A channel id must not be empty.", nameof(id));
            if (id.Length > MaxChannelIdChars)
                throw new ArgumentException($"A channel id must not be longer than {MaxChannelIdChars} characters.", nameof(id));

            ModChannel? channel;
            lock (Gate)
            {
                if (!Channels.TryGetValue(id, out channel))
                {
                    channel = new ModChannel(id);
                    Channels[id] = channel;
                }
            }

            EnsureLifecycleHook();
            return channel;
        }

        /// <summary>
        /// Sends a message to the server. On the host it is handled right away, with the host as sender.
        /// </summary>
        /// <remarks>
        /// Dropped with a warning when this client is not connected to a session. The server drops it when it has
        /// not registered this channel; see the class remarks for the ready handshake.
        /// </remarks>
        /// <param name="payload">The message; null is sent as an empty string.</param>
        public void SendToServer(string payload)
        {
            if (TryPayload(payload, "SendToServer", out string text))
                ModChannelTransport.SendToServer(this, text);
        }

        /// <summary>
        /// Server only: sends a message to every client, the host's own client included.
        /// </summary>
        /// <remarks>
        /// Clients that are still joining or have not registered this channel drop it; see the class remarks.
        /// </remarks>
        /// <param name="payload">The message; null is sent as an empty string.</param>
        public void SendToClients(string payload)
        {
            if (TryPayload(payload, "SendToClients", out string text))
                ModChannelTransport.SendToClients(this, text);
        }

        /// <summary>
        /// Server only: sends a message to one player's client.
        /// </summary>
        /// <remarks>
        /// A client that is still joining or has not registered this channel drops it; see the class remarks.
        /// </remarks>
        /// <param name="player">The receiving player.</param>
        /// <param name="payload">The message; null is sent as an empty string.</param>
        public void SendTo(Player player, string payload)
        {
            if (player == null)
            {
                FailOnce(Id, "SendTo.no-player", $"Channel '{Id}': SendTo needs a player; the message is dropped.");
                return;
            }

            if (TryPayload(payload, "SendTo", out string text))
                ModChannelTransport.SendTo(this, player, text);
        }

        internal bool TryPayload(string? payload, string operation, out string text)
        {
            text = payload ?? string.Empty;
            if (text.Length <= MaxPayloadChars)
                return true;

            FailOnce(Id, operation + ".too-long",
                $"Channel '{Id}': {operation} payload has {text.Length} characters, more than {MaxPayloadChars}; the message is dropped.");
            return false;
        }

        /// <summary>
        /// Routes a message that arrived at the server. <paramref name="sender"/> is resolved from the network
        /// connection by the transport; <paramref name="senderLabel"/> names that connection in log lines.
        /// </summary>
        internal static void ReceiveFromClient(string? channelId, string? payload, Player? sender, string senderLabel)
        {
            if (!TryAccept(channelId, payload, "from " + senderLabel, out ModChannel? channel, out string text))
                return;

            if (sender == null)
                WarnOnce(channel!.Id, "receive.no-sender",
                    $"Channel '{channel.Id}': a message from {senderLabel} has no player yet; it is delivered with a null sender.");

            Debug($"Channel '{channel!.Id}': {text.Length} characters from '{sender?.Name ?? senderLabel}'.");
            channel.DeliverToServer(sender, text);
        }

        /// <summary>
        /// Routes a message that arrived at a client from the server.
        /// </summary>
        internal static void ReceiveFromServer(string? channelId, string? payload)
        {
            if (!TryAccept(channelId, payload, "from the server", out ModChannel? channel, out string text))
                return;

            Debug($"Channel '{channel!.Id}': {text.Length} characters from the server.");
            channel.DeliverToClient(text);
        }

        internal static bool TryFind(string id, out ModChannel? channel)
        {
            bool first = false;
            bool limitReached = false;
            lock (Gate)
            {
                if (Channels.TryGetValue(id, out channel))
                    return true;

                string key = id + ConditionSeparator + UnknownChannelCondition;
                if (Reported.Contains(key))
                {
                    // Already warned for this id; the repeat goes to debug.
                }
                else if (_unknownChannelReports < MaxUnknownChannelReports)
                {
                    Reported.Add(key);
                    _unknownChannelReports++;
                    first = true;
                }
                else
                {
                    limitReached = Reported.Add(ConditionSeparator + UnknownChannelCondition + ".limit");
                }
            }

            string message = $"Channel '{id}' received a message, but no mod here uses it. Is a mod missing on this side?";
            if (first)
                Warn(message + " Repeats on this channel are logged at debug level only.");
            else if (limitReached)
                Warn($"More than {MaxUnknownChannelReports} unknown channel ids received this session; further unknown ids are logged at debug level only.");
            else
                Debug(message);
            return false;
        }

        internal void DeliverToServer(Player? sender, string payload)
        {
            Action<ModChannelMessageArgs>? handlers = OnServerReceive;
            if (handlers == null)
            {
                DebugOnce(Id, "deliver.no-server-handler",
                    $"Channel '{Id}' got a message for the server, but nothing handles OnServerReceive here.");
                return;
            }

            var args = new ModChannelMessageArgs(this, payload, sender);
            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<ModChannelMessageArgs>)handler)(args);
                }
                catch (Exception ex)
                {
                    Fail($"Channel '{Id}': OnServerReceive handler of {OwnerOf(handler)} threw. {ex}");
                }
            }
        }

        internal void DeliverToClient(string payload)
        {
            Action<ModChannelMessageArgs>? handlers = OnClientReceive;
            if (handlers == null)
            {
                DebugOnce(Id, "deliver.no-client-handler",
                    $"Channel '{Id}' got a message for the client, but nothing handles OnClientReceive here.");
                return;
            }

            var args = new ModChannelMessageArgs(this, payload, null);
            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<ModChannelMessageArgs>)handler)(args);
                }
                catch (Exception ex)
                {
                    Fail($"Channel '{Id}': OnClientReceive handler of {OwnerOf(handler)} threw. {ex}");
                }
            }
        }

        /// <summary>
        /// INTERNAL: Removes every channel and every once-only report. Only for tests.
        /// </summary>
        internal static void ResetForTesting()
        {
            lock (Gate)
                Channels.Clear();
            ClearReports();
        }

        /// <summary>
        /// Forgets every once-only report, so each session warns again. Channels and their handlers stay, since
        /// mods register them once at startup.
        /// </summary>
        internal static void ClearReports()
        {
            lock (Gate)
            {
                Reported.Clear();
                _unknownChannelReports = 0;
            }
        }

        /// <summary>
        /// INTERNAL: Receives log lines instead of MelonLoader while set. Only for tests, which run without MelonLoader.
        /// </summary>
        internal static Action<string>? LogSinkForTesting { get; set; }

        /// <summary>
        /// Logs a warning the first time a channel hits <paramref name="condition"/>; later hits go to debug.
        /// </summary>
        internal static void WarnOnce(string channelId, string condition, string message)
        {
            if (FirstReport(channelId, condition))
                Warn(message + " Repeats are logged at debug level only.");
            else
                Debug(message);
        }

        /// <summary>
        /// Logs an error the first time a channel hits <paramref name="condition"/>; later hits go to debug.
        /// </summary>
        internal static void FailOnce(string channelId, string condition, string message)
        {
            if (FirstReport(channelId, condition))
                Fail(message + " Repeats are logged at debug level only.");
            else
                Debug(message);
        }

        internal static void DebugOnce(string channelId, string condition, string message)
        {
            if (FirstReport(channelId, condition))
                Debug(message);
        }

        internal static void Debug(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("debug: " + message);
            else
                Logger.Debug(message);
        }

        internal static void Warn(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("warn: " + message);
            else
                Logger.Warning(message);
        }

        internal static void Fail(string message)
        {
            if (LogSinkForTesting != null)
                LogSinkForTesting("error: " + message);
            else
                Logger.Error(message);
        }

        private static bool TryAccept(string? channelId, string? payload, string origin, out ModChannel? channel, out string text)
        {
            channel = null;
            text = payload ?? string.Empty;
            if (string.IsNullOrEmpty(channelId))
            {
                WarnOnce(string.Empty, "receive.empty-id", $"A ModChannel message {origin} has no channel id; it is dropped.");
                return false;
            }

            // The id comes from the peer, so it is checked before it is logged or used as a report key.
            if (channelId!.Length > MaxChannelIdChars)
            {
                WarnOnce(string.Empty, "receive.id-too-long",
                    $"A ModChannel message {origin} has a channel id of {channelId.Length} characters, more than {MaxChannelIdChars}; it is dropped.");
                return false;
            }

            if (!TryFind(channelId, out channel) || channel == null)
                return false;

            if (text.Length > MaxPayloadChars)
            {
                WarnOnce(channel.Id, "receive.too-long",
                    $"Channel '{channel.Id}': a message {origin} has {text.Length} characters, more than {MaxPayloadChars}; it is dropped.");
                return false;
            }

            return true;
        }

        private static void EnsureLifecycleHook()
        {
            lock (Gate)
            {
                if (_lifecycleHooked)
                    return;
                _lifecycleHooked = true;
            }

            // S1DedicatedServers never calls LoadManager.StartGame or LoadAsClient, but raises onPreLoad on both
            // sides, so registration and the report reset also run here.
            GameLifecycle.OnPreLoad += OnPreLoad;
        }

        private static void OnPreLoad()
        {
            ClearReports();
            ModChannelTransport.RegisterForSession("OnPreLoad");
        }

        private static bool FirstReport(string channelId, string condition)
        {
            lock (Gate)
                return Reported.Add(channelId + ConditionSeparator + condition);
        }

        private static string OwnerOf(Delegate handler)
        {
            Assembly? assembly = handler.Method?.DeclaringType?.Assembly;
            return assembly?.GetName().Name ?? "unknown mod";
        }
    }
}
