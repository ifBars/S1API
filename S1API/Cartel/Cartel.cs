using S1API.GameAccess;
#if (IL2CPPMELON)
using Il2Cpp;
using S1Cartel = Il2CppScheduleOne.Cartel;
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using Il2CppInterop.Runtime;
#elif MONOMELON
using S1Cartel = ScheduleOne.Cartel;
using S1DevUtilities = ScheduleOne.DevUtilities;
#endif

using System;
using System.Collections.Generic;
using System.Reflection;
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
#if IL2CPPMELON
        private static readonly Dictionary<Action<CartelStatus, CartelStatus>, object> _eventDelegates = new Dictionary<Action<CartelStatus, CartelStatus>, object>();
#endif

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
                Internal.Lifecycle.SceneReferences.ReleaseOnUnload(() =>
                {
                    _cachedInstance = null;
                    _lastS1Cartel = null;
                });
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

#if IL2CPPMELON
                // For IL2CPP, use reflection to get the event's add_ method
                var eventInfo = typeof(S1Cartel.Cartel).GetEvent("OnStatusChange", BindingFlags.Public | BindingFlags.Instance);
                if (eventInfo == null)
                    return;

                // Create a wrapper delegate that matches the game's event signature
                var ecartelStatusType = typeof(ECartelStatus);
                var handlerType = typeof(Action<,>).MakeGenericType(ecartelStatusType, ecartelStatusType);
                
                // Create a wrapper instance to hold the value
                var wrapper = new EventWrapper(value);
                var wrapperMethod = typeof(EventWrapper).GetMethod(nameof(EventWrapper.Handle), BindingFlags.Public | BindingFlags.Instance);
                if (wrapperMethod == null)
                    return;

                var managedDelegate = Delegate.CreateDelegate(handlerType, wrapper, wrapperMethod);

                // Convert to Il2Cpp delegate
                var il2cppActionType = typeof(Il2CppSystem.Action<,>).MakeGenericType(ecartelStatusType, ecartelStatusType);
                var convertMethod = typeof(DelegateSupport).GetMethod("ConvertDelegate", BindingFlags.Public | BindingFlags.Static);
                if (convertMethod == null)
                    return;

                var genericConvert = convertMethod.MakeGenericMethod(il2cppActionType);
                var il2cppDelegate = genericConvert.Invoke(null, new object[] { managedDelegate });
                if (il2cppDelegate == null)
                    return;

                // Use the add_ method to subscribe
                var addMethod = eventInfo.GetAddMethod();
                addMethod?.Invoke(S1Cartel, new object[] { il2cppDelegate });

                // Track for removal
                _eventDelegates[value] = il2cppDelegate;
                Internal.Lifecycle.SceneReferences.ReleaseOnUnload(() => _eventDelegates.Remove(value));
#else
                // For Mono, use standard += operator
                S1Cartel.OnStatusChange += (oldStatus, newStatus) =>
                {
                    value?.Invoke(ConvertStatus(oldStatus), ConvertStatus(newStatus));
                };
#endif
            }
            remove
            {
                if (value == null)
                    return;

#if IL2CPPMELON
                // Try to remove the tracked delegate
                if (_eventDelegates.TryGetValue(value, out var il2cppDelegate))
                {
                    var eventInfo = typeof(S1Cartel.Cartel).GetEvent("OnStatusChange", BindingFlags.Public | BindingFlags.Instance);
                    if (eventInfo != null)
                    {
                        var removeMethod = eventInfo.GetRemoveMethod();
                        removeMethod?.Invoke(S1Cartel, new object[] { il2cppDelegate });
                    }
                    
                    _eventDelegates.Remove(value);
                }
#else
                // Note: Event removal is not fully supported due to delegate wrapping
                // Modders should be cautious when removing handlers
#endif
            }
        }

#if IL2CPPMELON
        /// <summary>
        /// INTERNAL: Wrapper class to hold the event handler for IL2CPP delegate conversion.
        /// </summary>
        private class EventWrapper
        {
            private Action<CartelStatus, CartelStatus>? _handler;

            public EventWrapper(Action<CartelStatus, CartelStatus> handler)
            {
                _handler = handler;
                Internal.Lifecycle.SceneReferences.ReleaseOnUnload(() => _handler = null);
            }

            public void Handle(ECartelStatus oldStatus, ECartelStatus newStatus)
            {
                _handler?.Invoke(ConvertStatus(oldStatus), ConvertStatus(newStatus));
            }

            private static CartelStatus ConvertStatus(object status)
            {
                if (status == null)
                    return CartelStatus.Unknown;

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
#endif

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

