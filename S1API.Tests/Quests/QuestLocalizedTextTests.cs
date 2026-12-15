#if MONOMELON
using System.Reflection;
using ScheduleOne.Localization;
using ApiQuest = S1API.Quests.Quest;
using S1Quest = ScheduleOne.Quests.Quest;

namespace S1API.Tests.Quests;

public sealed class QuestLocalizedTextTests
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void EnsureLocalizedTextFillsTheFieldsQuestAwakeDereferences()
    {
        (ApiQuest quest, S1Quest native) = CreateQuest();

        quest.EnsureLocalizedText();

        Assert.NotNull(GetField(native, "_localizedTitle"));
        Assert.NotNull(GetField(native, "_localizedDescription"));
    }

    [Fact]
    public void EnsureLocalizedTextKeepsExistingText()
    {
        (ApiQuest quest, S1Quest native) = CreateQuest();
        var title = new SmartLocalizedString();
        var description = new SmartLocalizedString();
        SetField(native, "_localizedTitle", title);
        SetField(native, "_localizedDescription", description);

        quest.EnsureLocalizedText();

        Assert.Same(title, GetField(native, "_localizedTitle"));
        Assert.Same(description, GetField(native, "_localizedDescription"));
    }

    // The real constructor needs a running game, so the S1API quest is created without it and given its native quest.
    private static (ApiQuest Quest, S1Quest Native) CreateQuest()
    {
        var quest = TestObjectFactory.CreateUninitialized<TestQuest>();
        S1Quest native = TestObjectFactory.CreateUninitialized<S1Quest>();
        typeof(ApiQuest).GetField(nameof(ApiQuest.S1Quest), InstanceFields)!.SetValue(quest, native);
        return (quest, native);
    }

    private static object? GetField(S1Quest quest, string name) =>
        RequireField(name).GetValue(quest);

    private static void SetField(S1Quest quest, string name, object value) =>
        RequireField(name).SetValue(quest, value);

    private static FieldInfo RequireField(string name) =>
        typeof(S1Quest).GetField(name, InstanceFields)
        ?? throw new MissingFieldException(typeof(S1Quest).FullName, name);

    private sealed class TestQuest : ApiQuest
    {
        protected override string Title => "Test";
        protected override string Description => "Test";
    }
}
#endif
