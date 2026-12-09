namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: Decides how saved dealer cash is restored during load.
    /// <c>Dealer.SetCash</c> is a server RPC without RunLocally, so FishNet drops it with only a warning while the
    /// dealer's NetworkObject is not client-initialized. Custom NPCs are spawned after their save data is loaded,
    /// so their cash is written locally first and sent again once the dealer is server-initialized.
    /// </summary>
    internal static class DealerCashRestorePolicy
    {
        /// <summary>Cash below this counts as empty: the value the dealer has when the restore was dropped.</summary>
        internal const float EmptyCashThreshold = 0.01f;

        /// <summary>How long the post-spawn restore waits for the dealer to become server-initialized.</summary>
        internal const float SpawnWaitTimeoutSeconds = 60f;

        /// <summary>True when the SetCash RPC can be sent now instead of being dropped by FishNet.</summary>
        internal static bool CanSendRpcNow(bool isClientInitialized) => isClientInitialized;

        /// <summary>True when a deferred restore is worth scheduling at all.</summary>
        internal static bool NeedsDeferredRestore(float savedCash) => savedCash >= EmptyCashThreshold;

        /// <summary>
        /// True when the saved cash must be sent again after spawn. Cash the dealer holds by then (kept from the local
        /// write or earned meanwhile) is never overwritten.
        /// </summary>
        internal static bool ShouldReapplyAfterSpawn(float savedCash, float currentCash) =>
            NeedsDeferredRestore(savedCash) && currentCash < EmptyCashThreshold;
    }
}
