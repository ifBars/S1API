using System;
using S1API.Internal.Entities;

namespace S1API.Entities
{
    public abstract partial class NPC
    {
        private static Action<NPCInitializingArgs>? _initializingHandlers;

        /// <summary>
        /// Called for every NPC just before the game initializes it from its data, before any UI reads its mugshot.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Set <see cref="NPCInitializingArgs.Mugshot"/> to replace the mugshot; leaving it null keeps the game's
        /// mugshot. The NPC has no S1API wrapper yet at this point, so the arguments carry the id. Raised on every
        /// peer that initializes the NPC. A handler that throws is logged and the other handlers still run.
        /// </para>
        /// <para>
        /// The game initializes an NPC again on every save load and a special customer on every spawn, and each time
        /// it starts from a fresh copy of the NPC's default data, so the event is raised each time and a replacement
        /// lasts until the next one. S1API only passes the sprite reference on; it does not copy, keep or destroy it.
        /// Create one sprite per id and reuse it rather than creating one per call. When several handlers set the
        /// mugshot, the last one wins.
        /// </para>
        /// <para>
        /// Some NPCs get their mugshot replaced after this event, so it does not decide what they show:
        /// employees initialize with their prefab's data, so the id is a placeholder here and the game sets the
        /// mugshot of the hired appearance afterwards; S1API custom NPCs without an explicit icon get a generated
        /// mugshot once they are created. For custom NPCs use <see cref="NPCPrefabBuilder.WithIcon"/> or
        /// <see cref="Icon"/> instead.
        /// </para>
        /// <para>
        /// <see cref="Icon"/> writes the same mugshot field, on an NPC you already have a wrapper for: it applies at
        /// once and refreshes the messages and contacts UI that already show the NPC, but the game drops it at the
        /// next initialization. This event covers every NPC, with or without a wrapper, at every initialization,
        /// before the mugshot is shown.
        /// </para>
        /// </remarks>
        public static event Action<NPCInitializingArgs>? OnInitializing
        {
            add => _initializingHandlers += value;
            remove => _initializingHandlers -= value;
        }

        internal static bool HasInitializingHandlers => _initializingHandlers != null;

        internal static void RaiseInitializing(NPCInitializingArgs args)
        {
            var handlers = _initializingHandlers;
            if (handlers == null)
                return;
            if (EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug($"{args.Id} initializing.");
            EntityEventInvoker.Invoke(handlers, args, nameof(OnInitializing), args.Id);
        }
    }
}
