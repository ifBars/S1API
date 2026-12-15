#if MONOMELON
using System.Reflection;
using ScheduleOne.Localization;
using S1Quest = ScheduleOne.Quests.Quest;

namespace S1API.Tests.Quests;

public sealed class QuestLocalizedTextTests
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void EnsureLocalizedTextFillsTheFieldsQuestAwakeDereferences()
    {
        S1Quest quest = TestObjectFactory.CreateUninitialized<S1Quest>();

        global::S1API.Quests.Quest.EnsureLocalizedText(quest);

        Assert.NotNull(GetField(quest, "_localizedTitle"));
        Assert.NotNull(GetField(quest, "_localizedDescription"));
    }

    [Fact]
    public void EnsureLocalizedTextKeepsExistingText()
    {
        S1Quest quest = TestObjectFactory.CreateUninitialized<S1Quest>();
        var title = new SmartLocalizedString();
        var description = new SmartLocalizedString();
        SetField(quest, "_localizedTitle", title);
        SetField(quest, "_localizedDescription", description);

        global::S1API.Quests.Quest.EnsureLocalizedText(quest);

        Assert.Same(title, GetField(quest, "_localizedTitle"));
        Assert.Same(description, GetField(quest, "_localizedDescription"));
    }

    private static object? GetField(S1Quest quest, string name) =>
        RequireField(name).GetValue(quest);

    private static void SetField(S1Quest quest, string name, object value) =>
        RequireField(name).SetValue(quest, value);

    private static FieldInfo RequireField(string name) =>
        typeof(S1Quest).GetField(name, InstanceFields)
        ?? throw new MissingFieldException(typeof(S1Quest).FullName, name);
}
#endif
