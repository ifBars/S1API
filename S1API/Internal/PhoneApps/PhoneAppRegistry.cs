using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using S1API.Internal.Utils;
using S1API.Logging;

#if IL2CPPMELON
using Il2CppScheduleOne.UI.Phone;
#elif MONOMELON
using ScheduleOne.UI.Phone;
#endif

namespace S1API.Internal.PhoneApps
{
    /// <summary>
    /// INTERNAL: Tracks S1API phone apps and builds them when the home screen starts.
    /// </summary>
    /// <remarks>
    /// Apps come from two sources: S1API creates one instance of every <see cref="PhoneApp.PhoneApp"/> class with a
    /// public parameterless constructor on each home screen start, and mods pass instances to
    /// <see cref="PhoneApp.PhoneApp.Register"/>. Registered apps outlive scene loads; the built list holds only the
    /// apps of the current home screen and is what AppName clashes are checked against.
    /// </remarks>
    internal static class PhoneAppRegistry
    {
        private static readonly Log Logger = new Log("PhoneApp");

        /// <summary>Apps passed to <see cref="PhoneApp.PhoneApp.Register"/>, kept until they are unregistered.</summary>
        private static readonly List<PhoneApp.PhoneApp> Registered = new List<PhoneApp.PhoneApp>();

        /// <summary>Apps built on the current home screen, from either source.</summary>
        private static readonly List<PhoneApp.PhoneApp> Built = new List<PhoneApp.PhoneApp>();

        /// <summary>The home screen of the Main scene, set when it starts.</summary>
        private static HomeScreen? _home;

        internal static int RegisteredCount => Registered.Count;

        internal static bool IsRegistered(PhoneApp.PhoneApp app) => Registered.Contains(app);

        internal static void AddRegistered(PhoneApp.PhoneApp app) => Registered.Add(app);

        internal static bool RemoveRegistered(PhoneApp.PhoneApp app) => Registered.Remove(app);

        /// <summary>True when a registered instance has exactly this type, so the home screen does not create another.</summary>
        internal static bool IsRegisteredType(Type type)
        {
            foreach (var app in Registered)
            {
                if (app.GetType() == type)
                    return true;
            }
            return false;
        }

        /// <summary>A registered app other than <paramref name="app"/> with the same AppName, if any.</summary>
        internal static PhoneApp.PhoneApp? FindRegisteredWithSameName(PhoneApp.PhoneApp app) =>
            FindWithSameName(Registered, app);

        /// <summary>An app built on the current home screen, other than <paramref name="app"/>, with the same AppName.</summary>
        internal static PhoneApp.PhoneApp? FindBuiltWithSameName(PhoneApp.PhoneApp app) =>
            FindWithSameName(Built, app);

        internal static void TrackBuilt(PhoneApp.PhoneApp app)
        {
            if (!Built.Contains(app))
                Built.Add(app);
        }

        internal static void UntrackBuilt(PhoneApp.PhoneApp app) => Built.Remove(app);

        private static PhoneApp.PhoneApp? FindWithSameName(List<PhoneApp.PhoneApp> apps, PhoneApp.PhoneApp app)
        {
            foreach (var other in apps)
            {
                if (!ReferenceEquals(other, app) && other.HasSameAppName(app))
                    return other;
            }
            return null;
        }

        /// <summary>The current home screen, when it still exists.</summary>
        internal static bool TryGetHome(out HomeScreen? home)
        {
            home = null;
            if (ReferenceEquals(_home, null))
                return false;
            if (!HomeAlive())
            {
                _home = null;
                return false;
            }
            home = _home;
            return true;
        }

        // The Unity null check stays in a method of its own so TryGetHome, which tests call with no home screen,
        // does not carry the engine object comparison in its compiled body.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool HomeAlive() => _home != null;

        /// <summary>
        /// Builds the apps S1API finds by their class, then every registered app, on a home screen that just started.
        /// </summary>
        internal static void BuildAll(HomeScreen home)
        {
            _home = home;
            // Every earlier build belonged to a scene that is gone, together with its panels.
            Built.Clear();

            var types = ReflectionUtils.GetDerivedClasses<PhoneApp.PhoneApp>();
            Debug($"Discovered {types.Count} custom phone app type(s).");
            foreach (var type in types)
            {
                if (type.GetConstructor(Type.EmptyTypes) == null)
                {
                    Debug($"Phone app type {type.FullName} has no public parameterless constructor; it is shown only through PhoneApp.Register.");
                    continue;
                }
                if (IsRegisteredType(type))
                {
                    Debug($"Phone app type {type.FullName} has an instance registered through PhoneApp.Register; it is not created again.");
                    continue;
                }

                Debug($"Initializing phone app: {type.FullName}");
                try
                {
                    var app = (PhoneApp.PhoneApp)Activator.CreateInstance(type)!;
                    app.Build(home);
                }
                catch (Exception ex)
                {
                    Warn($"Failed to register phone app {type.FullName}: {ex}");
                }
            }

            if (Registered.Count == 0)
                return;
            Debug($"Building {Registered.Count} registered phone app(s) on the new home screen.");
            foreach (var app in Registered.ToArray())
                app.BuildRegistered(home, "on the home screen start");
        }

        /// <summary>
        /// Receives warnings and errors ("warn" or "error", message) instead of MelonLogger, which throws outside
        /// a running game. Tests use the level to check that a path logged no error; the registry state is what they assert.
        /// </summary>
        internal static Action<string, string>? LogSinkForTesting;

        /// <summary>Drops the unloaded home screen and the apps built on it. Registered apps stay.</summary>
        internal static void ClearSceneState()
        {
            Built.Clear();
            _home = null;
        }

        internal static void ResetForTesting()
        {
            Registered.Clear();
            ClearSceneState();
            LogSinkForTesting = null;
        }

        internal static void Debug(string message) => Logger.Debug(message);

        internal static void Warn(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("warn", message);
            else Logger.Warning(message);
        }

        internal static void Error(string message)
        {
            if (LogSinkForTesting != null) LogSinkForTesting("error", message);
            else Logger.Error(message);
        }
    }
}
