#if IL2CPPMELON
using S1Economy = Il2CppScheduleOne.Economy;
using S1Localization = Il2CppScheduleOne.Core.Localization;
#elif MONOMELON
using HarmonyLib;
using S1Economy = ScheduleOne.Economy;
using S1Localization = ScheduleOne.Core.Localization;
#endif

using S1API.Internal.Localization;
using UnityEngine.Localization;

namespace S1API.Internal.Entities.Suppliers
{
    /// <summary>
    /// INTERNAL: Writes the location text of native supplier stashes.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 replaced the public <c>locationDescription</c> field with a <c>Description</c> property backed by
    /// the private <c>LocalizableString</c> <c>_localizedDescription</c>.
    /// </remarks>
    internal static class SupplierStashAccess
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1Economy.SupplierStash, S1Localization.LocalizableString> DescriptionField =
            AccessTools.FieldRefAccess<S1Economy.SupplierStash, S1Localization.LocalizableString>("_localizedDescription");
#endif

        internal static void SetDescription(S1Economy.SupplierStash stash, string? description) =>
            Write(stash, LocalizableStrings.SetPlainText(null, description));

        /// <summary>Makes the stash follow <paramref name="description"/> in the current game language.</summary>
        internal static void SetDescription(S1Economy.SupplierStash stash, LocalizedString? description) =>
            Write(stash, LocalizableStrings.FromLocalized(description));

        private static void Write(S1Economy.SupplierStash stash, S1Localization.LocalizableString value)
        {
            if (stash == null)
                return;
#if IL2CPPMELON
            stash._localizedDescription = value;
#else
            DescriptionField(stash) = value;
#endif
        }
    }
}
