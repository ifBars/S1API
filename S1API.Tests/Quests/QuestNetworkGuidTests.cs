#if MONOMELON
using System.Reflection;
using ApiQuest = S1API.Quests.Quest;
using S1Quest = ScheduleOne.Quests.Quest;

namespace S1API.Tests.Quests;

public sealed class QuestNetworkGuidTests
{
    [Fact]
    public void QuestWithoutGuidIsNotNetworked()
    {
        S1Quest native = TestObjectFactory.CreateUninitialized<S1Quest>();

        Assert.False(ApiQuest.HasNetworkGuid(native));
    }

    [Fact]
    public void MissingQuestIsNotNetworked()
    {
        Assert.False(ApiQuest.HasNetworkGuid(null));
    }

    [Fact]
    public void InitializedQuestIsNetworked()
    {
        S1Quest native = TestObjectFactory.CreateUninitialized<S1Quest>();
        PropertyInfo guid = typeof(S1Quest).GetProperty(nameof(S1Quest.GUID))!;
        guid.SetValue(native, Guid.NewGuid());

        Assert.True(ApiQuest.HasNetworkGuid(native));
    }
}
#endif
