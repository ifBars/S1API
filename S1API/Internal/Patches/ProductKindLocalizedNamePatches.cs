using System;
using HarmonyLib;
using S1API.Internal.Products;
using UnityEngine.Localization;

namespace S1API.Internal.Patches
{
    /// <summary>Supplies literals for the name objects created by S1API for fallback drug metadata.</summary>
    [HarmonyPatch(typeof(LocalizedString), nameof(LocalizedString.GetLocalizedString), new Type[0])]
    internal static class ProductKindLocalizedNamePatches
    {
        [HarmonyPrefix]
        private static bool Prefix(LocalizedString __instance, ref string __result)
        {
            if (!ProductKindNativeMetadataRuntime.TryGetLiteral(__instance, out var value))
                return true;

            __result = value;
            return false;
        }
    }
}
