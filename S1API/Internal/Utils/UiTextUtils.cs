#if IL2CPPMELON
using S1TMP = Il2CppTMPro;
#else
using S1TMP = TMPro;
#endif

using UnityEngine;
using UnityEngine.UI;

namespace S1API.Internal.Utils
{
    /// <summary>
    /// INTERNAL: Writes text into labels copied from native UI prefabs.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 draws some native labels with TextMeshPro that older builds drew with the legacy
    /// <see cref="Text"/> component (the phone app icon label is one), so a label lookup has to accept either one.
    /// </remarks>
    internal static class UiTextUtils
    {
        /// <summary>
        /// Sets the text of the label component on <paramref name="label"/>: a TextMeshPro label first, then a legacy
        /// <see cref="Text"/> label.
        /// </summary>
        /// <param name="label">The object that carries the label component.</param>
        /// <param name="text">The text to show.</param>
        /// <returns>True when a label component was found and set.</returns>
        internal static bool TrySetText(Transform? label, string text)
        {
            if (label == null)
                return false;

            S1TMP.TMP_Text? tmp = label.GetComponent<S1TMP.TMP_Text>();
            if (tmp != null)
            {
                tmp.text = text;
                return true;
            }

            Text? legacy = label.GetComponent<Text>();
            if (legacy != null)
            {
                legacy.text = text;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Reads the preferred width of the label component on <paramref name="label"/>: a TextMeshPro label first,
        /// then a legacy <see cref="Text"/> label.
        /// </summary>
        /// <param name="label">The object that carries the label component.</param>
        /// <param name="width">The label's preferred width, or 0 when no label component was found.</param>
        /// <returns>True when a label component was found.</returns>
        internal static bool TryGetPreferredWidth(Transform? label, out float width)
        {
            width = 0f;
            if (label == null)
                return false;

            S1TMP.TMP_Text? tmp = label.GetComponent<S1TMP.TMP_Text>();
            if (tmp != null)
            {
                width = tmp.preferredWidth;
                return true;
            }

            Text? legacy = label.GetComponent<Text>();
            if (legacy != null)
            {
                width = legacy.preferredWidth;
                return true;
            }

            return false;
        }
    }
}
