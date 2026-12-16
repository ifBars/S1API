using System;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// Decides when and how a custom NPC's saved message conversation is restored.
    /// </summary>
    /// <remarks>
    /// Native <c>MSGConversation.Load</c> renders each saved message while restoring it. Messages built from
    /// <c>Arg.NPCDialogue</c> (for example the native supplier texts) resolve through the sender NPC's
    /// <c>DialogueHandler</c>, which native <c>NPC.Awake</c> assigns. On a save load, S1API's loader reaches a
    /// custom NPC before its network spawn runs <c>Awake</c>, so such a message throws, and every message after it,
    /// the active responses and the hidden flag are never restored.
    /// </remarks>
    internal static class NPCSavedConversationPolicy
    {
        internal enum RestoreSource
        {
            None,
            PreSpawnSnapshot,
            SavedConversation,
        }

        /// <summary>
        /// Returns whether a saved conversation has to wait for native <c>Awake</c> before it can be loaded.
        /// </summary>
        internal static bool MustWaitForNativeAwake(bool hasDialogueHandler) => !hasDialogueHandler;

        /// <summary>
        /// Chooses what <c>FinalizeNetworkSpawn</c> loads into the spawned NPC's conversation.
        /// </summary>
        /// <remarks>
        /// A deferred saved conversation is authoritative, like the native loader, which loads over whatever the
        /// conversation holds. Without one, the pre-spawn snapshot is only restored into an empty history.
        /// </remarks>
        internal static RestoreSource SelectRestoreSource(
            bool hasDeferredSavedConversation,
            bool hasPreSpawnSnapshot,
            int liveHistoryCount)
        {
            if (hasDeferredSavedConversation)
                return RestoreSource.SavedConversation;

            return hasPreSpawnSnapshot && liveHistoryCount == 0
                ? RestoreSource.PreSpawnSnapshot
                : RestoreSource.None;
        }

        /// <summary>
        /// Returns the saved history followed by messages that arrived after the save was read, so a deferred
        /// restore does not drop them. Native loading trims the result to its history limit.
        /// </summary>
        internal static T[] AppendLaterMessages<T>(T[]? saved, T[]? later)
        {
            saved ??= Array.Empty<T>();
            if (later == null || later.Length == 0)
                return saved;

            var merged = new T[saved.Length + later.Length];
            Array.Copy(saved, merged, saved.Length);
            Array.Copy(later, 0, merged, saved.Length, later.Length);
            return merged;
        }
    }
}
