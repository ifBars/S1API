#if (IL2CPPMELON)
using S1GameTime = Il2CppScheduleOne.GameTime;
using Il2CppInterop.Runtime;
#elif MONOMELON
using S1GameTime = ScheduleOne.GameTime;
#endif

using System;
using System.Reflection;

namespace S1API.GameTime
{
    /// <summary>
    /// Provides access to various time management functions in the game.
    /// </summary>
    public static class TimeManager
    {
        /// <summary>
        /// Called when a new in-game hour starts.
        /// </summary>
        public static Action OnHourPass = delegate { };

        /// <summary>
        /// Called when a new in-game day starts: at midnight, or on waking if the player slept through midnight.
        /// </summary>
        public static Action OnDayPass = delegate { };

        /// <summary>
        /// Called when a new in-game week starts, on the change to Monday.
        /// </summary>
        public static Action OnWeekPass = delegate { };

        /// <summary>
        /// Called when the player starts sleeping.
        /// </summary>
        public static Action OnSleepStart = delegate { };

        /// <summary>
        /// Called when the player finishes sleeping.
        /// Parameter: the difference in minutes between the two times of day, as the game reports it. This is the time
        /// slept only if the player went to sleep after midnight; sleeping from 22:00 to 7:00 reports 900, not 540.
        /// </summary>
        public static Action<int> OnSleepEnd = delegate { };

        /// <summary>
        /// Called on every game tick, about every half second of real time. This is not once per in-game minute.
        /// </summary>
        public static Action OnTick = delegate { };

        private static int _lastSleepSkippedMinutes;
        private static S1GameTime.TimeManager? _boundInstance;
        private static S1GameTime.SleepController? _boundSleepController;

        private static readonly Action HourPassHandler = () => OnHourPass();
        private static readonly Action DayPassHandler = () => OnDayPass();
        private static readonly Action WeekPassHandler = () => OnWeekPass();
        private static readonly Action TickHandler = () => OnTick();
        private static readonly Action SleepStartHandler = () => OnSleepStart();
        private static readonly Action<int> TimeSkipHandler = minutes => _lastSleepSkippedMinutes = minutes;
        private static readonly Action SleepEndHandler = () => OnSleepEnd(_lastSleepSkippedMinutes);

        static TimeManager()
        {
            TryBindToCurrentInstance();
        }

        /// <summary>
        /// INTERNAL: Rebinds S1API time events to the current game TimeManager instance.
        /// Safe to call multiple times; no-op if already bound to the current instance.
        /// </summary>
        internal static void TryBindToCurrentInstance()
        {
            var instance = S1GameTime.TimeManager.Instance;
            var sleepController = S1GameTime.SleepController.Instance;
            if (instance == null ||
                (ReferenceEquals(instance, _boundInstance) && ReferenceEquals(sleepController, _boundSleepController)))
                return;

            UnbindFromInstances(_boundInstance, _boundSleepController);
            _boundInstance = instance;
            _boundSleepController = sleepController;

            instance.onHourPass += HourPassHandler;
            instance.onDayPass += DayPassHandler;
            instance.onWeekPass += WeekPassHandler;
            
            AddToActionList(instance.onTick, TickHandler);
            
            instance.onTimeSkip += TimeSkipHandler;
            if (sleepController != null)
            {
                sleepController.OnSleepStart += SleepStartHandler;
                sleepController.OnSleepEnd += SleepEndHandler;
            }
        }

        /// <summary>
        /// INTERNAL: Clears bindings so the next scene load can attach to a fresh instance.
        /// </summary>
        internal static void ResetBindings()
        {
            UnbindFromInstances(_boundInstance, _boundSleepController);
            _boundInstance = null;
            _boundSleepController = null;
            _lastSleepSkippedMinutes = 0;
        }

        private static void UnbindFromInstances(
            S1GameTime.TimeManager? instance,
            S1GameTime.SleepController? sleepController)
        {
            if (instance != null)
            {
                instance.onHourPass -= HourPassHandler;
                instance.onDayPass -= DayPassHandler;
                instance.onWeekPass -= WeekPassHandler;
                RemoveFromActionList(instance.onTick, TickHandler);
                instance.onTimeSkip -= TimeSkipHandler;
            }

            if (sleepController != null)
            {
                sleepController.OnSleepStart -= SleepStartHandler;
                sleepController.OnSleepEnd -= SleepEndHandler;
            }
        }

        private static void AddToActionList(object? actionList, Action handler)
        {
            if (actionList == null) return;
            var method = actionList.GetType().GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (method == null) return;

            object? param = handler;
#if IL2CPPMELON
            var parameters = method.GetParameters();
            if (parameters.Length > 0 && parameters[0].ParameterType == typeof(Il2CppSystem.Action))
            {
                param = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(handler) ?? handler;
            }
#endif
            method.Invoke(actionList, new object[] { param });
        }

        private static void RemoveFromActionList(object? actionList, Action handler)
        {
            if (actionList == null) return;
            var method = actionList.GetType().GetMethod("Remove", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (method == null) return;

            object? param = handler;
#if IL2CPPMELON
            var parameters = method.GetParameters();
            if (parameters.Length > 0 && parameters[0].ParameterType == typeof(Il2CppSystem.Action))
            {
                param = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(handler) ?? handler;
            }
#endif
            method.Invoke(actionList, new object[] { param });
        }

        /// <summary>
        /// The current in-game day (Monday, Tuesday, etc.).
        /// </summary>
        public static Day CurrentDay => (Day)S1GameTime.TimeManager.Instance.CurrentDay;

        /// <summary>
        /// The number of in-game days elapsed.
        /// </summary>
        public static int ElapsedDays => S1GameTime.TimeManager.Instance.ElapsedDays;

        /// <summary>
        /// The current 24-hour time (e.g., 1330 for 1:30 PM).
        /// </summary>
        public static int CurrentTime => S1GameTime.TimeManager.Instance.CurrentTime;

        /// <summary>
        /// Whether it is currently nighttime in-game (6:00 PM to 6:00 AM).
        /// </summary>
        public static bool IsNight => S1GameTime.TimeManager.Instance.IsNight;

        /// <summary>
        /// Whether the game is currently at the end of the day (4:00 AM), when the clock stops until the player sleeps.
        /// </summary>
        public static bool IsEndOfDay => S1GameTime.TimeManager.Instance.IsEndOfDay;

        /// <summary>
        /// Whether the player is currently sleeping.
        /// </summary>
        public static bool SleepInProgress => S1GameTime.SleepController.Instance?.IsSleepInProgress ?? false;

        /// <summary>
        /// The current normalized time of day (0.0 = midnight, 0.5 = noon).
        /// </summary>
        public static float NormalizedTime => S1GameTime.TimeManager.Instance.NormalizedTimeOfDay;

        /// <summary>
        /// Total playtime (in seconds).
        /// </summary>
        public static float Playtime => S1GameTime.TimeManager.Instance.Playtime;

        /// <summary>
        /// Sets the current time manually and synchronizes across the network.
        /// This can only be called by the host. It does not change the day.
        /// </summary>
        /// <param name="time24h">The time in 24-hour HHMM format (e.g. 1330 for 1:30 PM).</param>
        public static void SetTime(int time24h) => S1GameTime.TimeManager.Instance.SetTime_Server(time24h);

        /// <summary>
        /// Gets the current time formatted in 12-hour AM/PM format.
        /// </summary>
        public static string GetFormatted12HourTime()
        {
            return S1GameTime.TimeManager.Get12HourTime(CurrentTime, true);
        }

        /// <summary>
        /// Returns true if the current time is within the specified 24-hour range.
        /// </summary>
        public static bool IsCurrentTimeWithinRange(int startTime24h, int endTime24h)
        {
            return S1GameTime.TimeManager.Instance.IsCurrentTimeWithinRange(startTime24h, endTime24h);
        }

        /// <summary>
        /// Converts 24-hour HHMM time to minutes from midnight (e.g. 1330 to 810).
        /// </summary>
        public static int GetMinutesFrom24HourTime(int time24h)
        {
            return S1GameTime.TimeManager.GetMinSumFrom24HourTime(time24h);
        }

        /// <summary>
        /// Converts minutes from midnight to 24-hour HHMM time (e.g. 810 to 1330).
        /// </summary>
        public static int Get24HourTimeFromMinutes(int minutes)
        {
            return S1GameTime.TimeManager.Get24HourTimeFromMinSum(minutes);
        }
    }
}
