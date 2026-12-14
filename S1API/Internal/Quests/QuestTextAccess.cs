#if IL2CPPMELON
using S1Localization = Il2CppScheduleOne.Localization;
using S1Quests = Il2CppScheduleOne.Quests;
#elif MONOMELON
using System;
using System.Reflection;
using HarmonyLib;
using S1Localization = ScheduleOne.Localization;
using S1Quests = ScheduleOne.Quests;
#endif

namespace S1API.Internal.Quests
{
    /// <summary>
    /// INTERNAL: Gives native quests that S1API builds in code the localized text holders a scene quest gets from
    /// serialization.
    /// </summary>
    /// <remarks>
    /// Game 0.4.8 stores quest text in the private serialized fields <c>_localizedTitle</c> and
    /// <c>_localizedDescription</c>, and <c>Quest.Awake</c> subscribes to <c>_localizedTitle</c> without a null check.
    /// A component added with <c>AddComponent</c> leaves both fields null, so they must be filled before the quest's
    /// GameObject is activated. The empty holders match what the game's own <c>SetTitleReplacement</c> creates.
    /// Il2CppInterop exposes the fields as properties; Mono writes them through reflection.
    /// </remarks>
    internal static class QuestTextAccess
    {
#if MONOMELON
        private static readonly FieldInfo LocalizedTitleField = RequireField("_localizedTitle");
        private static readonly FieldInfo LocalizedDescriptionField = RequireField("_localizedDescription");

        private static FieldInfo RequireField(string name) =>
            AccessTools.Field(typeof(S1Quests.Quest), name)
            ?? throw new MissingFieldException(typeof(S1Quests.Quest).FullName, name);

        private static void EnsureField(FieldInfo field, S1Quests.Quest quest)
        {
            if (field.GetValue(quest) is null)
                field.SetValue(quest, new S1Localization.SmartLocalizedString());
        }
#endif

        /// <summary>
        /// INTERNAL: Creates empty localized title and description holders on <paramref name="quest"/> where missing.
        /// </summary>
        /// <param name="quest">A native quest whose GameObject is still inactive.</param>
        internal static void EnsureLocalizedText(S1Quests.Quest quest)
        {
#if IL2CPPMELON
            if (quest._localizedTitle is null)
                quest._localizedTitle = new S1Localization.SmartLocalizedString();
            if (quest._localizedDescription is null)
                quest._localizedDescription = new S1Localization.SmartLocalizedString();
#else
            EnsureField(LocalizedTitleField, quest);
            EnsureField(LocalizedDescriptionField, quest);
#endif
        }
    }
}
