#if IL2CPPMELON
using S1Persistence = Il2CppScheduleOne.Persistence;
#elif MONOMELON
using S1Persistence = ScheduleOne.Persistence;
#endif

using HarmonyLib;
using S1API.Internal.Networking;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Registers the <c>ModChannel</c> broadcast handlers when a save starts or a client joins, so
    /// messages from the other side find a handler before the first local send. S1DedicatedServers skips both
    /// methods; <c>ModChannel</c> also registers from <c>GameLifecycle.OnPreLoad</c> for that path.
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

        private static void Register(string trigger) =>
            ModChannelTransport.RegisterForSession(trigger);
    }
}
