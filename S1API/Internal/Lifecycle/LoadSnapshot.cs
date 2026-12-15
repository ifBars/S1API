namespace S1API.Internal.Lifecycle
{
    /// <summary>
    /// The parts of the load state that decide whether a deferred load may still start. Captured when the load is
    /// deferred and again when it resumes.
    /// </summary>
    internal readonly struct LoadSnapshot
    {
        internal LoadSnapshot(bool isLoading, bool isGameLoaded, bool inMenuScene, bool isLobbyClient)
        {
            IsLoading = isLoading;
            IsGameLoaded = isGameLoaded;
            InMenuScene = inMenuScene;
            IsLobbyClient = isLobbyClient;
        }

        /// <summary><c>LoadManager.IsLoading</c>.</summary>
        internal bool IsLoading { get; }

        /// <summary><c>LoadManager.IsGameLoaded</c>.</summary>
        internal bool IsGameLoaded { get; }

        /// <summary>The active scene is the main menu.</summary>
        internal bool InMenuScene { get; }

        /// <summary>The player is in a lobby that someone else hosts.</summary>
        internal bool IsLobbyClient { get; }

        /// <summary>
        /// Returns why a load deferred in state <paramref name="deferred"/> must not start in state
        /// <paramref name="now"/>, or null when it may. Only changes count: vanilla itself starts a client load while
        /// a game is loaded (it exits to the menu first) and while the exit to the menu is still running.
        /// </summary>
        /// <param name="deferred">State when the load was deferred.</param>
        /// <param name="now">State when the load resumes.</param>
        /// <param name="hostOnly">True for a load that hosts a save; it never starts for a lobby client.</param>
        internal static string? StaleReason(LoadSnapshot deferred, LoadSnapshot now, bool hostOnly)
        {
            if (now.IsLoading && !deferred.IsLoading)
                return "another load started meanwhile";
            if (now.IsGameLoaded && !deferred.IsGameLoaded)
                return "a game was loaded meanwhile";
            if (deferred.InMenuScene && !now.InMenuScene)
                return "the main menu was left meanwhile";
            if (hostOnly && now.IsLobbyClient)
                return "the player is a lobby client now";
            if (deferred.IsLobbyClient && !now.IsLobbyClient)
                return "the player left the lobby meanwhile";
            return null;
        }
    }
}
