#if IL2CPPMELON
using S1GameLocalization = Il2CppScheduleOne.Localization;
#elif MONOMELON
using S1GameLocalization = ScheduleOne.Localization;
#endif

using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace S1API.Internal.Localization
{
    /// <summary>
    /// INTERNAL: Reads localized references as display text or as their English source text.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 replaced many English name strings with localized references. Lookups that mods make by the old
    /// English names compare against the source text, which does not change with the game language. This follows
    /// the game's own <c>Quest.EnglishTitle</c>.
    /// </remarks>
    internal static class SourceText
    {
        /// <summary>Returns the text in the current game language, or an empty string.</summary>
        internal static string GetDisplay(LocalizedString? value)
        {
            if (value == null || value.IsEmpty)
                return string.Empty;
            try
            {
                return value.GetLocalizedString() ?? string.Empty;
            }
            catch
            {
                // A reference to a missing table or entry can throw while resolving.
                return string.Empty;
            }
        }

        /// <summary>Returns the English source text, or an empty string.</summary>
        internal static string GetSource(LocalizedString? value)
        {
            if (value == null || value.IsEmpty)
                return string.Empty;
            try
            {
                return LocalizationSettings.StringDatabase.GetLocalizedString(
                    value.TableReference,
                    value.TableEntryReference,
                    S1GameLocalization.LocalizationUtility.SourceLocale,
                    FallbackBehavior.UseProjectSettings) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// True when <paramref name="name"/> matches the reference's source or display text, ignoring case.
        /// </summary>
        internal static bool Matches(LocalizedString? value, string? name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            return string.Equals(GetSource(value), name, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(GetDisplay(value), name, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
