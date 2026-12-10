#if IL2CPPMELON
using S1Shop = Il2CppScheduleOne.UI.Shop;
#elif MONOMELON
using HarmonyLib;
using S1Localization = ScheduleOne.Core.Localization;
using S1Shop = ScheduleOne.UI.Shop;
#endif

using S1API.Internal.Localization;

namespace S1API.Internal.Shops
{
    /// <summary>
    /// INTERNAL: Writes identity and text onto native shops.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 made <c>ShopInterface.ShopCode</c> and <c>ShopDescription</c> get-only, backed by private
    /// <c>_code</c> (the exact key deliveries, shop saves and the delivery app match on) and <c>_description</c>
    /// (a <c>LocalizableString</c>).
    /// </remarks>
    internal static class ShopInterfaceAccess
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Shop.ShopInterface, string> CodeField =
            AccessTools.FieldRefAccess<S1Shop.ShopInterface, string>("_code");
        private static readonly AccessTools.FieldRef<S1Shop.ShopInterface, S1Localization.LocalizableString> DescriptionField =
            AccessTools.FieldRefAccess<S1Shop.ShopInterface, S1Localization.LocalizableString>("_description");
#endif

        internal static void SetCode(S1Shop.ShopInterface shop, string code)
        {
            if (shop == null)
                return;
#if IL2CPPMELON
            shop._code = code;
#else
            CodeField(shop) = code;
#endif
        }

        internal static void SetDescription(S1Shop.ShopInterface shop, string description)
        {
            if (shop == null)
                return;
#if IL2CPPMELON
            shop._description = LocalizableStrings.SetPlainText(null, description);
#else
            // A fresh instance: a cloned shop would otherwise share the donor's LocalizableString.
            DescriptionField(shop) = LocalizableStrings.SetPlainText(null, description);
#endif
        }
    }
}
