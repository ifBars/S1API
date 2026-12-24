#if IL2CPPMELON
using NativeMoneyManager = Il2CppScheduleOne.Money.MoneyManager;
#elif MONOMELON
using NativeMoneyManager = ScheduleOne.Money.MoneyManager;
#endif

using HarmonyLib;
using S1API.Internal.Money;

namespace S1API.Internal.Patches
{
    [HarmonyPatch(typeof(NativeMoneyManager))]
    internal static class NetworthPatches
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<NativeMoneyManager, float> LastCalculatedNetworth =
            AccessTools.FieldRefAccess<NativeMoneyManager, float>("<LastCalculatedNetworth>k__BackingField");
#endif

        [HarmonyPatch(nameof(NativeMoneyManager.GetNetWorth))]
        [HarmonyPostfix]
        private static void GetNetWorthPostfix(NativeMoneyManager __instance, ref float __result)
        {
            __result = NetworthContributions.Apply(__instance, __result);
#if IL2CPPMELON
            __instance.LastCalculatedNetworth = __result;
#elif MONOMELON
            LastCalculatedNetworth(__instance) = __result;
#endif
        }

        [HarmonyPatch("OnDestroy")]
        [HarmonyPrefix]
        private static void OnDestroyPrefix(NativeMoneyManager __instance)
        {
            NetworthContributions.ClearLegacy(__instance);
        }
    }
}
