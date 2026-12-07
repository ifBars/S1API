#if IL2CPPMELON
using S1Delivery = Il2CppScheduleOne.Delivery;
using S1Vehicles = Il2CppScheduleOne.Vehicles;
#elif MONOMELON
using S1Delivery = ScheduleOne.Delivery;
using S1Vehicles = ScheduleOne.Vehicles;
#endif

using HarmonyLib;
using S1API.Internal.Deliveries;
using S1API.Internal.Utils;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// Observes native loading-dock transitions without replacing their behavior.
    /// </summary>
    [HarmonyPatch(typeof(S1Delivery.LoadingDock))]
    internal static class LoadingDockPatches
    {
        [HarmonyPatch("SetOccupant")]
        [HarmonyPrefix]
        private static void SetOccupantPrefix(
            S1Delivery.LoadingDock __instance,
            out S1Vehicles.LandVehicle? __state)
        {
            __state = __instance.DynamicOccupant;
        }

        [HarmonyPatch("SetOccupant")]
        [HarmonyPostfix]
        private static void SetOccupantPostfix(
            S1Delivery.LoadingDock __instance,
            S1Vehicles.LandVehicle? __state)
        {
            LoadingDockEventBridge.NotifyDynamicOccupantChanged(
                __instance,
                __state,
                __instance.DynamicOccupant);
        }

#if MONOMELON
        [HarmonyPatch(nameof(S1Delivery.LoadingDock.SetStaticOccupant))]
        [HarmonyPrefix]
        private static void SetStaticOccupantPrefix(
            S1Delivery.LoadingDock __instance,
            out S1Vehicles.LandVehicle? __state)
        {
            __state = __instance.StaticOccupant;
        }

        [HarmonyPatch(nameof(S1Delivery.LoadingDock.SetStaticOccupant))]
        [HarmonyPostfix]
        private static void SetStaticOccupantPostfix(
            S1Delivery.LoadingDock __instance,
            S1Vehicles.LandVehicle? __state)
        {
            LoadingDockEventBridge.NotifyStaticOccupantChanged(
                __instance,
                __state,
                __instance.StaticOccupant);
        }
#else
        // LoadingDock.SetStaticOccupant cannot be patched on IL2CPP: its native code is shared with unrelated
        // setters, and a call through the shared code kills the process inside the Il2CppInterop trampoline
        // (Il2CppObjectPool.Get -> il2cpp_object_get_class) before any patch method runs. The vehicle only changes
        // in DeliveryVehicle.Activate/Deactivate and in RefreshOccupant, so the change is read from the dock's
        // 1 s RefreshOccupant tick instead. That method takes no arguments, so there is nothing for the trampoline
        // to misread; the class guard covers a call made through shared code.
        [HarmonyPatch("RefreshOccupant")]
        [HarmonyPostfix]
        private static void RefreshOccupantPostfix(S1Delivery.LoadingDock __instance)
        {
            if (!FoldedCodeGuard.IsInstanceOf<S1Delivery.LoadingDock>(__instance))
                return;

            LoadingDockEventBridge.ObserveStaticOccupant(__instance);
        }
#endif

        [HarmonyPatch(nameof(S1Delivery.LoadingDock.IsAcceptingItems), MethodType.Setter)]
        [HarmonyPrefix]
        private static void SetAcceptingItemsPrefix(
            S1Delivery.LoadingDock __instance,
            out bool __state)
        {
            __state = __instance.IsAcceptingItems;
        }

        [HarmonyPatch(nameof(S1Delivery.LoadingDock.IsAcceptingItems), MethodType.Setter)]
        [HarmonyPostfix]
        private static void SetAcceptingItemsPostfix(
            S1Delivery.LoadingDock __instance,
            bool __state)
        {
            LoadingDockEventBridge.NotifyAcceptingItemsChanged(
                __instance,
                __state,
                __instance.IsAcceptingItems);
        }
    }
}
