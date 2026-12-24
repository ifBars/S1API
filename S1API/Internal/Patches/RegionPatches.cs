#if (IL2CPPMELON)
using S1Map = Il2CppScheduleOne.Map;
using S1Cartel = Il2CppScheduleOne.Cartel;
using S1Levelling = Il2CppScheduleOne.Levelling;
using S1ContactsApp = Il2CppScheduleOne.UI.Phone.ContactsApp;
using S1Persistence = Il2CppScheduleOne.Persistence;
using S1UI = Il2CppScheduleOne.UI;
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

        /// <summary>
        /// Keeps the custom regions out of <c>Cartel.json</c>, which the game applies by region number when it loads.
        /// The influence list comes from <c>CartelInfluence.GetAllRegionInfluence</c>, which IL2CPP inlines into this
        /// method, so the save string itself is filtered, the same way on both runtimes.
        /// </summary>
        [HarmonyPatch(typeof(S1Cartel.Cartel), "GetSaveString")]
        [HarmonyPostfix]
        private static void CartelGetSaveString_Postfix(ref string __result)
        {
            if (!CustomRegionRegistry.HasEntries) return;
            try
            {
                string? stripped = CustomRegionWorld.StripCartelSave(__result);
                if (stripped != null) __result = stripped;
            }
            catch (Exception ex)
            {
                CustomRegionRegistry.Error($"Removing the custom regions from the cartel save failed; Cartel.json holds their influence, which the game applies by region number on load: {ex}");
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
