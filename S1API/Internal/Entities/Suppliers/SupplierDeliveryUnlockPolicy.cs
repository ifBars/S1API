namespace S1API.Internal.Entities.Suppliers
{
    /// <summary>
    /// Decides how a custom supplier's delivery unlock is reconciled after it spawns or loads.
    /// </summary>
    internal static class SupplierDeliveryUnlockPolicy
    {
        /// <summary>
        /// Relationship delta at which the native supplier enables deliveries.
        /// </summary>
        internal const float DeliveriesRelationshipThreshold = 5f;

        internal static SupplierDeliveryUnlockAction Resolve(
            bool isServerInitialized,
            float relationDelta,
            bool deliveriesEnabled,
            bool relationshipLoadedFromSave)
        {
            if (!isServerInitialized
                || deliveriesEnabled
                || relationDelta < DeliveriesRelationshipThreshold)
            {
                return SupplierDeliveryUnlockAction.None;
            }

            // DeliveriesEnabled is not saved. The native load path re-enables it without a message,
            // so a restored supplier must not announce the unlock again.
            return relationshipLoadedFromSave
                ? SupplierDeliveryUnlockAction.RestoreSilently
                : SupplierDeliveryUnlockAction.ApplyNativeUnlock;
        }
    }

    internal enum SupplierDeliveryUnlockAction
    {
        /// <summary>Nothing to reconcile.</summary>
        None,

        /// <summary>Enable deliveries without the native unlock message (saved relationship).</summary>
        RestoreSilently,

        /// <summary>Run the native relationship-change flow, which announces the unlock once.</summary>
        ApplyNativeUnlock
    }
}
