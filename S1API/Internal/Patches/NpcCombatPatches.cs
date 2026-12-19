#if (IL2CPPMELON)
using S1NPCs = Il2CppScheduleOne.NPCs;
using S1Combat = Il2CppScheduleOne.Combat;
#elif (MONOMELON)
using S1NPCs = ScheduleOne.NPCs;
using S1Combat = ScheduleOne.Combat;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using S1API.Entities;
using S1API.Internal.Entities;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Raises <see cref="NPC.OnAttackedByPlayer"/>, <see cref="NPC.OnAnyAttackedByPlayer"/> and
    /// <see cref="NPC.OnImpact"/> from the receive-impact RPC logic, which runs on every peer that processes a hit.
    /// </summary>
    [HarmonyPatch]
    internal static class NpcImpactPatches
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1NPCs.NPC, List<int>> ImpactHistory =
            AccessTools.FieldRefAccess<S1NPCs.NPC, List<int>>("impactHistory");
#endif

        /// <summary>Selects the generated receive-impact RPC logic.</summary>
        /// <returns>The unique method matching the name prefix and the impact parameter.</returns>
        internal static MethodBase TargetMethod() =>
            typeof(S1NPCs.NPC)
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Single(method =>
                    method.Name.StartsWith("RpcLogic___ReceiveImpact_", StringComparison.Ordinal)
                    && method.GetParameters().Select(parameter => parameter.ParameterType)
                        .SequenceEqual(new[] { typeof(S1Combat.Impact) }));

        /// <summary>
        /// Raises the attack events for a hit the game will act on, before it applies the damage. The game calls
        /// <c>NPCHealth.NotifyAttackedByPlayer</c> at the same point, so the attack comes before a knockout or death
        /// of the same hit. The state carries the wrapper to the postfix, which raises <see cref="NPC.OnImpact"/>.
        /// </summary>
        [HarmonyPrefix]
        private static void ReceiveImpactPrefix(S1NPCs.NPC __instance, S1Combat.Impact __0, out NPC? __state)
        {
            __state = null;
            try
            {
                if (__0 == null || __instance == null || __instance.NPCData == null)
                    return;
#if IL2CPPMELON
                var history = __instance.impactHistory;
#else
                var history = ImpactHistory(__instance);
#endif
                // The game skips a hit for an NPC that ignores combat impacts and a hit id it already processed.
                if (__instance.NPCData.Behaviour.IgnoreCombatImpacts || history.Contains(__0.ImpactID))
                    return;

                var wrapper = NPCPatches.FindWrapperForS1Npc(__instance);
                __state = wrapper;
                var anyHandlers = NPC.HasAnyAttackedByPlayerHandlers;
                // Without a wrapper and without an OnAny handler nobody can observe the attack.
                if (wrapper == null && !anyHandlers)
                    return;
                if (!__0.IsPlayerImpact(out var nativePlayer) || nativePlayer == null)
                    return;

                var player = NPC.ResolveAttacker(nativePlayer);
                var npc = wrapper;
                if (npc == null)
                {
                    // Only reached with an OnAny handler. A wrapper built here is carried to the postfix too,
                    // so it records LastAttacker and an OnImpact handler added from OnAny sees this hit.
                    npc = NpcWrapperFallback.Resolve(__instance.ID, NPC.Get);
                    if (npc == null)
                        return;
                    __state = npc;
                }
                npc.RaiseAttackedByPlayer(player);
                if (anyHandlers)
                    NPC.RaiseAnyAttackedByPlayer(npc, player);
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising the attack events failed; the hit itself is unaffected: {ex}");
            }
        }

        [HarmonyPostfix]
        private static void ReceiveImpactPostfix(S1Combat.Impact __0, NPC? __state)
        {
            if (__state == null || !__state.HasImpactHandlers)
                return;
            try
            {
                __state.RaiseImpact(__0);
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising OnImpact failed: {ex}");
            }
        }
    }

    /// <summary>
    /// INTERNAL: Raises <see cref="NPC.OnAnyKnockedOut"/> after the game knocked an NPC out. The per-NPC
    /// <see cref="NPC.OnKnockedOut"/> listens to the game's own knockout event instead.
    /// </summary>
    [HarmonyPatch]
    internal static class NpcKnockOutPatches
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1NPCs.NPCHealth, S1NPCs.NPC> HealthNpc =
            AccessTools.FieldRefAccess<S1NPCs.NPCHealth, S1NPCs.NPC>("_npc");
#endif

        [HarmonyPatch(typeof(S1NPCs.NPCHealth), nameof(S1NPCs.NPCHealth.KnockOut))]
        [HarmonyPostfix]
        private static void KnockOutPostfix(S1NPCs.NPCHealth __instance)
        {
            if (!NPC.HasAnyKnockedOutHandlers)
                return;
            try
            {
                // The game invokes its knockout event only for an NPC that is not invincible, which also sets this flag.
                if (!__instance.IsKnockedOut)
                {
                    EntityEventInvoker.Debug("KnockOut on an invincible NPC; OnAnyKnockedOut not raised.");
                    return;
                }
#if IL2CPPMELON
                var native = __instance._npc;
#else
                var native = HealthNpc(__instance);
#endif
                if (native == null)
                {
                    EntityEventInvoker.Warn("NPC health without an NPC reported a knockout; OnAnyKnockedOut not raised.");
                    return;
                }
                var npc = NPCPatches.FindWrapperForS1Npc(native) ?? NpcWrapperFallback.Resolve(native.ID, NPC.Get);
                if (npc != null)
                    NPC.RaiseAnyKnockedOut(npc);
            }
            catch (Exception ex)
            {
                EntityEventInvoker.Error($"Raising OnAnyKnockedOut failed: {ex}");
            }
        }
    }
}
