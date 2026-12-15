#if IL2CPPMELON
using S1Casino = Il2CppScheduleOne.Casino;
using S1Delivery = Il2CppScheduleOne.Delivery;
using S1Vehicles = Il2CppScheduleOne.Vehicles;
#endif

using System.Reflection;
using S1API.Deliveries;
#if IL2CPPMELON
using System;
using System.Collections.Generic;
using S1API.Casino;
using S1API.Internal.Deliveries;
#endif

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Reports native state changes whose setters cannot be patched on IL2CPP.
    /// </summary>
    /// <remarks>
    /// IL2CPP builds fold methods with identical machine code into one native function, so a trivial setter can share
    /// its body with dozens of unrelated methods. A Harmony detour on that body runs for all of them, and the
    /// Il2CppInterop trampoline wraps the foreign instance as the patched type, which corrupts memory before any patch
    /// code can check the type. The affected patches skip these targets through <see cref="IsFoldedOnIl2Cpp"/>, and
    /// this class compares the observed values once per frame instead. On IL2CPP, subscribers are therefore notified
    /// up to one frame after the native write, and a value that changes and changes back within one frame is not
    /// reported. Mono keeps the synchronous setter patches.
    /// </remarks>
    internal static class FoldedSetterPolling
    {
#if IL2CPPMELON
        private const float TableDiscoveryIntervalSeconds = 2f;

        private static readonly List<LoadingDock> Docks = new List<LoadingDock>();
        private static Dictionary<int, DockState> _dockStates = new Dictionary<int, DockState>();
        private static Dictionary<int, DockState> _nextDockStates = new Dictionary<int, DockState>();

        private static readonly List<BlackjackGame> BlackjackTables = new List<BlackjackGame>();
        private static readonly List<RideTheBusGame> RideTheBusTables = new List<RideTheBusGame>();
        private static Dictionary<int, int> _stages = new Dictionary<int, int>();
        private static Dictionary<int, int> _nextStages = new Dictionary<int, int>();
        private static float _nextTableDiscovery;
#endif

        /// <summary>Returns whether <paramref name="method"/> is a folded setter that must not be patched.</summary>
        internal static bool IsFoldedOnIl2Cpp(MethodBase method)
        {
#if IL2CPPMELON
            Type? type = method.DeclaringType;
            if (type == typeof(S1Delivery.LoadingDock))
                return method.Name == nameof(S1Delivery.LoadingDock.SetStaticOccupant)
                    || method.Name == "set_IsAcceptingItems";

            return (type == typeof(S1Casino.BlackjackGameController) || type == typeof(S1Casino.RTBGameController))
                && method.Name == "set_CurrentStage";
#else
            return false;
#endif
        }

        /// <summary>Records a dock's current values so a change made in the subscribing frame is still reported.</summary>
        internal static void TrackDock(LoadingDock dock)
        {
#if IL2CPPMELON
            // Subscribing must not throw. If the dock cannot be read here (for example after it was destroyed),
            // the next poll records the baseline instead.
            try
            {
                S1Delivery.LoadingDock native = dock.S1LoadingDock;
                if (native == null)
                    return;

                var state = new DockState(native.StaticOccupant, native.IsAcceptingItems);
                AddBaseline(_dockStates, _nextDockStates, native.GetInstanceID(), state);
            }
            catch (Exception)
            {
            }
#endif
        }

#if IL2CPPMELON
        /// <summary>Records a newly wrapped casino table's stage so its first change is reported.</summary>
        internal static void TrackStage(int instanceId, int stage) =>
            AddBaseline(_stages, _nextStages, instanceId, stage);

        // Writing both buffers keeps the baseline when tracking happens from a subscriber during a poll,
        // which swaps the buffers afterwards.
        private static void AddBaseline<T>(Dictionary<int, T> current, Dictionary<int, T> next, int key, T value)
        {
            if (!current.ContainsKey(key))
                current[key] = value;
            if (!next.ContainsKey(key))
                next[key] = value;
        }
#endif

        /// <summary>Compares the polled native values with the previous frame and raises changed events.</summary>
        internal static void Tick()
        {
#if IL2CPPMELON
            PollLoadingDocks();
            PollCasinoTables();
#endif
        }

#if IL2CPPMELON
        private static void PollLoadingDocks()
        {
            LoadingDock.CopyCachedDocks(Docks);
            _nextDockStates.Clear();

            for (int i = 0; i < Docks.Count; i++)
            {
                LoadingDock dock = Docks[i];
                bool watchOccupant = dock.HasStaticOccupantChangedSubscribers;
                bool watchAccepting = dock.HasAcceptingItemsChangedSubscribers;
                if (!watchOccupant && !watchAccepting)
                    continue;

                S1Delivery.LoadingDock native = dock.S1LoadingDock;
                if (native == null)
                    continue;

                int key = native.GetInstanceID();
                var current = new DockState(native.StaticOccupant, native.IsAcceptingItems);
                _nextDockStates[key] = current;

                if (!_dockStates.TryGetValue(key, out DockState previous))
                    continue;

                if (watchOccupant)
                    LoadingDockEventBridge.NotifyStaticOccupantChanged(native, previous.StaticOccupant, current.StaticOccupant);
                if (watchAccepting)
                    LoadingDockEventBridge.NotifyAcceptingItemsChanged(native, previous.IsAcceptingItems, current.IsAcceptingItems);
            }

            Docks.Clear();
            (_dockStates, _nextDockStates) = (_nextDockStates, _dockStates);
        }

        private static void PollCasinoTables()
        {
            if (CasinoGameRegistry.HasRegistryStageSubscribers
                && UnityEngine.Time.unscaledTime >= _nextTableDiscovery)
            {
                _nextTableDiscovery = UnityEngine.Time.unscaledTime + TableDiscoveryIntervalSeconds;
                CasinoGameRegistry.GetBlackjackGames();
                CasinoGameRegistry.GetRideTheBusGames();
            }

            CasinoGameRegistry.CopyKnownTables(BlackjackTables, RideTheBusTables);
            _nextStages.Clear();

            for (int i = 0; i < BlackjackTables.Count; i++)
            {
                S1Casino.BlackjackGameController native = BlackjackTables[i].S1Native;
                if (native == null)
                    continue;

                if (TryAdvanceStage(native.GetInstanceID(), (int)native.CurrentStage, out int previous, out int current))
                    CasinoGameRegistry.NotifyBlackjackStageChanged(native, (BlackjackStage)previous, (BlackjackStage)current);
            }

            for (int i = 0; i < RideTheBusTables.Count; i++)
            {
                S1Casino.RTBGameController native = RideTheBusTables[i].S1Native;
                if (native == null)
                    continue;

                if (TryAdvanceStage(native.GetInstanceID(), (int)native.CurrentStage, out int previous, out int current))
                    CasinoGameRegistry.NotifyRideTheBusStageChanged(native, (RideTheBusStage)previous, (RideTheBusStage)current);
            }

            BlackjackTables.Clear();
            RideTheBusTables.Clear();
            (_stages, _nextStages) = (_nextStages, _stages);
        }

        private static bool TryAdvanceStage(int key, int stage, out int previous, out int current)
        {
            _nextStages[key] = stage;
            current = stage;
            return _stages.TryGetValue(key, out previous) && previous != stage;
        }

        private readonly struct DockState
        {
            internal DockState(S1Vehicles.LandVehicle? staticOccupant, bool isAcceptingItems)
            {
                StaticOccupant = staticOccupant;
                IsAcceptingItems = isAcceptingItems;
            }

            internal S1Vehicles.LandVehicle? StaticOccupant { get; }
            internal bool IsAcceptingItems { get; }
        }
#endif
    }
}
