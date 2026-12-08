#if (IL2CPPMELON)
using S1Map = Il2CppScheduleOne.Map;
using S1Cartel = Il2CppScheduleOne.Cartel;
using S1Levelling = Il2CppScheduleOne.Levelling;
using S1ContactsApp = Il2CppScheduleOne.UI.Phone.ContactsApp;
using S1Persistence = Il2CppScheduleOne.Persistence;
using S1UI = Il2CppScheduleOne.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using RegionList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Map.EMapRegion>;
#elif MONOMELON
using S1Map = ScheduleOne.Map;
using S1Cartel = ScheduleOne.Cartel;
using S1Levelling = ScheduleOne.Levelling;
using S1ContactsApp = ScheduleOne.UI.Phone.ContactsApp;
using S1Persistence = ScheduleOne.Persistence;
using S1UI = ScheduleOne.UI;
using RegionList = System.Collections.Generic.List<ScheduleOne.Map.EMapRegion>;
#endif

using System;
using HarmonyLib;
using S1API.Internal.Map;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Makes the custom map regions work in the vanilla map, cartel and contacts code, and keeps them out
    /// of the vanilla save strings. Every patch does nothing unless a custom region is registered.
    /// </summary>
    [HarmonyPatch]
    internal static class RegionPatches
    {
        [HarmonyPatch(typeof(S1Map.Map), "Awake")]
        [HarmonyPostfix]
        private static void MapAwake_Postfix(S1Map.Map __instance)
        {
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                CustomRegionWorld.AddToMap(__instance);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Adding the custom regions to the map failed: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1Cartel.CartelInfluence), "Awake")]
        [HarmonyPrefix]
        private static void CartelInfluenceAwake_Prefix(S1Cartel.CartelInfluence __instance)
        {
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                CustomRegionWorld.AddInfluenceData(__instance);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Adding cartel influence data for the custom regions failed: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1Cartel.CartelInfluence), "RpcLogic___ChangeInfluence_1267088319")]
        [HarmonyPrefix]
        private static bool ChangeInfluence_Prefix(S1Cartel.CartelInfluence __instance, S1Map.EMapRegion region, float oldInfluence, float newInfluence)
        {
            if (!CustomRegionRegistry.HasEntries) return true;
            return !CustomRegionWorld.ApplyInfluenceChange(__instance, region, oldInfluence, newInfluence);
        }

        [HarmonyPatch(typeof(S1Cartel.CartelActivities), "GetRegionalActivities")]
        [HarmonyPrefix]
        private static bool RegionalActivities_Prefix(S1Cartel.CartelActivities __instance, S1Map.EMapRegion region, ref S1Cartel.CartelRegionActivities __result)
        {
            if (!CustomRegionRegistry.HasEntries) return true;
            if (!CustomRegionWorld.TryRegionalActivities(__instance, region, out S1Cartel.CartelRegionActivities? activities)) return true;
            __result = activities!;
            return false;
        }

        [HarmonyPatch(typeof(S1Cartel.CartelInfluence), "GetAllRegionInfluence")]
        [HarmonyPostfix]
#if (IL2CPPMELON)
        private static void GetAllRegionInfluence_Postfix(ref Il2CppReferenceArray<S1Cartel.CartelInfluence.RegionInfluenceData> __result)
#else
        private static void GetAllRegionInfluence_Postfix(ref S1Cartel.CartelInfluence.RegionInfluenceData[] __result)
#endif
        {
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                __result = CustomRegionWorld.StripInfluence(__result);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Filtering the cartel save failed; it holds the custom regions: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1Levelling.LevelManager), "GetSaveString")]
        [HarmonyPostfix]
        private static void LevelGetSaveString_Postfix(S1Levelling.LevelManager __instance, ref string __result)
        {
            string? stripped = CustomRegionWorld.StripRankSave(__instance);
            if (stripped != null) __result = stripped;
        }

        [HarmonyPatch(typeof(S1ContactsApp.ContactsApp), "Start")]
        [HarmonyPrefix]
        private static void ContactsAppStart_Prefix(S1ContactsApp.ContactsApp __instance)
        {
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                CustomRegionWorld.AddContactsTabs(__instance);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Adding the custom region tabs to the contacts app failed; their people are not on the relationship map: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1ContactsApp.ContactsApp), "SetSelectedRegion")]
        [HarmonyPrefix]
        private static bool ContactsSetSelectedRegion_Prefix(S1ContactsApp.ContactsApp __instance, S1Map.EMapRegion region)
        {
            if (!CustomRegionRegistry.HasEntries) return true;
            return !CustomRegionWorld.TrySelectRegion(__instance, region);
        }

        /// <summary>
        /// The body of the rank RPC. It runs on the host for every rank change (save load, XP gain) and on a client
        /// when the host sends the rank, and it runs before the game's <c>onRankUp</c>. The prefix keeps the rank
        /// before the change, so the postfix can tell a rank crossed during play from a rank restored while loading.
        /// </summary>
        [HarmonyPatch(typeof(S1Levelling.LevelManager), "RpcLogic___SetData_20965027")]
        [HarmonyPrefix]
        private static void LevelSetDataLogic_Prefix(S1Levelling.LevelManager __instance, out int __state)
        {
            __state = -1;
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                __state = (int)__instance.Rank;
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Reading the rank before a rank change failed; a custom region unlocked by this change gets no notice: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1Levelling.LevelManager), "RpcLogic___SetData_20965027")]
        [HarmonyPostfix]
        private static void LevelSetDataLogic_Postfix(S1Levelling.ERank rank, int __state)
        {
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                // An unknown old rank counts as the new one, so the unlock happens without a notice.
                CustomRegionWorld.OnRankSet(__state < 0 ? (int)rank : __state, (int)rank);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Unlocking custom regions by rank failed: {ex}");
            }
        }

        /// <summary>
        /// The unlock notice keeps one region field and runs once per queued notice; a waiting custom region takes
        /// this run, and the postfix gives the field back to the region a vanilla notice set.
        /// </summary>
        [HarmonyPatch(typeof(S1UI.RegionUnlockedCanvas), "StartEvent")]
        [HarmonyPrefix]
        private static void UnlockNoticeStart_Prefix(S1UI.RegionUnlockedCanvas __instance, out S1Map.EMapRegion? __state)
        {
            __state = null;
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                __state = CustomRegionWorld.BeginNotice(__instance);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Pointing the unlock notice at a custom region failed; it shows the region the game set: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1UI.RegionUnlockedCanvas), "StartEvent")]
        [HarmonyPostfix]
        private static void UnlockNoticeStart_Postfix(S1UI.RegionUnlockedCanvas __instance, S1Map.EMapRegion? __state)
        {
            if (!__state.HasValue) return;
            try
            {
                CustomRegionWorld.EndNotice(__instance, __state.Value);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Restoring the unlock notice region failed; a vanilla notice later in this sleep may show a custom region: {ex}");
            }
        }

        /// <summary>
        /// The host sends its unlocked regions, custom ones included, to every joining client. The game looks each one
        /// up without a null check, so a region the client lacks would throw inside the RPC and FishNet would drop the
        /// rest of the packet. Runs whether or not this machine has custom regions, since the host may have some.
        /// </summary>
        [HarmonyPatch(typeof(S1Levelling.LevelManager), "RpcLogic___SetUnlockedRegions_563230222")]
        [HarmonyPrefix]
        private static void SetUnlockedRegionsLogic_Prefix(RegionList unlockedRegions)
        {
            try
            {
                CustomRegionWorld.DropUnknownRegions(unlockedRegions);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Checking the unlocked regions from the host failed; the game applies them unchecked: {ex}");
            }
        }

        [HarmonyPatch(typeof(S1Persistence.SaveManager), "Save", new Type[] { typeof(string) })]
        [HarmonyPostfix]
        private static void SaveManagerSave_Postfix(string saveFolderPath, bool __runOriginal)
        {
            if (!CustomRegionRegistry.HasEntries) return;
            // The region file follows the game's save: nothing is written when a prefix skipped the save or the game
            // returns before saving (client, no loaded game).
            if (!__runOriginal)
            {
                CustomRegionRegistry.Debug("The game save did not run; the custom region file is left as it is.");
                return;
            }
            if (!CustomRegionWorld.IsServer())
            {
                CustomRegionRegistry.Debug("Only the host saves; the custom region file is left as it is.");
                return;
            }
            if (string.IsNullOrEmpty(S1Persistence.LoadManager.Instance?.LoadedGameFolderPath))
            {
                CustomRegionRegistry.Debug("No game is loaded; the custom region file is not written.");
                return;
            }
            try
            {
                // GenericSaveablesPatches approves the Modded folder in its postfix of the same call.
                CustomRegionWorld.Save(saveFolderPath);
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Saving the custom regions failed; their state is lost for this save: {ex}");
            }
        }
    }
}
