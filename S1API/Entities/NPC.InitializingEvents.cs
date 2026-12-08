using System;
using S1API.Internal.Entities;

namespace S1API.Entities
{
    public abstract partial class NPC
    {
        private static Action<NpcInitializingArgs>? _initializingHandlers;

        /// <summary>
        /// Called for every NPC just before the game initializes it, before the first frame it can be seen.
        /// </summary>
        /// <remarks>
        /// Change <see cref="NpcInitializingArgs.Mugshot"/> to replace the mugshot. The NPC has no S1API wrapper yet at
        /// this point, so the arguments carry the id. Raised on every peer that initializes the NPC. A handler that
        /// throws is logged and the other handlers still run.
        /// </remarks>
        public static event Action<NpcInitializingArgs>? OnInitializing
        {
            add => _initializingHandlers += value;
            remove => _initializingHandlers -= value;
        }

        internal static bool HasInitializingHandlers => _initializingHandlers != null;

        internal static void RaiseInitializing(NpcInitializingArgs args)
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
