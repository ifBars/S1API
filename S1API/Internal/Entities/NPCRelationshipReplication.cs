#if IL2CPPMELON
using S1NPCs = Il2CppScheduleOne.NPCs;
using FishNetInstanceFinder = Il2CppFishNet.InstanceFinder;
#elif MONOMELON
using S1NPCs = ScheduleOne.NPCs;
using FishNetInstanceFinder = FishNet.InstanceFinder;
#endif
using S1API.Logging;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// Sends relationship state that the server set after a custom NPC spawned to the clients
    /// that already observe it.
    /// </summary>
    /// <remarks>
    /// Native <c>NPC.OnSpawnServer</c> sends relationship data to each new observer only when the
    /// NPC is unlocked at that moment. S1API applies relationship defaults after the spawn, so a
    /// client that was connected before the host loaded the save has already been skipped by
    /// then. Clients that start observing later still use the native path.
    /// </remarks>
    internal static class NPCRelationshipReplication
    {
        private static readonly Log Logger = new Log("NPCRelationshipReplication");

        internal readonly struct State
        {
            internal State(bool unlocked, float relationDelta)
            {
                Unlocked = unlocked;
                RelationDelta = relationDelta;
            }

            internal bool Unlocked { get; }

            internal float RelationDelta { get; }

            internal static State Of(S1NPCs.NPC? npc) =>
                npc?.RelationData == null
                    ? default
                    : new State(npc.RelationData.Unlocked, npc.RelationData.RelationDelta);
        }

        internal static bool ShouldSendToObservers(bool isServer, bool isSpawned, State before, State after) =>
            isServer &&
            isSpawned &&
            (before.Unlocked != after.Unlocked || !before.RelationDelta.Equals(after.RelationDelta));

        /// <summary>
        /// Sends the NPC's current relationship state to every remote client that observes it,
        /// if applying defaults changed that state.
        /// </summary>
        internal static void SendChangesToObservers(S1NPCs.NPC npc, State before)
        {
            if (npc == null)
                return;

            var networkObject = npc.NetworkObject;
            var networkManager = FishNetInstanceFinder.NetworkManager;
            var after = State.Of(npc);
            if (!ShouldSendToObservers(
                    networkManager != null && networkManager.IsServer,
                    networkObject != null && networkObject.IsSpawned,
                    before,
                    after))
            {
                return;
            }

            var observers = networkObject!.Observers;
            if (observers == null)
                return;

            int sent = 0;
            foreach (var pair in networkManager!.ServerManager.Clients)
            {
                var connection = pair.Value;
                if (connection == null || connection.IsLocalClient || !connection.IsActive ||
                    !observers.Contains(connection))
                {
                    continue;
                }

                npc.ReceiveRelationshipData(connection, after.RelationDelta, after.Unlocked);
                sent++;
            }

            if (sent > 0)
                Logger.Debug($"Sent relationship defaults for '{npc.ID}' (unlocked={after.Unlocked}) to {sent} observing client(s).");
        }
    }
}
