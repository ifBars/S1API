#if IL2CPPMELON
using S1DevUtilities = Il2CppScheduleOne.DevUtilities;
using S1Messaging = Il2CppScheduleOne.Messaging;
using S1NPCs = Il2CppScheduleOne.NPCs;
using S1Datas = Il2CppScheduleOne.Persistence.Datas;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ConversationRegistry = Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppScheduleOne.Messaging.MSGConversation>;
#else
using S1DevUtilities = ScheduleOne.DevUtilities;
using S1Messaging = ScheduleOne.Messaging;
using S1NPCs = ScheduleOne.NPCs;
using S1Datas = ScheduleOne.Persistence.Datas;
using ConversationRegistry = System.Collections.Generic.Dictionary<string, ScheduleOne.Messaging.MSGConversation>;
#endif
using System;
using System.Collections;
using S1API.Internal.Utils;

namespace S1API.Internal.Entities
{
    internal static class NPCConversationLifecycle
    {
        // Never matches the native "messageconversation_<objectId>" IDs.
        internal const string UnspawnedIdPrefix = "s1api_unspawned_conversation_";

        internal static IEnumerator RebindWhenSpawned(S1NPCs.NPC npc)
        {
            // Client Start can precede FishNet assigning the final object ID.
            while (npc != null && npc.NetworkObject != null && !npc.NetworkObject.IsSpawned)
                yield return null;

            if (npc == null)
                yield break;

            try
            {
                RebindAfterSpawn(npc);
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning($"[NPC] Could not rebind client conversation for '{npc.ID}': {ex.Message}");
            }
        }

        internal static void RebindAfterSpawn(S1NPCs.NPC npc)
        {
            var conversation = npc.MSGConversation;
            if (conversation == null || !IsSpawned(npc))
                return;

            // Construction can create a conversation before FishNet assigns an object ID.
            // Keep its UI, history and subscriptions, but use the ID native Awake would assign.
            string spawnedId = "messageconversation_" + npc.NetworkObject.ObjectId;

            var registry = GetRegistry();
            if (registry != null)
                RebindConversation(conversation, registry, spawnedId);
        }

        /// <summary>
        /// Gives the conversation of an NPC that FishNet has not spawned yet an ID that no other
        /// conversation uses, until <see cref="RebindAfterSpawn"/> moves it to the native ID.
        /// </summary>
        /// <remarks>
        /// Native code builds the ID from the object ID, which is the same placeholder for every
        /// unspawned NPC. Networked conversation calls such as <c>ShowResponses</c> (called by
        /// <c>MSGConversation.Load</c>) and <c>SendMessage</c> look the conversation up by that ID,
        /// so with a shared placeholder they act on whichever contact registered it first.
        /// </remarks>
        internal static void ReserveUnspawnedId(S1NPCs.NPC npc)
        {
            var conversation = npc.MSGConversation;
            if (conversation == null || IsSpawned(npc))
                return;

            var registry = GetRegistry();
            if (registry != null)
                RebindConversation(conversation, registry, GetUnspawnedId(npc.ID, npc.GetInstanceID()));
        }

        internal static string GetUnspawnedId(string npcId, int instanceId) =>
            UnspawnedIdPrefix + npcId + "_" + instanceId;

        private static bool IsSpawned(S1NPCs.NPC npc) =>
            npc.NetworkObject != null && npc.NetworkObject.IsSpawned;

        private static ConversationRegistry? GetRegistry()
        {
            var manager = S1DevUtilities.NetworkSingleton<S1Messaging.MessagingManager>.Instance;
            if (manager == null)
                return null;

#if IL2CPPMELON
            var registry = manager._senderIdConversationMap;
#else
            var registry = ReflectionUtils.TryGetFieldOrProperty(manager, "_senderIdConversationMap")
                as ConversationRegistry;
#endif
            if (registry == null)
                throw new InvalidOperationException("The native messaging registry is unavailable.");

            return registry;
        }

        /// <summary>
        /// Returns <paramref name="saved"/> with the messages of <paramref name="later"/> appended, keeping the
        /// saved order and position. The newer conversation decides read state, visibility and responses.
        /// </summary>
        internal static S1Datas.MSGConversationData AppendLaterMessages(
            S1Datas.MSGConversationData saved,
            S1Datas.MSGConversationData? later)
        {
            if (later?.MessageHistory == null || later.MessageHistory.Length == 0)
                return saved;

#if IL2CPPMELON
            var merged = NPCSavedConversationPolicy.AppendLaterMessages(
                ToManaged(saved.MessageHistory),
                ToManaged(later.MessageHistory));
            var history = new Il2CppReferenceArray<S1Datas.TextMessageData>(merged);
#else
            var history = NPCSavedConversationPolicy.AppendLaterMessages(saved.MessageHistory, later.MessageHistory);
#endif
            var responses = later.ActiveResponses != null && later.ActiveResponses.Length > 0
                ? later.ActiveResponses
                : saved.ActiveResponses;

            return new S1Datas.MSGConversationData(
                saved.ConversationIndex,
                saved.Read && later.Read,
                history,
                responses,
                saved.IsHidden && later.IsHidden);
        }

#if IL2CPPMELON
        private static S1Datas.TextMessageData[] ToManaged(Il2CppReferenceArray<S1Datas.TextMessageData>? source)
        {
            if (source == null)
                return Array.Empty<S1Datas.TextMessageData>();

            var result = new S1Datas.TextMessageData[source.Length];
            for (int i = 0; i < source.Length; i++)
                result[i] = source[i];
            return result;
        }
#endif

        internal static void RebindConversation(
            S1Messaging.MSGConversation conversation,
            ConversationRegistry registry,
            string spawnedId)
        {
            string previousId = conversation.ConversationId;
            if (registry.TryGetValue(spawnedId, out var current) && !conversation.Equals(current))
                throw new InvalidOperationException($"A different conversation is already registered for '{spawnedId}'.");

            if (string.Equals(previousId, spawnedId, StringComparison.Ordinal))
            {
                if (current == null)
                    registry[spawnedId] = conversation;
                return;
            }

            if (!ReflectionUtils.TrySetFieldOrProperty(conversation, nameof(conversation.ConversationId), spawnedId))
                throw new InvalidOperationException("Could not update the conversation's native network ID.");

            // Several unspawned contacts can share the native placeholder ID. Never
            // remove another contact's registration while moving this conversation.
            if (registry.TryGetValue(previousId, out var previous) && conversation.Equals(previous))
                registry.Remove(previousId);
            registry[spawnedId] = conversation;
        }
    }
}
