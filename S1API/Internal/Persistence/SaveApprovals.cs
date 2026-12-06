#if IL2CPPMELON
using S1Persistence = Il2CppScheduleOne.Persistence;
#elif MONOMELON
using System.Collections.Generic;
using HarmonyLib;
using S1Persistence = ScheduleOne.Persistence;
#endif

namespace S1API.Internal.Persistence
{
    /// <summary>
    /// INTERNAL: Protects S1API save folders from the game's end-of-save cleanup.
    /// </summary>
    /// <remarks>
    /// <c>SaveManager.Save(string)</c> clears its approved base-level path list, saves, and then deletes every
    /// top-level file or folder in the save that is not approved. Game 0.4.8 made the list private
    /// (<c>_approvedBaseLevelPaths</c>), so it is reached through the interop property on IL2CPP and a cached field
    /// reference on Mono. Callers approve their folders from a postfix on <c>Save(string)</c>, which runs after the
    /// clear and before the cleanup coroutine finishes.
    /// </remarks>
    internal static class SaveApprovals
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Persistence.SaveManager, List<string>> ApprovedPaths =
            AccessTools.FieldRefAccess<S1Persistence.SaveManager, List<string>>("_approvedBaseLevelPaths");
#endif

        /// <summary>Approves <paramref name="relativePath"/> for the save currently in progress.</summary>
        internal static void Approve(S1Persistence.SaveManager saveManager, string relativePath)
        {
            if (saveManager == null || string.IsNullOrEmpty(relativePath))
                return;
#if IL2CPPMELON
            var approved = saveManager._approvedBaseLevelPaths;
#else
            var approved = ApprovedPaths(saveManager);
#endif
            if (approved != null && !approved.Contains(relativePath))
                approved.Add(relativePath);
        }
    }
}
