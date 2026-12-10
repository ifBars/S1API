using System;
using HarmonyLib;
using UnityEngine.SceneManagement;
using S1API.ExternalHosting;
using S1API.Internal.PhoneApps;

#if (IL2CPPMELON)
using Il2CppScheduleOne.UI.Phone;
#else
using ScheduleOne.UI.Phone;
#endif

namespace S1API.Internal.Patches
{
    /// <summary>
    /// A Harmony patch for the Start method of the HomeScreen class that builds the S1API phone apps.
    /// </summary>
    [HarmonyPatch(typeof(HomeScreen), "Start")]
    internal static class HomeScreen_Start_Patch
    {
        /// <summary>
        /// Executes after the HomeScreen's Start method and builds every S1API phone app on it.
        /// </summary>
        /// <param name="__instance">The HomeScreen instance being targeted in the patch.</param>
        static void Postfix(HomeScreen __instance)
        {
            if (__instance == null)
                return;

            // Only register custom apps in the Main scene to avoid prologue issues
            if (!string.Equals(SceneManager.GetActiveScene().name, "Main", StringComparison.OrdinalIgnoreCase))
                return;

            // External hosts list the apps of the current scene only; the builds below register them again.
            ExternalAppCatalog.Clear(ExternalAppFamily.Phone);
            PhoneAppRegistry.BuildAll(__instance);
        }
    }
}
