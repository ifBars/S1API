using System;
using System.Collections.Generic;
using S1API.Entities;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: Builds the wrapper of a base-game NPC that has none yet, for the <c>OnAny*</c> NPC events, and
    /// remembers the ids that cannot be wrapped so a later hit does not try again.
    /// </summary>
    /// <remarks>
    /// Callers use it only when an <c>OnAny*</c> handler exists; without one no subscriber can see the NPC, so no
    /// wrapper is built as a side effect of combat. An id without a built-in wrapper type (for example
    /// <c>krystal_bird</c>) never gains one, so the cache is not cleared on scene changes.
    /// </remarks>
    internal static class NpcWrapperFallback
    {
        private static readonly HashSet<string> Unwrappable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the wrapper <paramref name="create"/> builds for <paramref name="npcId"/>, or null when the id is
        /// empty, failed before, or cannot be wrapped now. A failure is remembered and logged once at debug level.
        /// </summary>
        internal static NPC? Resolve(string? npcId, Func<string, NPC?> create)
        {
            if (string.IsNullOrEmpty(npcId))
            {
                EntityEventInvoker.Debug("An NPC without an id raised an event; no wrapper built.");
                return null;
            }
            if (Unwrappable.Contains(npcId!))
                return null;

            var npc = create(npcId!);
            if (npc == null)
            {
                Unwrappable.Add(npcId!);
                EntityEventInvoker.Debug($"{npcId} has no S1API wrapper; OnAny NPC events skip it from now on.");
            }
            return npc;
        }

        /// <summary>Forgets the remembered ids; used by the tests.</summary>
        internal static void ResetForTesting() => Unwrappable.Clear();
    }
}
