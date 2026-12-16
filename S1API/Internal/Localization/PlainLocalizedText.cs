#if IL2CPPMELON
using S1Localization = Il2CppScheduleOne.Localization;
#elif MONOMELON
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using S1Localization = ScheduleOne.Localization;
#endif

namespace S1API.Internal.Localization
{
    /// <summary>
    /// INTERNAL: Stores plain text as the resolved output of a native <c>SmartLocalizedString</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="TextOverrides"/> serves plain text through patched display getters, but the IL2CPP build of game
    /// 0.4.8 inlines <c>Quest.DisplayTitle</c>, <c>QuestEntry.DisplayTitle</c> and <c>SmartLocalizedString.Output</c>
    /// into the quest HUD, journal and map marker code, which then reads the holder's <c>_output</c> field directly
    /// and never reaches the patch. Writing the text into the holder itself gives every reader, inlined or not, the
    /// same text. The holder only recomputes its output when a replacement, case setting or source changes, none of
    /// which S1API's plain-text holders use.
    /// </remarks>
    internal static class PlainLocalizedText
    {
#if MONOMELON
        private static readonly FieldInfo? OutputField =
            AccessTools.Field(typeof(S1Localization.SmartLocalizedString), "_output");
        private static readonly FieldInfo? OutputInitializedField =
            AccessTools.Field(typeof(S1Localization.SmartLocalizedString), "_outputInitialized");
        private static bool _warned;
#endif

        /// <summary>
        /// Makes <paramref name="holder"/> resolve to <paramref name="text"/>. A null text is stored as an empty string.
        /// </summary>
        /// <param name="holder">The native localized string to write; nothing happens when it is null.</param>
        /// <param name="text">The plain text to show.</param>
        /// <returns>True when the text was stored.</returns>
        internal static bool Write(S1Localization.SmartLocalizedString? holder, string? text)
        {
            if (holder is null)
                return false;

            text ??= string.Empty;
#if IL2CPPMELON
            holder._output = text;
            holder._outputInitialized = true;
            return true;
#else
            if (OutputField == null || OutputInitializedField == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    MelonLogger.Warning("[S1API] SmartLocalizedString._output/_outputInitialized not found; " +
                                        "quest text falls back to the patched display getters.");
                }

                return false;
            }

            OutputField.SetValue(holder, text);
            OutputInitializedField.SetValue(holder, true);
            return true;
#endif
        }
    }
}
