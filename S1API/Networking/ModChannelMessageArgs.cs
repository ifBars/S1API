using S1API.Entities;

namespace S1API.Networking
{
    /// <summary>
    /// One message received on a <see cref="ModChannel"/>, as passed to <see cref="ModChannel.OnServerReceive"/>
    /// and <see cref="ModChannel.OnClientReceive"/>.
    /// </summary>
    public sealed class ModChannelMessageArgs
    {
        internal ModChannelMessageArgs(ModChannel channel, string payload, Player? sender)
        {
            Channel = channel;
            Payload = payload;
            Sender = sender;
        }

        /// <summary>The channel the message arrived on.</summary>
        public ModChannel Channel { get; }

        /// <summary>The message text. Never null; a null payload is sent as an empty string.</summary>
        public string Payload { get; }

        /// <summary>
        /// In <see cref="ModChannel.OnServerReceive"/>, the player who sent the message, taken from the network
        /// connection it arrived on, or null when that connection has no player yet. In
        /// <see cref="ModChannel.OnClientReceive"/> it is always null, because only the server sends to clients.
        /// </summary>
        public Player? Sender { get; }
    }
}
