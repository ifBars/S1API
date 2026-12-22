#if IL2CPPMELON
using S1Economy = Il2CppScheduleOne.Economy;
using S1Localization = Il2CppScheduleOne.Core.Localization;
using S1NPCFramework = Il2CppScheduleOne.NPCs.Framework;
#elif MONOMELON
using S1Economy = ScheduleOne.Economy;
using S1Localization = ScheduleOne.Core.Localization;
using S1NPCFramework = ScheduleOne.NPCs.Framework;
#endif
using System;
#if !IL2CPPMELON
using System.Reflection;
#endif
using S1API.Internal.Localization;
using S1API.Internal.Utils;
using UnityEngine;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: The private <c>_unlockHint</c> of dealer and supplier NPC data (game 0.4.8). Their deep copies call
    /// <c>_unlockHint.GetCopy()</c> without a null check, and a freshly created data object leaves the field null.
    /// </summary>
    internal static class NpcUnlockHints
    {
        private static readonly Logging.Log Logger = new Logging.Log("NpcUnlockHints");

        /// <summary>
        /// The line game 0.4.7 showed when a customer recommended a dealer. Used for a custom dealer only when no
        /// native dealer is loaded to copy the localized hint from.
        /// </summary>
        internal const string FallbackDealerHint = "You can now hire <h1>{Name}</h> as a dealer.";

        private static S1Localization.LocalizableString? _nativeDealerHint;

#if !IL2CPPMELON
        private static readonly FieldInfo DealerField = GetHintField(typeof(S1NPCFramework.DealerNPCData));
        private static readonly FieldInfo SupplierField = GetHintField(typeof(S1NPCFramework.SupplierNPCData));

        private static FieldInfo GetHintField(Type type) =>
            type.GetField("_unlockHint", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(type.FullName, "_unlockHint");
#endif

        /// <summary>
        /// Gives dealer or supplier data an unlock hint when it has none, so the data can be deep copied. A dealer
        /// gets the localized hint of a loaded native dealer, because the native <c>Customer.RecommendDealer</c> shows
        /// <c>Dealer.GetUnlockHint()</c> when a customer recommends it. A supplier gets an empty hint; its builder
        /// writes the text. An existing hint is kept; other data is left unchanged.
        /// </summary>
        internal static void EnsurePresent(S1NPCFramework.NPCData data) =>
            EnsurePresent(data, FindNativeDealerHint);

        /// <summary>
        /// <see cref="EnsurePresent(S1NPCFramework.NPCData)"/> with the source of the native dealer hint supplied by
        /// the caller.
        /// </summary>
        internal static void EnsurePresent(
            S1NPCFramework.NPCData data,
            Func<S1Localization.LocalizableString?> findNativeDealerHint)
        {
            if (CrossType.Is(data, out S1NPCFramework.DealerNPCData dealerData))
            {
                if (Get(dealerData) is null)
                    Set(dealerData, CreateDealerHint(findNativeDealerHint));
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

        private static S1Localization.LocalizableString CreateDealerHint(
            Func<S1Localization.LocalizableString?> findNativeDealerHint)
        {
            S1Localization.LocalizableString? native = null;
            try
            {
                native = findNativeDealerHint();
            }
            catch (Exception ex)
            {
                // The hint is display text; a failed lookup must not stop the dealer from being created.
                Logger.Warning($"Looking up a native dealer unlock hint failed; using the plain English hint: {ex.Message}");
            }

            if (native != null)
                return native.GetCopy();

            Logger.Debug("No native dealer unlock hint is loaded; using the plain English hint of game 0.4.7.");
            return LocalizableStrings.SetPlainText(null, FallbackDealerHint);
        }

        // Native dealer hints are localized. Custom dealers hold a copy of one or the plain fallback, so only a
        // localized hint is taken. A miss is not cached: native dealers may load after the first custom dealer.
        private static S1Localization.LocalizableString? FindNativeDealerHint()
        {
            if (_nativeDealerHint != null)
                return _nativeDealerHint;

            foreach (S1Economy.Dealer dealer in Resources.FindObjectsOfTypeAll<S1Economy.Dealer>())
            {
                if (dealer == null)
                    continue;

                S1NPCFramework.DealerNPCData? source = dealer.DealerData;
                if (source == null
                    && CrossType.Is(NPCDataAccess.GetOriginalData(dealer), out S1NPCFramework.DealerNPCData original))
                    source = original;
                // NPC.ID reads NPCData.BasicInfo, which is still null on a dealer whose data is not set yet.
                if (TryCacheNativeDealerHint(source, dealer.name))
                    return _nativeDealerHint;
            }

            foreach (S1NPCFramework.DealerNPCDataObject donor in
                     Resources.FindObjectsOfTypeAll<S1NPCFramework.DealerNPCDataObject>())
            {
                if (donor != null
                    && CrossType.Is(donor.GetOriginalData(), out S1NPCFramework.DealerNPCData source)
                    && TryCacheNativeDealerHint(source, donor.name))
                    return _nativeDealerHint;
            }

            return null;
        }

        private static bool TryCacheNativeDealerHint(S1NPCFramework.DealerNPCData? source, string donorName)
        {
            if (source == null)
                return false;

            S1Localization.LocalizableString? hint = Get(source);
            if (hint == null || hint.Mode != S1Localization.LocalizableString.EMode.Localized)
                return false;

            _nativeDealerHint = hint.GetCopy();
            Logger.Debug($"Using the unlock hint of native dealer '{donorName}' for custom dealers: \"{_nativeDealerHint.Value}\".");
            return true;
        }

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
