#if IL2CPPMELON
using S1Persistence = Il2CppScheduleOne.Persistence;
#elif MONOMELON
using S1Persistence = ScheduleOne.Persistence;
#endif

using System;
using HarmonyLib;
using S1API.Internal.Products;

namespace S1API.Internal.Patches
{
    /// <summary>INTERNAL: Persists custom-product descriptors outside vanilla product data.</summary>
    [HarmonyPatch]
    internal static class CustomProductSavePatches
    {
        private static readonly Logging.Log SaveLogger = new Logging.Log("CustomProductSave");

        [HarmonyPatch(typeof(S1Persistence.SaveManager), "Save", new Type[] { typeof(string) })]
        [HarmonyPostfix]
        private static void SavePostfix(string saveFolderPath, bool __runOriginal)
        {
            if (!__runOriginal) { SaveLogger.Debug("Save was blocked; custom products are not written."); return; }
            try { CustomProductSavePersistence.Save(saveFolderPath); }
            catch (Exception exception) { MelonLoader.MelonLogger.Warning("[CustomProductSave] save failed: " + exception.Message); }
        }

        /// <remarks>
        /// The first completed load request marks the point after pre-load and before the base loaders.
        /// <c>LoadManager.QueueLoadRequest</c> is not patched because 0.4.8 IL2CPP inlines it.
        /// </remarks>
        [HarmonyPatch(typeof(S1Persistence.LoadRequest), nameof(S1Persistence.LoadRequest.Complete))]
        [HarmonyPrefix]
        private static void RestorePrefix()
        {
            CustomProductSavePersistence.RestoreBeforeBaseLoaders(S1Persistence.LoadManager.Instance);
            CustomProductManifestRuntime.FinalizeHostManifestAfterDescriptorRestore();
        }
    }
}
