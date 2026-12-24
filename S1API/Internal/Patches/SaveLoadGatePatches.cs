#if IL2CPPMELON
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using S1InstanceFinder = Il2CppFishNet.InstanceFinder;
using S1Networking = Il2CppScheduleOne.Networking;
using S1Persistence = Il2CppScheduleOne.Persistence;
using S1UI = Il2CppScheduleOne.UI;
#elif MONOMELON
using S1DevUtilities = ScheduleOne.DevUtilities;
using S1InstanceFinder = FishNet.InstanceFinder;
using S1Networking = ScheduleOne.Networking;
using S1Persistence = ScheduleOne.Persistence;
using S1UI = ScheduleOne.UI;
#endif

using System;
using System.Collections;
using System.IO;
using HarmonyLib;
using MelonLoader;
using S1API.Internal.Lifecycle;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// Connects both save overloads and the two load entry points to <see cref="SaveLoadGates"/>. The prefixes run
    /// first, so other prefixes and the S1API save postfixes can see a blocked save or a deferred load through
    /// <c>__runOriginal</c>.
    /// </summary>
    [HarmonyPatch]
    internal static class SaveLoadGatePatches
    {
        private static readonly Logging.Log Logger = new Logging.Log("SaveLoadGatePatches");

        private static bool _pumping;

        [HarmonyPatch(typeof(S1Persistence.SaveManager), nameof(S1Persistence.SaveManager.Save), new Type[] { })]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool SavePrefix(S1Persistence.SaveManager __instance)
        {
            try { return SaveLoadGates.BeginSave(VanillaSaveRejection(__instance)); }
            catch (Exception ex)
            {
                Logger.Error($"Save veto check failed, the save runs: {ex}");
                return true;
            }
        }

        [HarmonyPatch(typeof(S1Persistence.SaveManager), nameof(S1Persistence.SaveManager.Save), new Type[] { })]
        [HarmonyFinalizer]
        private static void SaveFinalizer() => SaveLoadGates.EndSave();

        [HarmonyPatch(typeof(S1Persistence.SaveManager), nameof(S1Persistence.SaveManager.Save), new Type[] { typeof(string) })]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool SaveToFolderPrefix(S1Persistence.SaveManager __instance)
        {
            try { return SaveLoadGates.AllowSaveToFolder(VanillaSaveRejection(__instance)); }
            catch (Exception ex)
            {
                Logger.Error($"Save veto check failed, the save runs: {ex}");
                return true;
            }
        }

        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.StartGame))]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool StartGamePrefix(S1Persistence.LoadManager __instance, S1Persistence.SaveInfo info, bool useTugboat)
        {
            try
            {
                // Vanilla rejects these calls at once, and a call during a running load is not a fresh start;
                // deferring either would only delay it by the gate wait.
                string? rejection =
                    info == null ? "save info is null"
                    : __instance.IsGameLoaded ? "a game is already loaded"
                    : __instance.IsLoading ? "a load is already running"
                    : !Directory.Exists(info.SavePath) ? "the save folder does not exist"
                    : null;
                if (rejection != null)
                {
                    Logger.Debug($"StartGame is not deferred: {rejection}.");
                    return true;
                }

                return !Defer("StartGame", __instance, hostOnly: true, tutorial: PlaysTutorial(info!), resume:
                    () => __instance.StartGame(info, useTugboat));
            }
            catch (Exception ex)
            {
                Logger.Error($"Load gate check for StartGame failed, the load runs: {ex}");
                return true;
            }
        }

        // Game 0.4.8 replaced LoadAsClient(steamId64) with JoinGame(joinCode).
        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.JoinGame))]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool JoinGamePrefix(S1Persistence.LoadManager __instance, string joinCode)
        {
            try
            {
                return !Defer("JoinGame", __instance, hostOnly: false, tutorial: false, resume:
                    () => __instance.JoinGame(joinCode));
            }
            catch (Exception ex)
            {
                Logger.Error($"Load gate check for JoinGame failed, the load runs: {ex}");
                return true;
            }
        }

        /// <summary>
        /// Defers the load while a gate is closed. Returns true when the call was taken over. The loading screen
        /// shows while it waits, and the resume drops the load when the load state changed meanwhile. The screen is
        /// closed again when the load is dropped or the resumed call does not start loading.
        /// </summary>
        private static bool Defer(string what, S1Persistence.LoadManager loadManager, bool hostOnly, bool tutorial, Action resume)
        {
            var atDefer = Capture(loadManager);
            bool openedScreen = false;
            bool deferred = SaveLoadGates.TryDefer(
                what,
                () =>
                {
                    resume();
                    // Vanilla returns without loading when it rejects the call (for example the save folder is gone);
                    // a started load sets IsLoading at once. The screen opened for the wait would stay over the menu.
                    if (openedScreen && !loadManager.IsLoading)
                    {
                        Logger.Warning($"Deferred {what} did not start a load, the loading screen is closed.");
                        CloseLoadingScreen(loadManager);
                    }
                },
                Time.realtimeSinceStartup,
                () => LoadSnapshot.StaleReason(atDefer, Capture(loadManager), hostOnly),
                () => { if (openedScreen) CloseLoadingScreen(loadManager); });
            if (!deferred)
                return false;

            openedScreen = OpenLoadingScreen(tutorial);
            EnsurePump();
            return true;
        }

        private static LoadSnapshot Capture(S1Persistence.LoadManager loadManager) => new LoadSnapshot(
            loadManager.IsLoading,
            loadManager.IsGameLoaded,
            SceneManager.GetActiveScene().name == "Menu",
            IsLobbyClient());

        private static bool IsLobbyClient()
        {
            if (!S1DevUtilities.Singleton<S1Networking.Lobby>.InstanceExists)
                return false;
            var lobby = S1DevUtilities.Singleton<S1Networking.Lobby>.Instance;
            return lobby.IsInLobby && !lobby.IsHost;
        }

        private static bool PlaysTutorial(S1Persistence.SaveInfo info)
        {
            try { return info.MetaData != null && info.MetaData.PlayTutorial; }
            catch (Exception ex)
            {
                Logger.Warning($"Could not read the tutorial flag of the deferred save, the loading screen shows without it: {ex.Message}");
                return false;
            }
        }

        /// <summary>Opens the loading screen so the click does not look dead. Returns true when this call opened it.</summary>
        private static bool OpenLoadingScreen(bool tutorial)
        {
            try
            {
                if (!S1DevUtilities.Singleton<S1UI.LoadingScreen>.InstanceExists)
                {
                    Logger.Debug("Loading screen not shown for the deferred load: it does not exist yet.");
                    return false;
                }

                var screen = S1DevUtilities.Singleton<S1UI.LoadingScreen>.Instance;
                if (screen.IsOpen)
                    return false;
                screen.Open(tutorial);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Could not show the loading screen for the deferred load: {ex}");
                return false;
            }
        }

        /// <summary>Closes the screen that a dropped load opened, unless another load has taken it over.</summary>
        private static void CloseLoadingScreen(S1Persistence.LoadManager loadManager)
        {
            if (loadManager.IsLoading)
            {
                Logger.Debug("Loading screen stays open: another load is running.");
                return;
            }
            if (S1DevUtilities.Singleton<S1UI.LoadingScreen>.InstanceExists)
                S1DevUtilities.Singleton<S1UI.LoadingScreen>.Instance.Close();
        }

        /// <summary>
        /// Returns why vanilla <c>SaveManager.Save(string)</c> returns before saving, or null when the save runs.
        /// The vetoes are only asked for saves that run.
        /// </summary>
        private static string? VanillaSaveRejection(S1Persistence.SaveManager saveManager)
        {
            if (!S1InstanceFinder.IsServer)
                return "not the server";

            var loadManager = S1Persistence.LoadManager.Instance;
            if (loadManager == null || string.IsNullOrEmpty(loadManager.LoadedGameFolderPath))
                return "no game loaded";

            if (saveManager.IsSaving)
                return "a save is already running";

            var gameManager = S1DevUtilities.NetworkSingleton<S1DevUtilities.GameManager>.Instance;
            if (gameManager != null && gameManager.IsTutorial && !Application.isEditor)
                return "tutorial";

            if (!saveManager.IsUserSavePathInitialized)
                return "user save path not initialized";

            return null;
        }

        private static void EnsurePump()
        {
            if (_pumping)
                return;
            _pumping = true;
            MelonCoroutines.Start(Pump());
        }

        /// <summary>Checks the gates every frame while a load waits.</summary>
        private static IEnumerator Pump()
        {
            try
            {
                while (SaveLoadGates.HasPendingLoad)
                {
                    try
                    {
                        SaveLoadGates.Poll(Time.realtimeSinceStartup);
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"Load gate check failed, the deferred load starts now: {ex}");
                        SaveLoadGates.ForceResume();
                        yield break;
                    }
                    yield return null;
                }
            }
            finally
            {
                _pumping = false;
            }
        }
    }
}
