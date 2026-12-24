#if IL2CPPMELON
using FishNetConnection = Il2CppFishNet.Connection;
using FishNetInstanceFinder = Il2CppFishNet.InstanceFinder;
using FishNetManaging = Il2CppFishNet.Managing;
using FishNetSerializing = Il2CppFishNet.Serializing;
using FishNetTransporting = Il2CppFishNet.Transporting;
using Il2CppInterop.Runtime;
using S1API.Internal.Products;
#elif MONOMELON
using FishNetConnection = FishNet.Connection;
using FishNetInstanceFinder = FishNet.InstanceFinder;
using FishNetManaging = FishNet.Managing;
using FishNetSerializing = FishNet.Serializing;
using FishNetTransporting = FishNet.Transporting;
#endif

using System;
using S1API.Entities;
using S1API.Networking;

namespace S1API.Internal.Networking
{
    /// <summary>
    /// INTERNAL: Carries <see cref="ModChannel"/> messages as a FishNet <see cref="ModChannelBroadcast"/>.
    /// </summary>
    /// <remarks>
    /// Clients send with <c>ClientManager.Broadcast</c>, which only the server's handler receives; FishNet never
    /// relays a client broadcast to other clients. The server sends with <c>ServerManager.Broadcast</c> per
    /// connection, which only client handlers receive. The sender on the server is the connection FishNet read the
    /// packet from. Peers without a handler for this broadcast skip the packet by its length.
    /// </remarks>
    internal static class ModChannelTransport
    {
        private const string Transport = "transport";

        private static readonly object Gate = new object();
        private static bool _serializersConfigured;
        private static int _registeredManagerId;
        private static bool _registered;
#if IL2CPPMELON
        private static Il2CppSystem.Action<FishNetConnection.NetworkConnection, ModChannelBroadcast>? _serverReceiver;
        private static Il2CppSystem.Action<ModChannelBroadcast>? _clientReceiver;
        private static Il2CppSystem.Action<FishNetSerializing.Writer, ModChannelBroadcast>? _writer;
        private static Il2CppSystem.Func<FishNetSerializing.Reader, ModChannelBroadcast>? _reader;
#endif

        private static bool IsServer
        {
            get
            {
                try
                {
                    return FishNetInstanceFinder.IsServer;
                }
                catch (Exception ex)
                {
                    ModChannel.WarnOnce(Transport, "role.server", $"Network role could not be read; treated as client. {ex.Message}");
                    return false;
                }
            }
        }

        private static bool IsClient
        {
            get
            {
                try
                {
                    return FishNetInstanceFinder.IsClient;
                }
                catch (Exception ex)
                {
                    ModChannel.WarnOnce(Transport, "role.client", $"Network role could not be read; treated as no client. {ex.Message}");
                    return false;
                }
            }
        }

        /// <summary>
        /// Registers the broadcast handlers on the current NetworkManager, once per NetworkManager instance.
        /// Called when a save starts or a client joins (<c>LoadManager.StartGame</c>, <c>LoadAsClient</c> and
        /// <c>onPreLoad</c>, which S1DedicatedServers raises on both sides), and before every send.
        /// </summary>
        /// <param name="trigger">Names the caller in the warning when no NetworkManager exists yet.</param>
        internal static void RegisterForSession(string trigger)
        {
            try
            {
                FishNetManaging.NetworkManager? manager = FishNetInstanceFinder.NetworkManager;
                if (manager == null)
                {
                    ModChannel.WarnOnce(Transport, "register.no-manager." + trigger,
                        $"ModChannel handlers not registered at {trigger}: no FishNet NetworkManager. Incoming messages are dropped until a later load or send registers them.");
                    return;
                }

                EnsureRegistered(manager);
            }
            catch (Exception ex)
            {
                ModChannel.FailOnce(Transport, "register.failed." + trigger, $"ModChannel handlers could not be registered at {trigger}. {ex}");
            }
        }

        internal static void SendToServer(ModChannel channel, string payload)
        {
            if (IsServer)
            {
                channel.DeliverToServer(Player.Local, payload);
                return;
            }

            FishNetManaging.NetworkManager? manager = FishNetInstanceFinder.NetworkManager;
            if (manager == null || !manager.ClientManager.Started)
            {
                ModChannel.WarnOnce(channel.Id, "SendToServer.not-connected",
                    $"Channel '{channel.Id}': SendToServer needs a running session; the message is dropped.");
                return;
            }

            // The server handler requires authentication, and FishNet kicks a client that sends it a broadcast
            // before the server has authenticated it.
            FishNetConnection.NetworkConnection? connection = manager.ClientManager.Connection;
            if (connection == null || !connection.Authenticated)
            {
                ModChannel.WarnOnce(channel.Id, "SendToServer.not-authenticated",
                    $"Channel '{channel.Id}': SendToServer was called before this client finished joining; the message is dropped. Send once the session has loaded.");
                return;
            }

            if (!EnsureRegistered(manager))
                return;

            try
            {
#if IL2CPPMELON
                ModChannelIl2CppWire.PrepareOutgoing(channel.Id, payload);
                bool unsent;
                try
                {
                    manager.ClientManager.Broadcast(new ModChannelBroadcast(), FishNetTransporting.Channel.Reliable);
                }
                finally
                {
                    unsent = ModChannelIl2CppWire.DiscardOutgoing();
                }

                if (unsent)
                    throw new InvalidOperationException("FishNet did not serialize the message.");
#else
                manager.ClientManager.Broadcast(
                    new ModChannelBroadcast { ChannelId = channel.Id, Payload = payload },
                    FishNetTransporting.Channel.Reliable);
#endif
                ModChannel.Debug($"Channel '{channel.Id}': sent {payload.Length} characters to the server.");
            }
            catch (Exception ex)
            {
                ModChannel.FailOnce(channel.Id, "SendToServer.failed", $"Channel '{channel.Id}': SendToServer failed. {ex}");
            }
        }

        internal static void SendToClients(ModChannel channel, string payload)
        {
            if (!IsServer)
            {
                ModChannel.WarnOnce(channel.Id, "SendToClients.not-server",
                    $"Channel '{channel.Id}': SendToClients is server only; the message is dropped.");
                return;
            }

            if (IsClient)
                channel.DeliverToClient(payload);

            FishNetManaging.NetworkManager? manager = FishNetInstanceFinder.NetworkManager;
            if (manager == null || !EnsureRegistered(manager))
                return;

            int sent = 0;
            int joining = 0;
            foreach (var pair in manager.ServerManager.Clients)
            {
                FishNetConnection.NetworkConnection connection = pair.Value;
                if (connection == null || connection.IsLocalClient)
                    continue;

                if (!connection.Authenticated)
                {
                    joining++;
                    continue;
                }

                if (SendToConnection(manager, connection, channel, payload, "SendToClients"))
                    sent++;
            }

            ModChannel.Debug($"Channel '{channel.Id}': sent {payload.Length} characters to {sent} remote clients; {joining} still joining.");
        }

        internal static void SendTo(ModChannel channel, Player player, string payload)
        {
            if (!IsServer)
            {
                ModChannel.WarnOnce(channel.Id, "SendTo.not-server",
                    $"Channel '{channel.Id}': SendTo is server only; the message is dropped.");
                return;
            }

            if (player.IsLocal)
            {
                channel.DeliverToClient(payload);
                return;
            }

            FishNetConnection.NetworkConnection? connection = player.S1Player != null ? player.S1Player.Owner : null;
            if (connection == null || !connection.IsActive || !connection.Authenticated)
            {
                ModChannel.WarnOnce(channel.Id, "SendTo.no-connection",
                    $"Channel '{channel.Id}': player '{player.Name}' has no active, authenticated connection; the message is dropped.");
                return;
            }

            FishNetManaging.NetworkManager? manager = FishNetInstanceFinder.NetworkManager;
            if (manager == null || !EnsureRegistered(manager))
                return;

            if (SendToConnection(manager, connection, channel, payload, "SendTo"))
                ModChannel.Debug($"Channel '{channel.Id}': sent {payload.Length} characters to '{player.Name}'.");
        }

        private static bool SendToConnection(
            FishNetManaging.NetworkManager manager,
            FishNetConnection.NetworkConnection connection,
            ModChannel channel,
            string payload,
            string operation)
        {
            try
            {
#if IL2CPPMELON
                ModChannelIl2CppWire.PrepareOutgoing(channel.Id, payload);
                bool unsent;
                try
                {
                    CustomProductManifestRuntime.BroadcastToConnection(manager.ServerManager, connection, new ModChannelBroadcast());
                }
                finally
                {
                    unsent = ModChannelIl2CppWire.DiscardOutgoing();
                }

                if (unsent)
                    throw new InvalidOperationException("FishNet did not serialize the message.");
#else
                manager.ServerManager.Broadcast(
                    connection,
                    new ModChannelBroadcast { ChannelId = channel.Id, Payload = payload },
                    requireAuthenticated: true,
                    channel: FishNetTransporting.Channel.Reliable);
#endif
                return true;
            }
            catch (Exception ex)
            {
                ModChannel.FailOnce(channel.Id, operation + ".failed",
                    $"Channel '{channel.Id}': {operation} to client {connection.ClientId} failed. {ex}");
                return false;
            }
        }

        private static bool EnsureRegistered(FishNetManaging.NetworkManager manager)
        {
            try
            {
                ConfigureSerializers();
                int managerId = manager.GetInstanceID();
                lock (Gate)
                {
                    if (_registered && _registeredManagerId == managerId)
                        return true;

#if IL2CPPMELON
                    _serverReceiver ??= DelegateSupport.ConvertDelegate<
                        Il2CppSystem.Action<FishNetConnection.NetworkConnection, ModChannelBroadcast>>(
                        new Action<FishNetConnection.NetworkConnection, ModChannelBroadcast>(ReceiveOnServer));
                    _clientReceiver ??= DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ModChannelBroadcast>>(
                        new Action<ModChannelBroadcast>(ReceiveOnClient));
                    manager.ServerManager.RegisterBroadcast<ModChannelBroadcast>(_serverReceiver, requireAuthentication: true);
                    manager.ClientManager.RegisterBroadcast<ModChannelBroadcast>(_clientReceiver);
#else
                    manager.ServerManager.RegisterBroadcast<ModChannelBroadcast>(ReceiveOnServer, requireAuthentication: true);
                    manager.ClientManager.RegisterBroadcast<ModChannelBroadcast>(ReceiveOnClient);
#endif
                    _registeredManagerId = managerId;
                    _registered = true;
                }

                ModChannel.Debug("ModChannel broadcast handlers registered on the NetworkManager.");
                return true;
            }
            catch (Exception ex)
            {
                ModChannel.FailOnce(Transport, "register.failed",
                    $"ModChannel broadcast handlers could not be registered; messages are neither sent nor received. {ex}");
                return false;
            }
        }

        private static void ConfigureSerializers()
        {
            lock (Gate)
            {
                if (_serializersConfigured)
                    return;

#if IL2CPPMELON
                _writer ??= DelegateSupport.ConvertDelegate<
                    Il2CppSystem.Action<FishNetSerializing.Writer, ModChannelBroadcast>>(
                    new Action<FishNetSerializing.Writer, ModChannelBroadcast>(Write));
                _reader ??= DelegateSupport.ConvertDelegate<
                    Il2CppSystem.Func<FishNetSerializing.Reader, ModChannelBroadcast>>(
                    new Func<FishNetSerializing.Reader, ModChannelBroadcast>(Read));
                FishNetSerializing.GenericWriter<ModChannelBroadcast>.Write = _writer;
                FishNetSerializing.GenericReader<ModChannelBroadcast>.Read = _reader;
#else
                FishNetSerializing.GenericWriter<ModChannelBroadcast>.Write = Write;
                FishNetSerializing.GenericReader<ModChannelBroadcast>.Read = Read;
#endif
                _serializersConfigured = true;
            }
        }

        private static void ReceiveOnServer(FishNetConnection.NetworkConnection connection, ModChannelBroadcast message)
        {
            try
            {
#if IL2CPPMELON
                (string ChannelId, string Payload)? incoming = ModChannelIl2CppWire.TakeIncoming();
                if (!incoming.HasValue)
                {
                    ModChannel.WarnOnce(Transport, "receive.server.no-wire", "A ModChannel message reached the server without its content; it is dropped.");
                    return;
                }

                string channelId = incoming.Value.ChannelId;
                string payload = incoming.Value.Payload;
#else
                string channelId = message.ChannelId;
                string payload = message.Payload;
#endif
                string label = connection != null ? $"client {connection.ClientId}" : "an unknown connection";
                ModChannel.ReceiveFromClient(channelId, payload, PlayerOf(connection), label);
            }
            catch (Exception ex)
            {
                ModChannel.FailOnce(Transport, "receive.server.failed", $"A ModChannel message on the server could not be handled. {ex}");
            }
        }

        private static void ReceiveOnClient(ModChannelBroadcast message)
        {
            try
            {
#if IL2CPPMELON
                (string ChannelId, string Payload)? incoming = ModChannelIl2CppWire.TakeIncoming();
                if (!incoming.HasValue)
                {
                    ModChannel.WarnOnce(Transport, "receive.client.no-wire", "A ModChannel message reached the client without its content; it is dropped.");
                    return;
                }

                string channelId = incoming.Value.ChannelId;
                string payload = incoming.Value.Payload;
#else
                string channelId = message.ChannelId;
                string payload = message.Payload;
#endif
                ModChannel.ReceiveFromServer(channelId, payload);
            }
            catch (Exception ex)
            {
                ModChannel.FailOnce(Transport, "receive.client.failed", $"A ModChannel message on the client could not be handled. {ex}");
            }
        }

        private static void Write(FishNetSerializing.Writer writer, ModChannelBroadcast value)
        {
#if IL2CPPMELON
            (string channelId, string payload) = ModChannelIl2CppWire.TakeOutgoing();
#else
            string channelId = value.ChannelId;
            string payload = value.Payload;
#endif
            writer.WriteString(channelId);
            writer.WriteString(payload);
        }

        private static ModChannelBroadcast Read(FishNetSerializing.Reader reader)
        {
            string channelId = reader.ReadString() ?? string.Empty;
            string payload = reader.ReadString() ?? string.Empty;
#if IL2CPPMELON
            ModChannelIl2CppWire.SetIncoming(channelId, payload);
            return new ModChannelBroadcast();
#else
            return new ModChannelBroadcast { ChannelId = channelId, Payload = payload };
#endif
        }

        private static Player? PlayerOf(FishNetConnection.NetworkConnection? connection)
        {
            if (connection == null)
                return null;

            int clientId = connection.ClientId;
            foreach (Player player in Player.All.ToArray())
            {
                FishNetConnection.NetworkConnection? owner = player.S1Player != null ? player.S1Player.Owner : null;
                if (owner != null && owner.ClientId == clientId)
                    return player;
            }

            return null;
        }
    }
}
