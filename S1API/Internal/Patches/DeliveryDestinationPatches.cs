#if IL2CPPMELON
using S1Delivery = Il2CppScheduleOne.Delivery;
using S1DeliveryUi = Il2CppScheduleOne.UI.Phone.Delivery;
using S1Property = Il2CppScheduleOne.Property;
using S1PropertyList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Property.Property>;
#elif MONOMELON
using S1Delivery = ScheduleOne.Delivery;
using S1DeliveryUi = ScheduleOne.UI.Phone.Delivery;
using S1Property = ScheduleOne.Property;
using S1PropertyList = System.Collections.Generic.List<ScheduleOne.Property.Property>;
#endif

using System;
using HarmonyLib;
using S1API.Internal.Deliveries;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// Connects the delivery app's destination and dock lists, the order button, the loading bay check and the van
    /// fill to <see cref="DeliveryDestinationRuntime"/>. Arrival holds and missing docks run through the bay check;
    /// the arrival guard for a delivery saved as arrived runs in <see cref="DeliveryPatches"/>.
    /// </summary>
    [HarmonyPatch]
    internal static class DeliveryDestinationPatches
    {
        private static readonly Logging.Log Logger = new Logging.Log("DeliveryDestinationPatches");

        [HarmonyPatch(typeof(S1DeliveryUi.DeliveryShop), "GetPotentialDestinations")]
        [HarmonyPostfix]
        private static void GetPotentialDestinationsPostfix(S1DeliveryUi.DeliveryShop __instance, S1PropertyList __result)
        {
            try
            {
                DeliveryDestinationRuntime.AppendDestinations(__result, __instance);
            }
            catch (Exception ex)
            {
                Logger.Error($"Registered delivery destinations could not be added to the delivery app: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1DeliveryUi.DeliveryShop), nameof(S1DeliveryUi.DeliveryShop.RefreshDestinationUI))]
        [HarmonyPrefix]
        private static void RefreshDestinationUIPrefix() => DeliveryDestinationRuntime.BeginDestinationUiRefresh();

        /// <summary>Runs also when vanilla threw, so the refresh counter always goes back down.</summary>
        [HarmonyPatch(typeof(S1DeliveryUi.DeliveryShop), nameof(S1DeliveryUi.DeliveryShop.RefreshDestinationUI))]
        [HarmonyFinalizer]
        private static Exception? RefreshDestinationUIFinalizer(Exception? __exception)
        {
            DeliveryDestinationRuntime.EndDestinationUiRefresh();
            return __exception;
        }

        [HarmonyPatch(typeof(S1DeliveryUi.DeliveryShop), nameof(S1DeliveryUi.DeliveryShop.RefreshLoadingDockUI))]
        [HarmonyPrefix]
        private static void RefreshLoadingDockUIPrefix() => DeliveryDestinationRuntime.BeginDockUiRefresh();

        /// <summary>Runs also when vanilla threw, so the refresh counter always goes back down.</summary>
        [HarmonyPatch(typeof(S1DeliveryUi.DeliveryShop), nameof(S1DeliveryUi.DeliveryShop.RefreshLoadingDockUI))]
        [HarmonyFinalizer]
        private static Exception? RefreshLoadingDockUIFinalizer(S1DeliveryUi.DeliveryShop __instance, Exception? __exception)
        {
            try
            {
                DeliveryDestinationRuntime.EndDockUiRefresh(__exception == null ? __instance : null);
            }
            catch (Exception ex)
            {
                Logger.Error($"Reserved loading docks could not be hidden in the delivery app: {ex}");
            }

            return __exception;
        }

        // DeliveryShop.LoadingDockDropdownSelected is not patched: it is a one-line field setter, and in IL2CPP a detour
        // on such a body can also catch other methods with the same native code. EndDockUiRefresh adds a dropdown
        // listener instead.

        [HarmonyPatch(typeof(S1DeliveryUi.DeliveryShop), nameof(S1DeliveryUi.DeliveryShop.SubmitOrder))]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool SubmitOrderPrefix(S1DeliveryUi.DeliveryShop __instance)
        {
            try
            {
                return !DeliveryDestinationRuntime.BlockOrder(__instance);
            }
            catch (Exception ex)
            {
                Logger.Error($"Delivery order dock check failed; vanilla places the order. {ex}");
                return true;
            }
        }

        /// <summary>
        /// The host's delivery tick asks this before it fills the van and sends the arrival, on Mono and IL2CPP alike.
        /// "Busy" keeps the delivery in the vanilla waiting state, which the game syncs, saves and retries each minute.
        /// On a client only the missing-dock guard runs.
        /// </summary>
        [HarmonyPatch(typeof(S1Delivery.DeliveryManager), nameof(S1Delivery.DeliveryManager.IsLoadingBayFree))]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool IsLoadingBayFreePrefix(S1Delivery.DeliveryManager __instance, S1Property.Property destination, int loadingDockIndex, ref bool __result)
        {
            try
            {
                if (!DeliveryDestinationRuntime.BlockBay(__instance, destination, loadingDockIndex))
                    return true;
                __result = false;
                return false;
            }
            catch (Exception ex)
            {
                // Vanilla reads the dock array without a bounds check; it only runs when the index is inside it.
                bool inRange = destination != null && destination.LoadingDocks != null
                    && loadingDockIndex >= 0 && loadingDockIndex < destination.LoadingDocks.Length;
                Logger.Error($"Loading bay check for dock #{loadingDockIndex + 1} failed; {(inRange ? "vanilla runs it" : "the bay counts as busy this minute")}. {ex}");
                if (inRange)
                    return true;
                __result = false;
                return false;
            }
        }

        /// <summary>Keeps the van contents of a delivery that was saved as arrived when it arrives again.</summary>
        [HarmonyPatch(typeof(S1Delivery.DeliveryInstance), nameof(S1Delivery.DeliveryInstance.AddItemsToDeliveryVehicle))]
        [HarmonyPrefix]
        private static bool AddItemsToDeliveryVehiclePrefix(S1Delivery.DeliveryInstance __instance)
        {
            try
            {
                return !DeliveryDestinationRuntime.SkipVanFill(__instance);
            }
            catch (Exception ex)
            {
                Logger.Error($"Van fill check for delivery {__instance?.DeliveryID} failed; vanilla fills the van. {ex}");
                return true;
            }
        }
    }
}
