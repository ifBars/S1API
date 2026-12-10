#if IL2CPPMELON
using S1Localization = Il2CppScheduleOne.Core.Localization;
#elif MONOMELON
using S1Localization = ScheduleOne.Core.Localization;
#endif

using UnityEngine.Localization;

namespace S1API.Internal.Localization
{
    /// <summary>
    /// INTERNAL: Helpers for the game's <c>LocalizableString</c>, which since 0.4.8 holds either a localized reference
    /// or a plain string selected by its mode.
    /// </summary>
    internal static class LocalizableStrings
    {
        /// <summary>
        /// Writes <paramref name="text"/> as plain text into <paramref name="target"/>, or into a new instance when
        /// <paramref name="target"/> is null, and returns the instance that now holds the text.
        /// </summary>
        internal static S1Localization.LocalizableString SetPlainText(S1Localization.LocalizableString? target, string? text)
        {
            var value = target ?? new S1Localization.LocalizableString();
            value.SetNonLocalizedString(text ?? string.Empty);
            value.SetMode(S1Localization.LocalizableString.EMode.NonLocalized);
            return value;
        }

        /// <summary>
        /// Returns a new instance that follows <paramref name="source"/> in the current game language, or plain empty
        /// text when <paramref name="source"/> is null or empty.
        /// </summary>
        internal static S1Localization.LocalizableString FromLocalized(LocalizedString? source)
        {
            var value = new S1Localization.LocalizableString();
            if (source == null || source.IsEmpty)
                return SetPlainText(value, string.Empty);

            value.SetLocalizedString(source);
            value.SetMode(S1Localization.LocalizableString.EMode.Localized);
            return value;
        }
    }
}
