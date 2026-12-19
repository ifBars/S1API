#if IL2CPPMELON
using S1Delivery = Il2CppScheduleOne.UI.Phone.Delivery;
using S1DeliveryModel = Il2CppScheduleOne.Delivery;
using S1Economy = Il2CppScheduleOne.Economy;
using S1Shop = Il2CppScheduleOne.UI.Shop;
#elif MONOMELON
using S1Delivery = ScheduleOne.UI.Phone.Delivery;
using S1DeliveryModel = ScheduleOne.Delivery;
using S1Economy = ScheduleOne.Economy;
using S1Shop = ScheduleOne.UI.Shop;
#endif

using System;
using S1API.Entities.Supplier;
using S1API.Internal.Deliveries;
using S1API.Internal.Entities.Suppliers;
using S1API.Internal.Patches;
using S1API.Internal.Utils;
using S1API.Logging;
using UnityEngine;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// Coordinates supplier lifecycle services without owning their implementation details.
    /// </summary>
    internal static class SupplierRuntimeCoordinator
    {
        private static readonly Log Logger = new Log("SupplierRuntimeCoordinator");
        private static readonly SupplierSetupFailures SetupFailures = new SupplierSetupFailures();

        internal static bool DeliveryPrefabsReadyForLocalProcess =>
            SupplierDeliveryVehicleRuntime.PrefabsReadyForLocalProcess;

        internal static void EnsurePrefabInfrastructure(GameObject prefabRoot)
        {
            if (prefabRoot == null)
                throw new ArgumentNullException(nameof(prefabRoot));

            SupplierMeetingRuntime.EnsurePrefab(prefabRoot);
            SupplierStashRuntime.EnsurePrefab(prefabRoot);
        }

        /// <summary>
        /// Finalizes identity-dependent prefab resources after ConfigurePrefab has assigned the NPC ID.
        /// </summary>
        internal static bool FinalizePrefabInfrastructure(GameObject prefabRoot, string? explicitId = null)
        {
            if (prefabRoot == null)
                return false;

            string stableId = SupplierRuntimeIds.ResolveStableId(prefabRoot, explicitId);
            SupplierStashRuntime.FinalizePrefab(prefabRoot, stableId);
            return SupplierDeliveryVehicleRuntime.RegisterSupplier(prefabRoot, stableId);
        }

        internal static bool EnsureAllDeliveryPrefabsRegistered()
        {
            return SupplierDeliveryVehicleRuntime.EnsureAllPrefabsRegistered();
        }

        internal static void BindPrefabInfrastructure(S1Economy.Supplier supplier)
        {
            if (supplier == null)
                throw new ArgumentNullException(nameof(supplier));

            SupplierStashRuntime.BindPrefab(supplier);
            SupplierShopRuntime.ClearDonorReference(supplier);
        }

        /// <summary>
        /// Prepares supplier infrastructure before network spawn. A failure here is not final:
        /// native Supplier.Start retries the setup and owns the failure handling.
        /// </summary>
        internal static bool EnsureReady(
            S1Economy.Supplier supplier,
            string supplierId,
            SupplierDataBuilder.SupplierConfigData? config)
        {
            if (supplier == null || SetupFailures.IsFailed(supplier.GetInstanceID()))
                return false;

            string? failure = TryPrepare(supplier, supplierId, config);
            if (failure == null)
                return true;

            Logger.Debug(
                $"Supplier '{supplierId ?? supplier.name}' is not ready before network spawn ({failure}); setup is retried before native Supplier.Start.");
            return false;
        }

        /// <summary>
        /// Prepares supplier infrastructure immediately before native Supplier.Start.
        /// </summary>
        /// <returns>Whether native Supplier.Start may run. A failed supplier is disabled and reported once.</returns>
        internal static bool PrepareNativeStart(
            S1Economy.Supplier supplier,
            string supplierId,
            SupplierDataBuilder.SupplierConfigData? config)
        {
            if (supplier == null || SetupFailures.IsFailed(supplier.GetInstanceID()))
                return false;

            string? failure = TryPrepare(supplier, supplierId, config);
            if (failure == null)
                return true;

            FailNativeStart(supplier, supplierId, failure);
            return false;
        }

        /// <summary>
        /// Disables a supplier whose native Start is skipped so it does not keep partial supplier state.
        /// </summary>
        internal static void FailNativeStart(
            S1Economy.Supplier supplier,
            string supplierId,
            string reason)
        {
            if (supplier == null)
                return;

            string? error = SetupFailures.Record(
                supplier.GetInstanceID(),
                supplierId ?? supplier.name,
                reason,
                () => RollBackFailedSetup(supplier));
            if (error != null)
                Logger.Error(error);
        }

        private static string? TryPrepare(
            S1Economy.Supplier supplier,
            string supplierId,
            SupplierDataBuilder.SupplierConfigData? config)
        {
            try
            {
                string stableId = SupplierRuntimeIds.ResolveStableId(
                    supplier.gameObject,
                    config?.PersistentId ?? supplierId);
                string? deadDropGuid = config?.StashDeadDropGuid;

                // Reject a missing or already reserved dead drop before creating anything,
                // so the common configuration error leaves nothing to undo.
                SupplierStashRuntime.ValidateBinding(supplier, deadDropGuid);
                bool meetingReady = SupplierMeetingRuntime.EnsureSelected(supplier);
                S1Shop.ShopInterface? shop = meetingReady
                    ? SupplierShopRuntime.Ensure(supplier, stableId, config)
                    : null;
                bool vehicleReady = shop != null
                                    && SupplierDeliveryVehicleRuntime.Ensure(supplier, shop, stableId);

                // These steps change the NPC's dialogue and the bound dead drop, so they run only
                // once every other service is ready.
                bool meetingDialogueReady = vehicleReady
                                            && SupplierMeetingRuntime.PrepareNativeStartDialogue(supplier);
                if (meetingDialogueReady)
                    SupplierStashRuntime.Bind(supplier, stableId, deadDropGuid);

                string? missing = SupplierSetupFailures.FirstMissing(
                    meetingReady,
                    shop != null,
                    vehicleReady,
                    meetingDialogueReady,
                    supplier.Stash?.Storage != null);
                if (missing != null)
                    return missing;

                SupplierStashRuntime.SchedulePlacement(supplier, deadDropGuid);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        private static void RollBackFailedSetup(S1Economy.Supplier supplier)
        {
            // Native Supplier.Start deactivates the reserved meeting action. When Start is skipped
            // it stays scheduled all day, clears the NPC's dialogue override and enables the
            // donor prefab's first greeting and choice. Disable also silences the donor's
            // dialogue entries, matching an idle started supplier.
            SupplierMeetingRuntime.Disable(supplier);

            // Release the shop and vehicle S1API may have created before the failing step.
            // The stash is left alone: a dead drop is bound only after every other step succeeds,
            // and the generated stash keeps any saved contents reachable.
            bool ownedShop = SupplierRuntimeIds.IsOwnedShop(supplier.Shop);
            ReleaseShopAndVehicle(supplier);
            if (ownedShop)
                supplier.Shop = null;
        }

        private static void ReleaseShopAndVehicle(S1Economy.Supplier supplier)
        {
            SupplierDeliveryStatusDisplayRecovery.CleanupShop(supplier.Shop?.ShopName);
            SupplierDeliveryUiBridge.CleanupShop(supplier.Shop);
            SupplierDeliveryVehicleRuntime.CleanupSupplier(supplier);
            SupplierShopRuntime.CleanupSupplier(supplier);
        }

        internal static bool IsOwnedShop(S1Shop.ShopInterface? shop)
        {
            return SupplierRuntimeIds.IsOwnedShop(shop);
        }

        internal static bool EnsureDeliveryEntry(
            S1Delivery.DeliveryApp app,
            S1Shop.ShopInterface shop,
            bool available)
        {
            return SupplierDeliveryUiBridge.EnsureEntry(app, shop, available);
        }

        internal static bool TryDeferDeliveryStatusDisplay(
            S1Delivery.DeliveryApp app,
            S1DeliveryModel.DeliveryInstance delivery)
        {
            return SupplierDeliveryStatusDisplayRecovery.TryDefer(app, delivery);
        }

        internal static bool TryInitializeGeneratedStash(S1Economy.SupplierStash stash)
        {
            return SupplierStashRuntime.TryInitialize(stash);
        }

        internal static void ReconcileDeliveryUnlock(S1Economy.Supplier supplier)
        {
            if (supplier == null
                || SetupFailures.IsFailed(supplier.GetInstanceID())
                || supplier.RelationData == null)
                return;

            SupplierDeliveryUnlockAction action = SupplierDeliveryUnlockPolicy.Resolve(
                supplier.IsServerInitialized,
                supplier.RelationData.RelationDelta,
                supplier.DeliveriesEnabled,
                NPCPatches.FindWrapperForS1Npc(supplier)?.RelationshipLoadedFromSave == true);
            if (action == SupplierDeliveryUnlockAction.None)
                return;

            try
            {
                const System.Reflection.BindingFlags flags =
                    System.Reflection.BindingFlags.Public
                    | System.Reflection.BindingFlags.NonPublic
                    | System.Reflection.BindingFlags.Instance;

                // EnableDeliveries(null) is what the native load path runs; RelationshipChange also
                // sends the "deliveries unlocked" message when the game is not loading.
                if (action == SupplierDeliveryUnlockAction.RestoreSilently)
                {
                    var method = ReflectionUtils.GetMethod(supplier.GetType(), "EnableDeliveries", flags);
                    method?.Invoke(supplier, new object?[] { null });
                }
                else
                {
                    var method = ReflectionUtils.GetMethod(supplier.GetType(), "RelationshipChange", flags);
                    method?.Invoke(supplier, new object[] { 0f });
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"Failed to restore delivery availability for supplier '{supplier.ID}': {ex.Message}");
            }
        }

        internal static void ReconcileMeetingDialogue(
            S1Economy.Supplier supplier,
            bool visible)
        {
            // A failed supplier never bound its meeting dialogue entries; leave the NPC's dialogue alone.
            if (supplier == null || SetupFailures.IsFailed(supplier.GetInstanceID()))
                return;

            bool active = SupplierMeetingDialoguePolicy.ShouldActivate(
                visible,
                supplier.Status == S1Economy.Supplier.ESupplierStatus.Meeting);
            if (!SupplierMeetingRuntime.SetDialogueActive(supplier, active)
                && active)
            {
                Logger.Warning(
                    $"Supplier '{supplier.ID}' entered a meeting without a bound shop dialogue choice.");
            }
        }

        internal static void CleanupSupplier(S1Economy.Supplier supplier)
        {
            if (supplier == null)
                return;

            SetupFailures.Forget(supplier.GetInstanceID());
            ReleaseShopAndVehicle(supplier);
            SupplierStashRuntime.CleanupSupplier(supplier);
        }

        internal static void CleanupForSceneChange()
        {
            SetupFailures.Clear();
            SupplierDeliveryRecovery.Reset();
            DeliveryEventBridge.Reset();
            SupplierStashPersistenceRuntime.ClearPending();
            SupplierDeliveryStatusDisplayRecovery.Reset();
            SupplierDeliveryUiBridge.CleanupForSceneChange();
            SupplierDeliveryVehicleRuntime.CleanupForSceneChange();
            SupplierShopRuntime.CleanupForSceneChange();
            SupplierStashRuntime.CleanupForSceneChange();
        }
    }
}
