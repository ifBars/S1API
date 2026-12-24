#if IL2CPPMELON
using LocalizedString = UnityEngine.Localization.LocalizedString;
#elif MONOMELON
using LocalizedString = UnityEngine.Localization.LocalizedString;
#endif

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using S1API.Logging;

namespace S1API.Internal.Phone
{
    /// <summary>
    /// INTERNAL: Plain-string text for S1API phone call stages.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Since game 0.4.8 <c>CallInterface</c> shows a stage by calling <c>Stage.LocalizedText.GetLocalizedString()</c>.
    /// The legacy <c>_text</c> field is never read, a null <c>LocalizedText</c> throws inside the call coroutine, and an
    /// empty one throws on its empty table reference. S1API therefore gives each of its stages its own
    /// <c>LocalizedString</c> instance and returns the stage text from a prefix on the parameterless
    /// <c>LocalizedString.GetLocalizedString()</c> when it is called on one of those instances.
    /// </para>
    /// <para>
    /// The prefix is applied the first time S1API sets stage text, so games without S1API phone calls don't pay for a
    /// patch on a localization method the whole game uses. Every other <c>LocalizedString</c> takes one dictionary
    /// lookup. Instances are keyed by identity: the native pointer on IL2CPP, where wrappers are not unique, and the
    /// reference on Mono. All access happens on the Unity main thread.
    /// </para>
    /// </remarks>
    internal static class CallStageTexts
    {
        private const string HarmonyId = "S1API.CallStageTexts";
        private static readonly Log Logger = new Log("CallStageTexts");

#if IL2CPPMELON
        private static readonly Dictionary<IntPtr, string> Texts = new Dictionary<IntPtr, string>();

        // Keeps every keyed object alive. Without this the IL2CPP GC can free one and reuse its address for an
        // unrelated LocalizedString, which would then show this call's text.
        private static readonly Dictionary<IntPtr, LocalizedString> Owners = new Dictionary<IntPtr, LocalizedString>();
#else
        private static readonly Dictionary<LocalizedString, string> Texts =
            new Dictionary<LocalizedString, string>(ReferenceComparer.Instance);
#endif
        private static bool _patchAttempted;
        private static bool _patched;

        /// <summary>
        /// Stores <paramref name="text"/> as the display text of <paramref name="localizedText"/>.
        /// </summary>
        /// <returns>False when the display patch could not be applied, so the text will not show.</returns>
        internal static bool Set(LocalizedString localizedText, string text)
        {
            if (localizedText == null)
                return false;

            Texts[KeyOf(localizedText)] = text ?? string.Empty;
#if IL2CPPMELON
            Owners[localizedText.Pointer] = localizedText;
#endif
            return EnsurePatched();
        }

        /// <summary>
        /// Returns the S1API text for <paramref name="localizedText"/>, if it belongs to an S1API call stage.
        /// </summary>
        internal static bool TryGet(LocalizedString localizedText, out string text)
        {
            text = string.Empty;
            if (localizedText == null || Texts.Count == 0)
                return false;
            return Texts.TryGetValue(KeyOf(localizedText), out text!);
        }

#if IL2CPPMELON
        private static IntPtr KeyOf(LocalizedString localizedText) =>
            localizedText.Pointer;
#else
        private static LocalizedString KeyOf(LocalizedString localizedText) =>
            localizedText;
#endif

        private static bool EnsurePatched()
        {
            if (_patchAttempted)
                return _patched;
            _patchAttempted = true;

            try
            {
                MethodInfo? target = AccessTools.Method(typeof(LocalizedString), nameof(LocalizedString.GetLocalizedString), Type.EmptyTypes);
                MethodInfo? prefix = AccessTools.Method(typeof(CallStageTexts), nameof(GetLocalizedStringPrefix));
                if (target == null || prefix == null)
                {
                    Logger.Error("LocalizedString.GetLocalizedString() was not found; S1API phone call stages will show no text.");
                    return false;
                }

                new HarmonyLib.Harmony(HarmonyId).Patch(target, prefix: new HarmonyMethod(prefix));
                _patched = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to patch LocalizedString.GetLocalizedString(); S1API phone call stages will show no text: {ex}");
            }
            return _patched;
        }

        private static bool GetLocalizedStringPrefix(LocalizedString __instance, ref string __result)
        {
            if (Texts.Count == 0 || !TryGet(__instance, out string text))
                return true;

            __result = text;
            return false;
        }

#if !IL2CPPMELON
        private sealed class ReferenceComparer : IEqualityComparer<LocalizedString>
        {
            internal static readonly ReferenceComparer Instance = new ReferenceComparer();

            public bool Equals(LocalizedString x, LocalizedString y) =>
                ReferenceEquals(x, y);

            public int GetHashCode(LocalizedString obj) =>
                RuntimeHelpers.GetHashCode(obj);
        }
#endif
    }
}
