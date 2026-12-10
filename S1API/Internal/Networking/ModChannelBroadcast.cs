#if IL2CPPMELON
using FishNetBroadcast = Il2CppFishNet.Broadcast;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.Injection;
using MelonLoader;
#elif MONOMELON
using FishNetBroadcast = FishNet.Broadcast;
#endif

using System;

namespace S1API.Internal.Networking
{
#if IL2CPPMELON
    /// <summary>
    /// INTERNAL: FishNet broadcast that carries one <c>ModChannel</c> message. The injected IL2CPP type has no
    /// fields; channel id and payload pass through <see cref="ModChannelIl2CppWire"/> while FishNet serializes it.
    /// </summary>
    [RegisterTypeInIl2Cpp]
    [Il2CppImplements(typeof(FishNetBroadcast.IBroadcast))]
    internal sealed class ModChannelBroadcast : Il2CppSystem.Object
    {
        public ModChannelBroadcast(IntPtr pointer)
            : base(pointer)
        {
        }

        public ModChannelBroadcast()
            : base(ClassInjector.DerivedConstructorPointer<ModChannelBroadcast>())
        {
            ClassInjector.DerivedConstructorBody(this);
        }
    }

    /// <summary>
    /// INTERNAL: Hands channel id and payload between the send call, the FishNet writer and reader, and the receive
    /// handler. FishNet writes and reads a broadcast synchronously inside <c>Broadcast</c> and the packet parser, so
    /// one slot per direction is enough.
    /// </summary>
    internal static class ModChannelIl2CppWire
    {
        private static readonly object Sync = new object();
        private static (string ChannelId, string Payload)? _outgoing;
        private static (string ChannelId, string Payload)? _incoming;

        internal static void PrepareOutgoing(string channelId, string payload)
        {
            lock (Sync)
            {
                if (_outgoing.HasValue)
                    throw new InvalidOperationException("IL2CPP ModChannel outgoing message overlapped another message.");
                _outgoing = (channelId, payload);
            }
        }

        internal static (string ChannelId, string Payload) TakeOutgoing()
        {
            lock (Sync)
            {
                (string, string) value = _outgoing
                    ?? throw new InvalidOperationException("IL2CPP ModChannel outgoing message was not prepared.");
                _outgoing = null;
                return value;
            }
        }

        /// <summary>
        /// Clears the outgoing slot. Returns true when it still held a message, which means FishNet never wrote it.
        /// </summary>
        internal static bool DiscardOutgoing()
        {
            lock (Sync)
            {
                bool unsent = _outgoing.HasValue;
                _outgoing = null;
                return unsent;
            }
        }

        internal static void SetIncoming(string channelId, string payload)
        {
            lock (Sync)
                _incoming = (channelId, payload);
        }

        internal static (string ChannelId, string Payload)? TakeIncoming()
        {
            lock (Sync)
            {
                (string, string)? value = _incoming;
                _incoming = null;
                return value;
            }
        }
    }
#else
    /// <summary>
    /// INTERNAL: FishNet broadcast that carries one <c>ModChannel</c> message.
    /// </summary>
    internal struct ModChannelBroadcast : FishNetBroadcast.IBroadcast
    {
        internal string ChannelId { get; set; }

        internal string Payload { get; set; }
    }
#endif
}
