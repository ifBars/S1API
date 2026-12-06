#if IL2CPPMELON
using S1NPCs = Il2CppScheduleOne.NPCs;
#elif MONOMELON
using S1NPCs = ScheduleOne.NPCs;
#endif

using HarmonyLib;
using S1API.Internal.Entities;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Makes the native display names of S1API-named NPCs read the names S1API set.
    /// </summary>
    /// <remarks>
    /// The long and two-line names otherwise gate the last name on <c>BasicInfo.HasLastName</c>, which game 0.4.8
    /// derives from a localized reference that S1API-named NPCs don't have.
    /// </remarks>
    [HarmonyPatch(typeof(S1NPCs.NPC))]
    internal static class NpcNamePatches
    {
        [HarmonyPatch("GetShortDisplayName")]
        [HarmonyPrefix]
        private static bool ShortDisplayNamePrefix(S1NPCs.NPC __instance, ref string __result)
        {
            if (NpcNames.IsEmpty || !NpcNames.TryGet(__instance, out var first, out _))
                return true;
            __result = first;
            return false;
        }

        [HarmonyPatch("GetLongDisplayName")]
        [HarmonyPrefix]
        private static bool LongDisplayNamePrefix(S1NPCs.NPC __instance, ref string __result)
        {
            if (NpcNames.IsEmpty || !NpcNames.TryGet(__instance, out var first, out var last))
                return true;
            __result = NpcNames.Join(first, last, " ");
            return false;
        }

        [HarmonyPatch("GetTwoLineDisplayName")]
        [HarmonyPrefix]
        private static bool TwoLineDisplayNamePrefix(S1NPCs.NPC __instance, ref string __result)
        {
            if (NpcNames.IsEmpty || !NpcNames.TryGet(__instance, out var first, out var last))
                return true;
            __result = NpcNames.Join(first, last, "\n");
            return false;
        }

        [HarmonyPatch("ApplyNPCData")]
        [HarmonyPostfix]
        private static void ApplyNPCDataPostfix(S1NPCs.NPC __instance)
        {
            if (!NpcNames.IsEmpty)
                NpcNames.ReapplyNative(__instance);
        }
    }
}
