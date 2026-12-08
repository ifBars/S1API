#if IL2CPPMELON
using S1Persistence = Il2CppScheduleOne.Persistence;
#elif MONOMELON
using S1Persistence = ScheduleOne.Persistence;
#endif

using System;
using HarmonyLib;
using S1API.Internal.Networking;
using S1API.Networking;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Registers the <c>ModChannel</c> broadcast handlers when a save starts or a client joins, so
    /// messages from the other side find a handler before the first local send.
    /// </summary>
    [HarmonyPatch]
    internal static class ModChannelLoadPatches
    {
        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.StartGame))]
        [HarmonyPrefix]
        private static void StartGamePrefix() =>
            Register("StartGame");

        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.LoadAsClient))]
        [HarmonyPrefix]
        private static void LoadAsClientPrefix() =>
            Register("LoadAsClient");

        private static void Register(string trigger)
        {
            try
            {
                if (!ModChannelTransport.EnsureRegistered())
                    ModChannel.Warn($"ModChannel handlers not registered at {trigger}: no FishNet NetworkManager. Incoming messages are dropped until the next send registers them.");
            }
            catch (Exception ex)
            {
                ModChannel.Fail($"ModChannel handlers could not be registered at {trigger}. {ex}");
            }
        }
    }
}
