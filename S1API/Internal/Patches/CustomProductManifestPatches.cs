#if IL2CPPMELON
using S1Connection = Il2CppFishNet.Connection.NetworkConnection;
using S1Persistence = Il2CppScheduleOne.Persistence;
using S1Player = Il2CppScheduleOne.PlayerScripts.Player;
#elif MONOMELON
using S1Connection = FishNet.Connection.NetworkConnection;
using S1Persistence = ScheduleOne.Persistence;
using S1Player = ScheduleOne.PlayerScripts.Player;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using S1API.Internal.Products;

namespace S1API.Internal.Patches
{
    /// <summary>INTERNAL: Starts and stops custom-product manifest handshakes with native loading.</summary>
    [HarmonyPatch]
    internal static class CustomProductManifestLoadPatches
    {
        /// <remarks>
        /// Game 0.4.8 has two overloads, <c>StartGame(SaveInfo, bool useTugboat)</c> and
        /// <c>StartGame(SaveInfo, bool, bool)</c>, so a lookup by name alone is ambiguous and the whole patch class
        /// fails. Every declared overload is patched. When one overload calls the other, the session starts twice
        /// before anything is sent, which leaves one fresh session.
        /// </remarks>
        [HarmonyPatch]
        private static class StartGamePatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var found = AccessTools.GetDeclaredMethods(typeof(S1Persistence.LoadManager))
                    .Where(m => m.Name == nameof(S1Persistence.LoadManager.StartGame))
                    .Cast<MethodBase>()
                    .ToList();
                if (found.Count == 0)
                    throw new MissingMethodException(typeof(S1Persistence.LoadManager).FullName, nameof(S1Persistence.LoadManager.StartGame));
                return found;
            }

            private static void Prefix()
            {
                CustomProductManifestRuntime.BeginHostSession();
            }
        }

        /// <remarks>
        /// Game 0.4.8 replaced <c>LoadAsClient</c> with <c>JoinGame(string)</c>. This is a postfix because
        /// <c>JoinGame</c> first exits a loaded game synchronously, and the exit ends any session started before it.
        /// The load coroutine reaches the network only after its first yield, so the session is open in time.
        /// </remarks>
        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.JoinGame))]
        [HarmonyPostfix]
        private static void JoinGamePostfix()
        {
            CustomProductManifestRuntime.BeginClientSession();
        }

        /// <remarks>
        /// Game 0.4.8 has public <c>ExitToMenu(bool)</c> and <c>ExitToMenuAndLoadSave</c>, which both call this
        /// private overload, so patching it alone covers every exit and avoids an ambiguous name lookup.
        /// </remarks>
        [HarmonyPatch(
            typeof(S1Persistence.LoadManager),
            "ExitToMenu",
            new[] { typeof(S1Persistence.SaveInfo), typeof(bool) })]
        [HarmonyPrefix]
        private static void ExitToMenuPrefix()
        {
            CustomProductManifestRuntime.EndHostSession();
            CustomProductManifestRuntime.EndClientSession();
        }

        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.Update))]
        [HarmonyPostfix]
        private static void UpdatePostfix()
        {
            CustomProductManifestRuntime.Tick();
        }
    }

    /// <summary>INTERNAL: Prevents client inventory deserialization before manifest validation.</summary>
    [HarmonyPatch]
    internal static class CustomProductManifestPlayerPatches
    {
        [HarmonyPatch]
        private static class RequestPlayerDataPatch
        {
            private static MethodBase TargetMethod() =>
                AccessTools.DeclaredMethod(
                    typeof(S1Player),
                    "RequestPlayerData_Server") ??
                throw new MissingMethodException(
                    typeof(S1Player).FullName,
                    "RequestPlayerData_Server");

            private static bool Prefix(
                S1Player __instance,
                string playerCode,
                bool isHost,
                MethodBase __originalMethod)
            {
                return CustomProductManifestRuntime.AuthorizeClientPlayerDataRequest(
                    () => __originalMethod.Invoke(
                        __instance,
                        new object[] { playerCode, isHost }));
            }
        }

        [HarmonyPatch]
        private static class SetPlayerDataPatch
        {
            private static MethodBase TargetMethod() =>
                AccessTools.DeclaredMethod(
                    typeof(S1Player),
                    "SetPlayerData_Client") ??
                throw new MissingMethodException(
                    typeof(S1Player).FullName,
                    "SetPlayerData_Client");

            private static bool Prefix(
                object __instance,
                object[] __args,
                MethodBase __originalMethod)
            {
                if (__args.Length == 0 || !(__args[0] is S1Connection connection))
                    return true;

                return CustomProductManifestRuntime.AuthorizeHostPlayerData(
                    __instance,
                    connection,
                    __args,
                    __originalMethod);
            }
        }
    }
}
