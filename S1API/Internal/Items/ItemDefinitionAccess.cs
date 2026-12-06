#if IL2CPPMELON
using S1CoreItems = Il2CppScheduleOne.Core.Items.Framework;
#elif MONOMELON
using HarmonyLib;
using S1CoreItems = ScheduleOne.Core.Items.Framework;
#endif

using S1API.Internal.Localization;
using UnityEngine;

namespace S1API.Internal.Items
{
    /// <summary>
    /// INTERNAL: The single place S1API writes identity and text onto native item definitions.
    /// </summary>
    /// <remarks>
    /// Since game 0.4.8, <c>ID</c>, <c>Name</c>, <c>Description</c> and <c>Icon</c> are get-only properties backed by
    /// private fields, and the name and description come from a <c>LocalizedString</c>. IDs and icons are written to
    /// the backing fields; plain-string text goes through <see cref="TextOverrides"/>.
    /// </remarks>
    internal static class ItemDefinitionAccess
    {
#if MONOMELON
        private static readonly AccessTools.FieldRef<S1CoreItems.BaseItemDefinition, string> IdField =
            AccessTools.FieldRefAccess<S1CoreItems.BaseItemDefinition, string>("_id");
        private static readonly AccessTools.FieldRef<S1CoreItems.BaseItemDefinition, Sprite> IconField =
            AccessTools.FieldRefAccess<S1CoreItems.BaseItemDefinition, Sprite>("_icon");
#endif

        internal static void SetId(S1CoreItems.BaseItemDefinition definition, string id)
        {
            if (definition == null)
                return;
#if IL2CPPMELON
            definition._id = id;
#else
            IdField(definition) = id;
#endif
        }

        internal static void SetIcon(S1CoreItems.BaseItemDefinition definition, Sprite? icon)
        {
            if (definition == null)
                return;
#if IL2CPPMELON
            definition._icon = icon;
#else
            IconField(definition) = icon!;
#endif
        }

        /// <summary>Sets the plain-string display name. A null name restores the definition's localized name.</summary>
        internal static void SetDisplayName(S1CoreItems.BaseItemDefinition definition, string? name) =>
            TextOverrides.Set(definition, TextOverrides.Slot.Name, name);

        /// <summary>Sets the plain-string description. A null description restores the localized description.</summary>
        internal static void SetDescription(S1CoreItems.BaseItemDefinition definition, string? description) =>
            TextOverrides.Set(definition, TextOverrides.Slot.Description, description);

        /// <summary>
        /// Copies display text from <paramref name="source"/>: a plain-string override when the source has one,
        /// otherwise its localized strings, so a clone of a vanilla item keeps following the game language.
        /// </summary>
        internal static void CopyText(S1CoreItems.BaseItemDefinition target, S1CoreItems.BaseItemDefinition source)
        {
            if (target == null || source == null)
                return;

            target.SetLocalizedName(source.LocalizedStringName);
            target.SetLocalizedDescription(source.LocalizedStringDescription);
            TextOverrides.Set(target, TextOverrides.Slot.Name,
                TextOverrides.TryGet(source, TextOverrides.Slot.Name, out var name) ? name : null);
            TextOverrides.Set(target, TextOverrides.Slot.Description,
                TextOverrides.TryGet(source, TextOverrides.Slot.Description, out var description) ? description : null);
        }
    }
}
