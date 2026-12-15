using HarmonyLib;
using S1API.Internal.Vehicles;

#if IL2CPPMELON
using S1Datas = Il2CppScheduleOne.Persistence.Datas;
using S1Vehicles = Il2CppScheduleOne.Vehicles;
#else
using S1Datas = ScheduleOne.Persistence.Datas;
using S1Vehicles = ScheduleOne.Vehicles;
#endif

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Hands the vehicle types registered through <c>VehicleRegistry.RegisterType</c> to each new
    /// vehicle manager, before the save's vehicles load by code.
    /// </summary>
    [HarmonyPatch(typeof(S1Vehicles.VehicleManager), nameof(S1Vehicles.VehicleManager.Awake))]
    internal static class VehicleTypePatches
    {
        [HarmonyPostfix]
        private static void Postfix(S1Vehicles.VehicleManager __instance)
        {
            VehicleTypeRuntime.Apply(__instance);
        }
    }

    /// <summary>
    /// INTERNAL: Returns the name a registered vehicle type sets. Since game 0.4.8 the getter reads a
    /// <c>LocalizedString</c> that the clone shares with its base vehicle, and every spawned copy has its own instance,
    /// so the name is looked up by vehicle code.
    /// </summary>
    [HarmonyPatch(typeof(S1Vehicles.LandVehicle), nameof(S1Vehicles.LandVehicle.VehicleName), MethodType.Getter)]
    internal static class VehicleNamePatches
    {
        [HarmonyPrefix]
        private static bool Prefix(S1Vehicles.LandVehicle __instance, ref string __result)
        {
            if (!VehicleTypeRuntime.TryGetDisplayName(__instance.VehicleCode, out var name))
                return true;
            __result = name;
            return false;
        }
    }

    /// <summary>
    /// INTERNAL: Skips a saved vehicle whose code no vehicle prefab has, for example after the mod that registered
    /// the type was removed. Vanilla throws there, which ends the loop in <c>VehiclesLoader.Load</c> and drops every
    /// vehicle after it.
    /// </summary>
    [HarmonyPatch(typeof(S1Vehicles.VehicleManager), nameof(S1Vehicles.VehicleManager.SpawnAndLoadVehicle))]
    internal static class VehicleSpawnAndLoadPatches
    {
        [HarmonyPrefix]
        private static bool Prefix(S1Vehicles.VehicleManager __instance, S1Datas.VehicleData data, ref S1Vehicles.LandVehicle? __result)
        {
            string? code = data?.VehicleCode;
            if (!string.IsNullOrEmpty(code) && __instance.GetVehiclePrefab(code!) != null)
                return true;

            VehicleTypeRuntime.WarnUnknownSavedCode(code);
            __result = null;
            return false;
        }
    }
}
