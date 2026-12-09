namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: Decides how saved dealer cash is restored during load.
    /// <c>Dealer.SetCash</c> is a server RPC without RunLocally, so FishNet drops it with only a warning while the
    /// dealer's NetworkObject is not client-initialized. Custom NPCs are spawned after their save data is loaded,
    /// so their cash is written locally first and sent again once the dealer is client-initialized (SetCash is dropped before that).
    /// </summary>
    internal static class DealerCashRestorePolicy
    {
        /// <summary>Cash below this counts as empty: the value the dealer has when the restore was dropped.</summary>
        internal const float EmptyCashThreshold = 0.01f;

        /// <summary>How long the post-spawn restore waits for the dealer to become client-initialized.</summary>
        internal const float SpawnWaitTimeoutSeconds = 60f;

        /// <summary>True when the SetCash RPC can be sent now instead of being dropped by FishNet.</summary>
        internal static bool CanSendRpcNow(bool isClientInitialized) => isClientInitialized;

        /// <summary>True when a post-spawn send is worth scheduling at all.</summary>
        internal static bool NeedsDeferredRestore(float savedCash) => savedCash >= EmptyCashThreshold;

        /// <summary>True when the local pre-spawn write left the saved value on the dealer.</summary>
        internal static bool LocalWriteLanded(float savedCash, float currentCash) =>
            System.Math.Abs(currentCash - savedCash) < EmptyCashThreshold;

        /// <summary>
        /// The cash sent through SetCash once the dealer is spawned. Cash the dealer holds by then (kept from the local
        /// write or earned meanwhile) is sent as it is, which also refreshes the collect-cash dialogue the pre-spawn
        /// write could not update; an empty dealer gets the saved value.
        /// </summary>
        internal static float CashAfterSpawn(float savedCash, float currentCash) =>
            currentCash >= EmptyCashThreshold ? currentCash : savedCash;
    }
}
