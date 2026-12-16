#if IL2CPPMELON
using S1Localization = Il2CppScheduleOne.Core.Localization;
using S1NPCFramework = Il2CppScheduleOne.NPCs.Framework;
#elif MONOMELON
using S1Localization = ScheduleOne.Core.Localization;
using S1NPCFramework = ScheduleOne.NPCs.Framework;
#endif
#if !IL2CPPMELON
using System;
using System.Reflection;
#endif
using S1API.Internal.Localization;
using S1API.Internal.Utils;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: The private <c>_unlockHint</c> of dealer and supplier NPC data (game 0.4.8). Their deep copies call
    /// <c>_unlockHint.GetCopy()</c> without a null check, and a freshly created data object leaves the field null.
    /// </summary>
    internal static class NpcUnlockHints
    {
#if !IL2CPPMELON
        private static readonly FieldInfo DealerField = GetHintField(typeof(S1NPCFramework.DealerNPCData));
        private static readonly FieldInfo SupplierField = GetHintField(typeof(S1NPCFramework.SupplierNPCData));

        private static FieldInfo GetHintField(Type type) =>
            type.GetField("_unlockHint", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(type.FullName, "_unlockHint");
#endif

        /// <summary>
        /// Gives dealer or supplier data an empty plain-text unlock hint when it has none, so the data can be deep
        /// copied. An existing hint is kept; other data is left unchanged.
        /// </summary>
        internal static void EnsurePresent(S1NPCFramework.NPCData data)
        {
            if (CrossType.Is(data, out S1NPCFramework.DealerNPCData dealerData))
            {
                if (Get(dealerData) is null)
                    Set(dealerData, LocalizableStrings.SetPlainText(null, string.Empty));
            }
            else if (CrossType.Is(data, out S1NPCFramework.SupplierNPCData supplierData))
            {
                if (Get(supplierData) is null)
                    Set(supplierData, LocalizableStrings.SetPlainText(null, string.Empty));
            }
        }

        /// <summary>
        /// Writes <paramref name="hint"/> as plain text into the supplier's unlock hint, creating it when missing.
        /// </summary>
        internal static void SetSupplierText(S1NPCFramework.SupplierNPCData supplierData, string hint) =>
            Set(supplierData, LocalizableStrings.SetPlainText(Get(supplierData), hint));

#if IL2CPPMELON
        private static S1Localization.LocalizableString? Get(S1NPCFramework.DealerNPCData data) => data._unlockHint;
        private static void Set(S1NPCFramework.DealerNPCData data, S1Localization.LocalizableString value) => data._unlockHint = value;
        private static S1Localization.LocalizableString? Get(S1NPCFramework.SupplierNPCData data) => data._unlockHint;
        private static void Set(S1NPCFramework.SupplierNPCData data, S1Localization.LocalizableString value) => data._unlockHint = value;
#else
        private static S1Localization.LocalizableString? Get(S1NPCFramework.DealerNPCData data) =>
            (S1Localization.LocalizableString?)DealerField.GetValue(data);
        private static void Set(S1NPCFramework.DealerNPCData data, S1Localization.LocalizableString value) =>
            DealerField.SetValue(data, value);
        private static S1Localization.LocalizableString? Get(S1NPCFramework.SupplierNPCData data) =>
            (S1Localization.LocalizableString?)SupplierField.GetValue(data);
        private static void Set(S1NPCFramework.SupplierNPCData data, S1Localization.LocalizableString value) =>
            SupplierField.SetValue(data, value);
#endif
    }
}
