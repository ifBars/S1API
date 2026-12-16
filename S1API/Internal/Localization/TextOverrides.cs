using System.Collections.Generic;
using UnityEngine;

namespace S1API.Internal.Localization
{
    /// <summary>
    /// INTERNAL: Raw display text that S1API assigns to native objects whose text is otherwise resolved through
    /// Unity Localization.
    /// </summary>
    /// <remarks>
    /// Since game 0.4.8, item, effect and quest display getters read a <c>LocalizedString</c> and never fall back to
    /// a plain string. S1API builders still accept plain strings, so the text is stored here by
    /// <see cref="Object.GetInstanceID"/> and returned by the getter postfixes in
    /// <c>S1API.Internal.Patches.TextOverridePatches</c>. Instance IDs are stable on both runtimes, unlike IL2CPP
    /// wrapper references. All writes happen on the Unity main thread. Native code that inlines a quest text getter
    /// on IL2CPP never reaches those getter patches; <see cref="PlainLocalizedText"/> covers those readers.
    /// </remarks>
    internal static class TextOverrides
    {
        internal enum Slot
        {
            Name,
            Description
        }

        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();
        private static readonly Dictionary<int, string> Descriptions = new Dictionary<int, string>();

        /// <summary>True when no override exists, so hot getter postfixes can return immediately.</summary>
        internal static bool IsEmpty => Names.Count == 0 && Descriptions.Count == 0;

        /// <summary>Stores <paramref name="text"/> for <paramref name="target"/>. A null text removes the override.</summary>
        internal static void Set(Object target, Slot slot, string? text)
        {
            if (target == null)
                return;

            var map = MapFor(slot);
            var id = target.GetInstanceID();
            if (text == null)
                map.Remove(id);
            else
                map[id] = text;
        }

        /// <summary>Returns the override for <paramref name="target"/>, if one exists.</summary>
        internal static bool TryGet(Object target, Slot slot, out string text)
        {
            text = string.Empty;
            if (target == null)
                return false;

            var map = MapFor(slot);
            if (map.Count == 0)
                return false;

            return map.TryGetValue(target.GetInstanceID(), out text!);
        }

        /// <summary>True when <paramref name="target"/> has any override.</summary>
        internal static bool HasAny(Object target)
        {
            if (target == null || IsEmpty)
                return false;

            var id = target.GetInstanceID();
            return Names.ContainsKey(id) || Descriptions.ContainsKey(id);
        }

        /// <summary>Removes every override for <paramref name="target"/>.</summary>
        internal static void Clear(Object target)
        {
            if (target == null)
                return;

            var id = target.GetInstanceID();
            Names.Remove(id);
            Descriptions.Remove(id);
        }

        private static Dictionary<int, string> MapFor(Slot slot) =>
            slot == Slot.Name ? Names : Descriptions;
    }
}
