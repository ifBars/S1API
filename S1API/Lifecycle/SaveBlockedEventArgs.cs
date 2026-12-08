namespace S1API.Lifecycle
{
    /// <summary>
    /// Event arguments for <see cref="GameLifecycle.OnSaveBlocked"/>.
    /// </summary>
    public class SaveBlockedEventArgs
    {
        /// <summary>
        /// The owner name the blocking veto was registered with, usually the mod name.
        /// </summary>
        public string Owner { get; }

        /// <summary>
        /// The reason the veto returned.
        /// </summary>
        public string Reason { get; }

        /// <summary>
        /// INTERNAL: Constructor used by S1API patches.
        /// </summary>
        internal SaveBlockedEventArgs(string owner, string reason)
        {
            Owner = owner;
            Reason = reason;
        }
    }
}
