namespace S1API.Internal.Products
{
    /// <summary>
    /// INTERNAL: Records where a custom-product registration came from, which decides how long it
    /// lives and whether its descriptor belongs in the save being written.
    /// </summary>
    internal enum CustomProductRegistrationScope
    {
        /// <summary>
        /// Registered by an installed mod through the builder API. Lives for the process and is
        /// written into every save.
        /// </summary>
        Process,

        /// <summary>
        /// Restored from the loaded save's descriptor file, or a mix generated while playing it.
        /// Written into that save and dropped when the game leaves it.
        /// </summary>
        Save,

        /// <summary>
        /// Received from or created through a host in a network session. Never written into a
        /// local save and dropped when the session ends.
        /// </summary>
        NetworkSession
    }
}
