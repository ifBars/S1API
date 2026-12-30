using S1API.GameAccess;
#if (IL2CPPMELON)
using Il2Cpp;
using S1Cartel = Il2CppScheduleOne.Cartel;
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using NativeStatusHandler = Il2CppSystem.Action<Il2Cpp.ECartelStatus, Il2Cpp.ECartelStatus>;
#elif MONOMELON
using S1Cartel = ScheduleOne.Cartel;
using S1DevUtilities = ScheduleOne.DevUtilities;
using NativeStatusHandler = System.Action<global::ECartelStatus, global::ECartelStatus>;
#endif

using System;
using System.Collections.Generic;
using S1API.Internal.Utils;

namespace S1API.Cartel
{
    /// <summary>
    /// Provides access to Cartel status and state information.
    /// Wraps the game's Cartel singleton to provide a modder-friendly API.
    /// </summary>
    public sealed class Cartel
    {
        private static Cartel? _cachedInstance;
        private static S1Cartel.Cartel? _lastS1Cartel;
        private static readonly List<(S1Cartel.Cartel Cartel, Action<CartelStatus, CartelStatus> Listener, NativeStatusHandler Handler)> StatusSubscriptions =
            new List<(S1Cartel.Cartel, Action<CartelStatus, CartelStatus>, NativeStatusHandler)>();

        /// <summary>
        /// INTERNAL: Forgets the cartel of the scene that was unloaded.
        /// </summary>
        internal static void ResetState()
        {
            StatusSubscriptions.Clear();
            _cachedInstance = null;
            _lastS1Cartel = null;
        }

        /// <summary>
        /// INTERNAL: Reference to the game Cartel instance.
        /// </summary>
        internal readonly S1Cartel.Cartel S1Cartel;

        /// <summary>
        /// Gets the game's cartel that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game cartel.</returns>
        [DirectGameAccess]
        public S1Cartel.Cartel ToS1() =>
            this.S1Cartel;

        /// <summary>
        /// INTERNAL: Constructor to create a wrapper from a game Cartel instance.
        /// </summary>
        /// <param name="cartel">The game Cartel instance to wrap.</param>
        internal Cartel(S1Cartel.Cartel cartel)
        {
            S1Cartel = cartel;
        }

        /// <summary>
        /// Gets the current Cartel instance, or null if not available.
        /// </summary>
        public static Cartel? Instance
        {
            get
            {
                var s1Cartel = S1DevUtilities.NetworkSingleton<S1Cartel.Cartel>.Instance;
                if (s1Cartel == null)
                {
                    _cachedInstance = null;
                    _lastS1Cartel = null;
                    return null;
                }

                // Return cached instance if the underlying game instance hasn't changed
                if (_cachedInstance != null && _lastS1Cartel == s1Cartel)
                {
                    return _cachedInstance;
                }

                _cachedInstance = new Cartel(s1Cartel);
                _lastS1Cartel = s1Cartel;
                return _cachedInstance;
            }
        }

        /// <summary>
        /// The current status of the Cartel.
        /// </summary>
        public CartelStatus Status =>
            ConvertStatus(S1Cartel.Status);

        /// <summary>
        /// The number of hours since the Cartel status last changed.
        /// </summary>
        public int HoursSinceStatusChange =>
            S1Cartel.HoursSinceStatusChange;

        /// <summary>
        /// Gets the goon manager for spawning and controlling cartel goons.
        /// Returns null if the goon pool is not available.
        /// </summary>
        public GoonManager? GoonPool
        {
            get
            {
                var pool = S1Cartel.GoonPool;
                if (pool == null)
                    return null;
                return new GoonManager(pool);
            }
        }

        /// <summary>
        /// Gets the cartel influence manager for regional influence tracking.
        /// Returns null if the influence system is not available.
        /// </summary>
        public CartelInfluence? Influence
        {
            get
            {
                var influence = S1Cartel.Influence;
                if (influence == null)
                    return null;
                return new CartelInfluence(influence);
            }
        }

        /// <summary>
        /// Sets the cartel status. This is a server RPC that will sync to all clients.
        /// </summary>
        /// <param name="status">The new cartel status.</param>
        /// <param name="resetTimer">Whether to reset the hours since status change timer.</param>
        public void SetStatus(CartelStatus status, bool resetTimer = true)
        {
            // Cast through int since our CartelStatus values match the game's ECartelStatus values
            S1Cartel.SetStatus_Server((ECartelStatus)(int)status, resetTimer);
        }

        /// <summary>
        /// Event fired when the Cartel status changes.
        /// Provides the old status and new status as parameters.
        /// </summary>
        public event Action<CartelStatus, CartelStatus> OnStatusChange
        {
            add
            {
                if (value == null)
                    return;

                Action<ECartelStatus, ECartelStatus> forward = (oldStatus, newStatus) =>
                    value(ConvertStatus(oldStatus), ConvertStatus(newStatus));
                NativeStatusHandler handler = forward;
                S1Cartel.OnStatusChange += handler;

                // Keep the exact delegate the game got: removal needs it.
                StatusSubscriptions.Add((S1Cartel, value, handler));
            }
            remove
            {
                int index = StatusSubscriptions.FindLastIndex(
                    subscription => subscription.Cartel == S1Cartel && subscription.Listener == value);
                if (index < 0)
                    return;

                S1Cartel.OnStatusChange -= StatusSubscriptions[index].Handler;
                StatusSubscriptions.RemoveAt(index);
            }
        }

        /// <summary>
        /// Converts the game's ECartelStatus enum to S1API's CartelStatus enum.
        /// </summary>
        private static CartelStatus ConvertStatus(object status)
        {
            if (status == null)
                return CartelStatus.Unknown;

            // Handle both enum types (Mono/Il2Cpp)
            int statusValue = (int)status;
            return statusValue switch
            {
                0 => CartelStatus.Unknown,
                1 => CartelStatus.Truced,
                2 => CartelStatus.Hostile,
                3 => CartelStatus.Defeated,
                _ => CartelStatus.Unknown
            };
        }
    }
}

