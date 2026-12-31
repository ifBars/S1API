#if (IL2CPPMELON)
using S1Combat = Il2CppScheduleOne.Combat;
using S1PlayerScripts = Il2CppScheduleOne.PlayerScripts;
#elif (MONOMELON)
using S1Combat = ScheduleOne.Combat;
using S1PlayerScripts = ScheduleOne.PlayerScripts;
#endif

using System;
using S1API.Internal.Entities;

namespace S1API.Entities
{
    public abstract partial class NPC
    {
        private Action<Player?>? _attackedByPlayerHandlers;
        private Action? _knockedOutHandlers;
        private Action? _knockedOutRelay;
        private UnityEngine.Events.UnityEvent? _knockedOutRelayEvent;
        private bool _knockedOutRelayAttached;
        private bool _knockedOutRelayWarned;
        private Action<NPCImpact>? _impactHandlers;
        private static Action<NPCAttackedByPlayerArgs>? _anyAttackedByPlayerHandlers;
        private static Action<NPC>? _anyKnockedOutHandlers;

        /// <summary>
        /// Called when a player hits this NPC with a hit the game acts on, on every peer that runs the hit.
        /// The player is null when S1API has no wrapper for the native player.
        /// </summary>
        /// <remarks>
        /// Raised before the game applies the hit's damage, so it comes before <see cref="OnKnockedOut"/> and
        /// <see cref="OnDeath"/> of the same hit. A handler that throws is logged and the other handlers still run.
        /// </remarks>
        public event Action<Player?> OnAttackedByPlayer
        {
            add => _attackedByPlayerHandlers += value;
            remove => _attackedByPlayerHandlers -= value;
        }

        /// <summary>
        /// Called when this NPC is knocked out, on every peer that runs the knockout.
        /// </summary>
        /// <remarks>
        /// Follows the game's own knockout event: not called for an invincible NPC, which the game does not knock
        /// out, and also called when loading a save restores a knocked-out NPC, as <see cref="OnDeath"/> is for a
        /// dead one. A handler that throws is logged and the other handlers still run.
        /// </remarks>
        public event Action OnKnockedOut
        {
            add
            {
                if (value == null)
                    return;
                _knockedOutHandlers += value;
                // Retried on every subscribe until it succeeds, so an early subscriber does not leave it detached.
                if (!_knockedOutRelayAttached)
                    SubscribeKnockedOutRelay();
            }
            remove
            {
                if (value == null || _knockedOutHandlers == null)
                    return;
                _knockedOutHandlers -= value;
                if (_knockedOutHandlers == null)
                    UnsubscribeKnockedOutRelay();
            }
        }

        /// <summary>
        /// Called after this NPC processed a hit, on every peer that runs the hit.
        /// </summary>
        /// <remarks>
        /// Raised only for hits the game acts on: not for an NPC that ignores combat impacts and not for a hit
        /// it already processed. A handler that throws is logged and the other handlers still run.
        /// </remarks>
        public event Action<NPCImpact> OnImpact
        {
            add => _impactHandlers += value;
            remove => _impactHandlers -= value;
        }

        /// <summary>
        /// The player whose hit on this NPC was the latest one, or null when no player hit it since S1API created
        /// its wrapper.
        /// </summary>
        /// <remarks>
        /// A hit from a player S1API has no wrapper for leaves it unchanged. It is not reset when the NPC is
        /// revived, because the game revives NPCs on the host only and the value would differ between peers.
        /// </remarks>
        public Player? LastAttacker { get; private set; }

        /// <summary>
        /// Called when a player hits any NPC. The arguments carry the NPC and the player (null without a wrapper).
        /// </summary>
        /// <remarks>
        /// For mods that watch every NPC; raised on every peer that runs the hit, before <see cref="OnAnyKnockedOut"/>
        /// of the same hit. A base-game NPC without a wrapper gets one built for this event. A handler that throws is
        /// logged and the other handlers still run.
        /// </remarks>
        public static event Action<NPCAttackedByPlayerArgs>? OnAnyAttackedByPlayer
        {
            add => _anyAttackedByPlayerHandlers += value;
            remove => _anyAttackedByPlayerHandlers -= value;
        }

        /// <summary>
        /// Called when any NPC is knocked out, on every peer that runs the knockout.
        /// </summary>
        /// <remarks>
        /// For mods that watch every NPC. Same timing as <see cref="OnKnockedOut"/>, including a knocked-out NPC
        /// restored from a save. A handler that throws is logged and the other handlers still run.
        /// </remarks>
        public static event Action<NPC>? OnAnyKnockedOut
        {
            add => _anyKnockedOutHandlers += value;
            remove => _anyKnockedOutHandlers -= value;
        }

        internal static bool HasAnyAttackedByPlayerHandlers => _anyAttackedByPlayerHandlers != null;

        internal static bool HasAnyKnockedOutHandlers => _anyKnockedOutHandlers != null;

        internal bool HasImpactHandlers => _impactHandlers != null;

        internal static Player? ResolveAttacker(S1PlayerScripts.Player? nativePlayer) =>
            ReferenceEquals(nativePlayer, null) ? null : ResolvePlayer(nativePlayer!);

        /// <summary>Records the attacker and raises <see cref="OnAttackedByPlayer"/>.</summary>
        internal void RaiseAttackedByPlayer(Player? player)
        {
            if (player != null)
                LastAttacker = player;
            var handlers = _attackedByPlayerHandlers;
            if (handlers == null)
                return;
            if (EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug($"{ID} attacked by {(player != null ? player.Name : "a player without a wrapper")}.");
            EntityEventInvoker.Invoke(handlers, player, nameof(OnAttackedByPlayer), ID);
        }

        internal static void RaiseAnyAttackedByPlayer(NPC npc, Player? player)
        {
            var handlers = _anyAttackedByPlayerHandlers;
            if (handlers == null)
                return;
            EntityEventInvoker.Invoke(handlers, new NPCAttackedByPlayerArgs(npc, player), nameof(OnAnyAttackedByPlayer), npc.ID);
        }

        internal static void RaiseAnyKnockedOut(NPC npc)
        {
            var handlers = _anyKnockedOutHandlers;
            if (handlers == null)
                return;
            if (EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug($"{npc.ID} knocked out.");
            EntityEventInvoker.Invoke(handlers, npc, nameof(OnAnyKnockedOut), npc.ID);
        }

        internal void RaiseImpact(S1Combat.Impact native)
        {
            var handlers = _impactHandlers;
            if (handlers == null)
                return;
            Player? attacker = null;
            if (native.IsPlayerImpact(out var nativePlayer))
                attacker = ResolveAttacker(nativePlayer);
            var impact = new NPCImpact(native, attacker);
            if (EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug($"{ID} impact {impact.Type} damage {impact.Damage}.");
            EntityEventInvoker.Invoke(handlers, impact, nameof(OnImpact), ID);
        }

        /// <summary>Runs the <see cref="OnKnockedOut"/> handlers; subscribed to the game's knockout event.</summary>
        private void RaiseKnockedOut()
        {
            var handlers = _knockedOutHandlers;
            if (handlers == null)
                return;
            if (EntityEventInvoker.DebugEnabled)
                EntityEventInvoker.Debug($"{ID} knocked out.");
            EntityEventInvoker.Invoke(handlers, nameof(OnKnockedOut), ID);
        }

        private void SubscribeKnockedOutRelay()
        {
            var nativeEvent = GetNativeKnockedOutEvent();
            if (nativeEvent == null)
            {
                if (_knockedOutRelayWarned)
                {
                    EntityEventInvoker.Debug($"{ID} still has no native knockout event; OnKnockedOut stays detached.");
                    return;
                }
                _knockedOutRelayWarned = true;
                EntityEventInvoker.Warn($"{ID} has no native knockout event yet; OnKnockedOut is attached when a later handler subscribes.");
                return;
            }
            _knockedOutRelay ??= RaiseKnockedOut;
            global::S1API.Utils.EventHelper.AddSceneListener(_knockedOutRelay, nativeEvent);
            _knockedOutRelayEvent = nativeEvent;
            _knockedOutRelayAttached = true;
        }

        private void UnsubscribeKnockedOutRelay()
        {
            if (!_knockedOutRelayAttached)
                return;
            _knockedOutRelayAttached = false;
            // The event subscribed to is kept, so the helper's registration (which holds this wrapper)
            // is released even after the native NPC is gone.
            var nativeEvent = _knockedOutRelayEvent;
            _knockedOutRelayEvent = null;
            if (_knockedOutRelay == null || nativeEvent == null)
                return;
            try
            {
                global::S1API.Utils.EventHelper.RemoveListener(_knockedOutRelay, nativeEvent);
            }
            catch (Exception ex)
            {
                // The registration is already dropped before the native call; a destroyed event is not an error.
                EntityEventInvoker.Debug($"{ID} knockout relay removal hit a destroyed event: {ex.Message}");
            }
        }

        /// <summary>INTERNAL: Releases the knockout relay when the wrapper is cleaned up.</summary>
        internal void CleanupCombatEventHooks() => UnsubscribeKnockedOutRelay();

        /// <summary>The game's knockout event of this NPC, or null while the NPC or its health component is missing.</summary>
        private UnityEngine.Events.UnityEvent? GetNativeKnockedOutEvent()
        {
            // The managed null check comes first so an unbound wrapper never reaches Unity's native null check.
            var native = S1NPC;
            if (native is null || native == null)
                return null;
            var health = native.Health;
            return health is null || health == null ? null : health.onKnockedOut;
        }
    }
}
