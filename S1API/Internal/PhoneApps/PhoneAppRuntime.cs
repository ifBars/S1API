using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using S1API.Internal.Abstraction;
using S1API.Logging;

#if IL2CPPMELON
using Il2CppScheduleOne.UI.Phone;
#elif MONOMELON
using ScheduleOne.UI.Phone;
#endif

namespace S1API.Internal.PhoneApps
{
    /// <summary>
    /// INTERNAL: Phone app instances registered at runtime through <see cref="PhoneApp.PhoneApp.Register"/>.
    /// </summary>
    internal static class PhoneAppRuntime
    {
        private static readonly Log Logger = new Log("PhoneApp");
        private static readonly List<PhoneApp.PhoneApp> Apps = new List<PhoneApp.PhoneApp>();

        /// <summary>The home screen of the Main scene, set when it starts.</summary>
        private static HomeScreen? _home;

        internal static int Count => Apps.Count;

        internal static bool Contains(PhoneApp.PhoneApp app) => Apps.Contains(app);

        internal static bool Add(PhoneApp.PhoneApp app)
        {
            if (Apps.Contains(app))
            {
                Warn($"Phone app {app.RuntimeName} is already registered; the second call does nothing.");
                return false;
            }
            // The app panel is found by AppName, so a second app with the same name would draw into the first one.
            foreach (var other in Apps)
            {
                if (string.Equals(other.RuntimeName, app.RuntimeName, StringComparison.Ordinal))
                {
                    Warn($"Phone app {app.RuntimeName} is not registered: another registered app uses the same AppName.");
                    return false;
                }
            }
            Apps.Add(app);
            Debug($"Phone app {app.RuntimeName} registered at runtime.");
            return true;
        }

        internal static bool Remove(PhoneApp.PhoneApp app)
        {
            return Apps.Remove(app);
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

        /// <summary>Builds every runtime app on a home screen that just started.</summary>
        internal static void SpawnAll(HomeScreen home)
        {
            _home = home;
            if (Apps.Count == 0)
                return;
            Debug($"Building {Apps.Count} runtime phone app(s) on the new home screen.");
            foreach (var app in Apps.ToArray())
                Spawn(app, home, "on the home screen start");
        }

        /// <summary>True when a registered instance has exactly this type, so the home screen does not create another.</summary>
        internal static bool HasInstanceOf(Type type)
        {
            foreach (var app in Apps)
            {
                if (app.GetType() == type)
                    return true;
            }
            return false;
        }

        /// <summary>A live app other than <paramref name="app"/> that already uses its AppName, if any.</summary>
        internal static PhoneApp.PhoneApp? FindNameClash(PhoneApp.PhoneApp app)
        {
            foreach (var other in Patches.PhoneAppRegistry.RegisteredApps)
            {
                if (!ReferenceEquals(other, app) && !other.IsDestroying &&
                    string.Equals(other.RuntimeName, app.RuntimeName, StringComparison.Ordinal))
                    return other;
            }
            return null;
        }

        internal static void Spawn(PhoneApp.PhoneApp app, HomeScreen home, string when)
        {
            try
            {
                var clash = FindNameClash(app);
                if (clash != null)
                {
                    Warn($"Phone app {app.RuntimeName} is not shown: {clash.GetType().FullName} already uses that AppName.");
                    return;
                }
                // A build whose panel was not destroyed with the old scene still holds its handlers; tear it down
                // first so OnDestroyed runs once for every OnCreated.
                if (app.RuntimeBuilt && !app.IsDestroying)
                {
                    Debug($"Phone app {app.RuntimeName}: removing its earlier build before building it again.");
                    app.RemoveFromHome();
                }
                app.PrepareRespawn();
                ((IRegisterable)app).CreateInternal();
                // Set as soon as OnCreated ran, so a build that fails later is still torn down with an OnDestroyed.
                app.RuntimeBuilt = true;
                app.SpawnUI(home);
                app.SpawnIcon(home);
                Debug($"Phone app {app.RuntimeName} shown {when}.");
            }
            catch (Exception ex)
            {
                Error($"Building runtime phone app {app.RuntimeName} failed: {ex}");
            }
        }

        /// <summary>
        /// Receives warnings and errors ("warn" or "error", message) instead of MelonLogger, which throws outside
        /// a running game. Tests use the level to check that a path logged no error; the registry state is what they assert.
        /// </summary>
        internal static Action<string, string>? LogSinkForTesting;

        internal static void ResetForTesting()
        {
            Apps.Clear();
            _home = null;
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
