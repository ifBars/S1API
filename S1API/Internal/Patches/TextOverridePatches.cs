#if IL2CPPMELON
using S1CoreItems = Il2CppScheduleOne.Core.Items.Framework;
using S1Effects = Il2CppScheduleOne.Effects;
using S1EntityFramework = Il2CppScheduleOne.EntityFramework;
using S1Quests = Il2CppScheduleOne.Quests;
using LocalizedString = Il2CppUnityEngine.Localization.LocalizedString;
#elif MONOMELON
using S1CoreItems = ScheduleOne.Core.Items.Framework;
using S1Effects = ScheduleOne.Effects;
using S1EntityFramework = ScheduleOne.EntityFramework;
using S1Quests = ScheduleOne.Quests;
using LocalizedString = UnityEngine.Localization.LocalizedString;
#endif

using HarmonyLib;
using S1API.Internal.Localization;

namespace S1API.Internal.Patches
{
    // Each target type has its own patch class: MelonLoader applies patch classes independently, so a target that
    // fails to resolve on a future game build only disables that one override. Getters use skipping prefixes rather
    // than postfixes: an object S1API builds in code may lack the localized backing data the original getter
    // dereferences, and a postfix never runs when the original throws.

    /// <summary>
    /// INTERNAL: Returns S1API plain-string names and descriptions for custom item definitions.
    /// </summary>
    [HarmonyPatch(typeof(S1CoreItems.BaseItemDefinition))]
    internal static class ItemDefinitionTextPatches
    {
        [HarmonyPatch(nameof(S1CoreItems.BaseItemDefinition.Name), MethodType.Getter)]
        [HarmonyPrefix]
        private static bool NamePrefix(S1CoreItems.BaseItemDefinition __instance, ref string __result)
        {
            if (TextOverrides.IsEmpty || !TextOverrides.TryGet(__instance, TextOverrides.Slot.Name, out var text))
                return true;
            __result = text;
            return false;
        }

        [HarmonyPatch(nameof(S1CoreItems.BaseItemDefinition.Description), MethodType.Getter)]
        [HarmonyPrefix]
        private static bool DescriptionPrefix(S1CoreItems.BaseItemDefinition __instance, ref string __result)
        {
            if (TextOverrides.IsEmpty || !TextOverrides.TryGet(__instance, TextOverrides.Slot.Description, out var text))
                return true;
            __result = text;
            return false;
        }
    }

    /// <summary>
    /// INTERNAL: Returns S1API plain-string names for custom effects.
    /// </summary>
    [HarmonyPatch(typeof(S1Effects.Effect))]
    internal static class EffectTextPatches
    {
        [HarmonyPatch(nameof(S1Effects.Effect.Name), MethodType.Getter)]
        [HarmonyPrefix]
        private static bool NamePrefix(S1Effects.Effect __instance, ref string __result)
        {
            if (TextOverrides.IsEmpty || !TextOverrides.TryGet(__instance, TextOverrides.Slot.Name, out var text))
                return true;
            __result = text;
            return false;
        }
    }

    /// <summary>
    /// INTERNAL: Returns S1API plain-string titles and descriptions for custom quests.
    /// </summary>
    /// <remarks>
    /// <c>EnglishTitle</c> queries the string database directly, which fails for a quest without a localized title,
    /// so it is replaced outright for overridden quests.
    /// </remarks>
    [HarmonyPatch(typeof(S1Quests.Quest))]
    internal static class QuestTextPatches
    {
        [HarmonyPatch(nameof(S1Quests.Quest.DisplayTitle), MethodType.Getter)]
        [HarmonyPrefix]
        private static bool DisplayTitlePrefix(S1Quests.Quest __instance, ref string __result)
        {
            if (TextOverrides.IsEmpty || !TextOverrides.TryGet(__instance, TextOverrides.Slot.Name, out var text))
                return true;
            __result = text;
            return false;
        }

        [HarmonyPatch(nameof(S1Quests.Quest.DisplayDescription), MethodType.Getter)]
        [HarmonyPrefix]
        private static bool DisplayDescriptionPrefix(S1Quests.Quest __instance, ref string __result)
        {
            if (TextOverrides.IsEmpty || !TextOverrides.TryGet(__instance, TextOverrides.Slot.Description, out var text))
                return true;
            __result = text;
            return false;
        }

        [HarmonyPatch(nameof(S1Quests.Quest.EnglishTitle), MethodType.Getter)]
        [HarmonyPrefix]
        private static bool EnglishTitlePrefix(S1Quests.Quest __instance, ref string __result)
        {
            if (TextOverrides.IsEmpty)
                return true;
            if (!TextOverrides.TryGet(__instance, TextOverrides.Slot.Name, out var text))
                return true;
            __result = text;
            return false;
        }
    }

    /// <summary>
    /// INTERNAL: Returns S1API plain-string titles for custom quest entries.
    /// </summary>
    [HarmonyPatch(typeof(S1Quests.QuestEntry))]
    internal static class QuestEntryTextPatches
    {
        [HarmonyPatch(nameof(S1Quests.QuestEntry.DisplayTitle), MethodType.Getter)]
        [HarmonyPrefix]
        private static bool DisplayTitlePrefix(S1Quests.QuestEntry __instance, ref string __result)
        {
            if (TextOverrides.IsEmpty || !TextOverrides.TryGet(__instance, TextOverrides.Slot.Name, out var text))
                return true;
            __result = text;
            return false;
        }
    }

    /// <summary>
    /// INTERNAL: Lets the management UI fall back to the item's display name for custom buildables.
    /// </summary>
    /// <remarks>
    /// Station configurations show the localized default name directly when one is supplied. A custom buildable has
    /// no localized name, so returning <c>null</c> makes the name field use <c>GetDefaultManagementName</c>, which
    /// reads the overridden item name.
    /// </remarks>
    [HarmonyPatch(typeof(S1EntityFramework.BuildableItem), nameof(S1EntityFramework.BuildableItem.GetDefaultManagementLocalizedString))]
    internal static class BuildableManagementNamePatches
    {
        [HarmonyPostfix]
        private static void Postfix(S1EntityFramework.BuildableItem __instance, ref LocalizedString __result)
        {
            if (TextOverrides.IsEmpty)
                return;
            var definition = __instance?.ItemInstance?.Definition;
            if (definition != null && TextOverrides.TryGet(definition, TextOverrides.Slot.Name, out _))
                __result = null!;
        }
    }
}
