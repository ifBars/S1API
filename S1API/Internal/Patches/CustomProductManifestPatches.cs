#if IL2CPPMELON
using S1ClientManager = Il2CppFishNet.Managing.Client.ClientManager;
using S1Connection = Il2CppFishNet.Connection.NetworkConnection;
using S1ServerManager = Il2CppFishNet.Managing.Server.ServerManager;
using S1Transporting = Il2CppFishNet.Transporting;
using S1Persistence = Il2CppScheduleOne.Persistence;
using S1Player = Il2CppScheduleOne.PlayerScripts.Player;
#elif MONOMELON
using S1ClientManager = FishNet.Managing.Client.ClientManager;
using S1Connection = FishNet.Connection.NetworkConnection;
using S1ServerManager = FishNet.Managing.Server.ServerManager;
using S1Transporting = FishNet.Transporting;
using S1Persistence = ScheduleOne.Persistence;
using S1Player = ScheduleOne.PlayerScripts.Player;
#endif

using System;
using System.Reflection;
using HarmonyLib;
using S1API.Internal.Products;

namespace S1API.Internal.Patches
{
    /// <summary>INTERNAL: Starts and stops custom-product manifest handshakes with native loading.</summary>
    [HarmonyPatch]
    internal static class CustomProductManifestLoadPatches
    {
        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.StartGame))]
        [HarmonyPrefix]
        private static void StartGamePrefix(bool __runOriginal)
        {
            if (!__runOriginal) return; // deferred or skipped; the prefix runs again for the real load
            CustomProductManifestRuntime.BeginHostSession();
        }

        /// <remarks>
        /// Game 0.4.8 replaced <c>LoadAsClient</c> with <c>JoinGame(string)</c>. This is a postfix because
        /// <c>JoinGame</c> first exits a loaded game synchronously, and the exit ends any session started before it.
        /// The load coroutine reaches the network only after its first yield, so the session is open in time.
        /// </remarks>
        [HarmonyPatch(typeof(S1Persistence.LoadManager), nameof(S1Persistence.LoadManager.JoinGame))]
        [HarmonyPostfix]
        private static void JoinGamePostfix(bool __runOriginal)
        {
            if (!__runOriginal) return; // deferred or skipped; the patch runs again for the real join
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

    /// <summary>
    /// INTERNAL: Opens manifest sessions for servers and joins that do not go through <c>LoadManager.StartGame</c> or
    /// <c>LoadManager.JoinGame</c>, such as DedicatedServerMod, which runs its own copy of both.
    /// </summary>
    /// <remarks>
    /// FishNet reports every transport start here, however it was started. The server's report comes before the save
    /// is restored, and the client's before the pre-load event and before any broadcast can arrive.
    /// </remarks>
    [HarmonyPatch]
    internal static class CustomProductManifestConnectionPatches
    {
        [HarmonyPatch(typeof(S1ServerManager), "Transport_OnServerConnectionState")]
        [HarmonyPostfix]
        private static void ServerConnectionStatePostfix(S1Transporting.ServerConnectionStateArgs __0)
        {
            if (__0.ConnectionState == S1Transporting.LocalConnectionState.Starting)
                CustomProductManifestRuntime.OnServerTransportStarting();
        }

        [HarmonyPatch(typeof(S1ClientManager), "Transport_OnClientConnectionState")]
        [HarmonyPostfix]
        private static void ClientConnectionStatePostfix(S1Transporting.ClientConnectionStateArgs __0)
        {
            if (__0.ConnectionState == S1Transporting.LocalConnectionState.Starting)
                CustomProductManifestRuntime.OnClientTransportStarting();
        }
    }

    /// <summary>INTERNAL: Prevents client inventory deserialization before manifest validation.</summary>
    [HarmonyPatch]
    internal static class CustomProductManifestPlayerPatches
    {
        /// <remarks>
        /// Holds the local player's data when it arrives instead of when it is requested. IL2CPP inlines the whole
        /// request into <c>Player.OnStartClient</c>, so a patch on <c>RequestPlayerData_Server</c> never runs there.
        /// </remarks>
        [HarmonyPatch]
        internal static class ReceivePlayerDataPatch
        {
            private const string TargetPrefix = "RpcLogic___SetPlayerData_Client_";

            internal static MethodBase TargetMethod() =>
                AccessTools.GetDeclaredMethods(typeof(S1Player))
                    .Find(method => method.Name.StartsWith(TargetPrefix, StringComparison.Ordinal)) ??
                throw new MissingMethodException(
                    typeof(S1Player).FullName,
                    TargetPrefix);

            private static bool Prefix(
                S1Player __instance,
                object[] __args,
                MethodBase __originalMethod)
            {
                if (!__instance.IsOwner)
                    return true;

                object[] arguments = (object[])__args.Clone();
                return CustomProductManifestRuntime.AuthorizeClientPlayerData(
                    () => __originalMethod.Invoke(__instance, arguments));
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
