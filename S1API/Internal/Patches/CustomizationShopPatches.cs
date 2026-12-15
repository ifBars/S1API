#if (IL2CPPMELON)
using S1UICustomization = Il2CppScheduleOne.UI.CharacterCustomization;
#elif MONOMELON
using S1UICustomization = ScheduleOne.UI.CharacterCustomization;
#endif

using HarmonyLib;
using S1API.Internal.Shops;

namespace S1API.Internal.Patches
{
    /// <summary>
    /// INTERNAL: Lets <see cref="CustomizationShopBuilder"/> clone registered options into a shop category before the
    /// vanilla Awake gathers and wires its options.
    /// </summary>
    [HarmonyPatch]
    internal static class CustomizationShopPatches
    {
        // Shop UIs wake with the scene, long before their categories (those wake when first opened), so this is where
        // a registered category the shop does not have is reported. BarbershopUI.Awake calls this base Awake.
        [HarmonyPatch(typeof(S1UICustomization.CharacterCustomizationUI), "Awake")]
        [HarmonyPostfix]
        private static void ShopAwake_Postfix(S1UICustomization.CharacterCustomizationUI __instance) =>
            CustomizationShopBuilder.OnShopAwake(__instance);

        [HarmonyPatch(typeof(S1UICustomization.CharacterCustomizationCategory), "Awake")]
        [HarmonyPrefix]
        private static void CategoryAwake_Prefix(S1UICustomization.CharacterCustomizationCategory __instance) =>
            CustomizationShopBuilder.OnCategoryAwake(__instance);

        // The option's vanilla Awake rewrites its labels from the avatar object, so cloned options set theirs again.
        [HarmonyPatch(typeof(S1UICustomization.CharacterCustomizationOption), "Awake")]
        [HarmonyPostfix]
        private static void OptionAwake_Postfix(S1UICustomization.CharacterCustomizationOption __instance) =>
            CustomizationShopBuilder.OnOptionAwake(__instance);
    }
}
