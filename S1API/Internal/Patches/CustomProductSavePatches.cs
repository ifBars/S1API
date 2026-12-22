#if IL2CPPMELON
using S1Loaders = Il2CppScheduleOne.Persistence.Loaders;
using S1Persistence = Il2CppScheduleOne.Persistence;
#elif MONOMELON
using S1Loaders = ScheduleOne.Persistence.Loaders;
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
        /// The first load request marks the point after pre-load and before the base loaders. The constructor is
        /// patched because 0.4.8 IL2CPP inlines <c>LoadManager.QueueLoadRequest</c> into it.
        /// </remarks>
        [HarmonyPatch(typeof(S1Persistence.LoadRequest), MethodType.Constructor, typeof(string), typeof(S1Loaders.Loader))]
        [HarmonyPrefix]
        private static void RestorePrefix()
        {
            CustomProductSavePersistence.RestoreBeforeBaseLoaders(S1Persistence.LoadManager.Instance);
            CustomProductManifestRuntime.FinalizeHostManifestAfterDescriptorRestore();
        }
    }
}
