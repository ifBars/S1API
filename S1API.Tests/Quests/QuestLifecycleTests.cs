using System.Runtime.CompilerServices;
using S1API.Internal.Patches;
using S1API.Quests;

namespace S1API.Tests.Quests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class QuestStateCollection
{
    public const string Name = "Quest state";
}

[Collection(QuestStateCollection.Name)]
public sealed class QuestLifecycleTests
{
    [Fact]
    public void OnFailRunsOnceEachTimeTheQuestIsActive()
    {
        int raised = 0;
        TestQuest quest = CreateQuest();
        quest.OnFail += () => raised++;

        quest.RaiseFailOnce();
        quest.RaiseFailOnce();
        Assert.Equal(1, raised);

        quest.OnQuestActive();
        quest.RaiseFailOnce();
        Assert.Equal(2, raised);
    }

    [Fact]
    public void OnDestroyedRunsOnceWhenItDestroysItsOwnObject()
    {
        int destroyed = 0;
        TestQuest quest = CreateQuest();
        quest.Destroyed = () =>
        {
            destroyed++;
            quest.NotifyDestroyed();
        };

        quest.NotifyDestroyed();
        quest.NotifyDestroyed();

        Assert.Equal(1, destroyed);
    }

    [Fact]
    public void ItemsAddedWhileDrainingAreAlsoNotified()
    {
        var pending = new List<string> { "a", "b" };
        var notified = new List<string>();

        bool drained = QuestManager.DrainAll(pending, item =>
        {
            notified.Add(item);
            if (item == "a")
                pending.Add("created by a");
        });

        Assert.True(drained);
        Assert.Equal(new[] { "a", "b", "created by a" }, notified);
        Assert.Empty(pending);
    }

    [Fact]
    public void DrainingStopsWhenTheCallbackAlwaysAddsMore()
    {
        var pending = new List<int> { 0 };

        Assert.False(QuestManager.DrainAll(pending, item => pending.Add(item + 1)));
        Assert.Empty(pending);
    }

    [Fact]
    public void SavedDataOfQuestsThatWereNotRestoredIsDropped()
    {
        try
        {
            QuestPatches.PendingQuestDataByGuid["restored"] = null!;
            QuestPatches.PendingQuestDataByGuid["rejected"] = null!;

            QuestPatches.KeepPendingQuestData(new[] { null, "", "RESTORED" });

            Assert.Equal(new[] { "restored" }, QuestPatches.PendingQuestDataByGuid.Keys);
        }
        finally
        {
            QuestPatches.ResetState();
        }
    }

    // The real constructor builds game objects, which need the game.
    private static TestQuest CreateQuest() =>
        (TestQuest)RuntimeHelpers.GetUninitializedObject(typeof(TestQuest));

    private sealed class TestQuest : Quest
    {
        internal Action? Destroyed;

        protected override string Title => "Test";

        protected override string Description => "Test";

        protected override void OnDestroyed() => Destroyed?.Invoke();
    }
}
