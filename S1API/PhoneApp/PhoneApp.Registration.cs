using System;
using S1API.Internal.Abstraction;
using S1API.Internal.PhoneApps;

#if IL2CPPMELON
using Il2CppScheduleOne.UI.Phone;
#elif MONOMELON
using ScheduleOne.UI.Phone;
#endif

namespace S1API.PhoneApp
{
    public abstract partial class PhoneApp
    {
        /// <summary>
        /// Adds a phone app instance to the home screen, next to the apps S1API finds by their class.
        /// </summary>
        /// <remarks>
        /// Use it for apps built at runtime, for example several apps of one class or an app without a public
        /// parameterless constructor. If the home screen already exists, the app is built at once; otherwise it is
        /// built when the home screen starts. The app stays registered across scene loads and is built again on every
        /// home screen start, until <see cref="Unregister"/> is called. Registering the same instance twice, or a
        /// second app with an AppName already in use, logs a warning and does nothing. When an instance is registered
        /// before the home screen starts, it is built instead of the instance S1API would create for its class. When
        /// the home screen already exists and S1API created an app with the same AppName, the instance is still
        /// registered but is not shown in this scene; a warning is logged and it is built on the next home screen start.
        /// </remarks>
        /// <param name="app">The app instance to show.</param>
        /// <exception cref="ArgumentNullException"><paramref name="app"/> is null.</exception>
        public static void Register(PhoneApp app)
        {
            if (ReferenceEquals(app, null))
                throw new ArgumentNullException(nameof(app));
            if (PhoneAppRegistry.IsRegistered(app))
            {
                PhoneAppRegistry.Warn($"Phone app {app.AppName} is already registered; the second call does nothing.");
                return;
            }
            // The app panel is found by AppName, so a second app with the same name would draw into the first one.
            if (PhoneAppRegistry.FindRegisteredWithSameName(app) != null)
            {
                PhoneAppRegistry.Warn($"Phone app {app.AppName} is not registered: another registered app uses the same AppName.");
                return;
            }

            PhoneAppRegistry.AddRegistered(app);
            if (PhoneAppRegistry.TryGetHome(out var home))
                app.BuildRegistered(home!, "at once");
            else
                PhoneAppRegistry.Debug($"Phone app {app.AppName} waits for the home screen.");
        }

        /// <summary>
        /// Removes a phone app instance added with <see cref="Register"/>, together with its icon and panel.
        /// </summary>
        /// <param name="app">The app instance to remove.</param>
        /// <returns>True when the app was registered and is now removed.</returns>
        public static bool Unregister(PhoneApp app)
        {
            if (ReferenceEquals(app, null))
                throw new ArgumentNullException(nameof(app));
            if (!PhoneAppRegistry.RemoveRegistered(app))
                return false;
            try
            {
                // An app that was never built has no OnCreated to pair with, and one whose scene already unloaded
                // was destroyed by its panel handler.
                if (app.IsBuilt && !app.IsDestroying)
                    app.RemoveFromHome();
                app.IsBuilt = false;
                PhoneAppRegistry.UntrackBuilt(app);
                PhoneAppRegistry.Debug($"Phone app {app.AppName} unregistered and removed from the home screen.");
            }
            catch (Exception ex)
            {
                PhoneAppRegistry.Error($"Removing phone app {app.AppName} failed: {ex}");
            }
            return true;
        }

        /// <summary>True while a build of this app exists, from its OnCreated until it is removed.</summary>
        internal bool IsBuilt;

        /// <summary>True when <paramref name="other"/> uses the same AppName, and so the same app panel.</summary>
        internal bool HasSameAppName(PhoneApp other) => string.Equals(AppName, other.AppName, StringComparison.Ordinal);

        /// <summary>Builds this app's panel and icon on <paramref name="home"/>.</summary>
        internal void Build(HomeScreen home)
        {
            BeginBuild();
            SpawnUI(home);
            SpawnIcon(home);
        }

        /// <summary>
        /// Builds a registered app on <paramref name="home"/>, replacing an earlier build of it, unless an app built
        /// on that home screen already uses its AppName.
        /// </summary>
        internal void BuildRegistered(HomeScreen home, string when)
        {
            try
            {
                var clash = PhoneAppRegistry.FindBuiltWithSameName(this);
                if (clash != null)
                {
                    PhoneAppRegistry.Warn($"Phone app {AppName} is not shown: {clash.GetType().FullName} already uses that AppName.");
                    return;
                }
                // A build whose panel was not destroyed with the old scene still holds its handlers; tear it down
                // first so OnDestroyed runs once for every OnCreated.
                if (IsBuilt && !_isDestroying)
                {
                    PhoneAppRegistry.Debug($"Phone app {AppName}: removing its earlier build before building it again.");
                    RemoveFromHome();
                }
                Build(home);
                PhoneAppRegistry.Debug($"Phone app {AppName} shown {when}.");
            }
            catch (Exception ex)
            {
                PhoneAppRegistry.Error($"Building runtime phone app {AppName} failed: {ex}");
            }
        }

        /// <summary>
        /// Clears the state of an earlier build and runs OnCreated, the part of a build that needs no home screen.
        /// </summary>
        internal void BeginBuild()
        {
            ResetBuildState();
            ((IRegisterable)this).CreateInternal();
            // Set as soon as OnCreated ran, so a build that fails later is still torn down with an OnDestroyed.
            IsBuilt = true;
            PhoneAppRegistry.TrackBuilt(this);
        }

        // A derived OnDestroyed may skip the base cleanup, so every field a build sets is cleared here as well.
        private void ResetBuildState()
        {
            _isDestroying = false;
            // Delegates bound to the phone of an earlier scene; the new build subscribes fresh ones.
            _closeAppAction = null;
            _onPhoneClosedAction = null;
            _iconModified = false;
            _iconImage = null;
            _iconObject = null;
            _appPanel = null;
            _appContainer = null;
        }
    }
}
