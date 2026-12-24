using S1API.Internal.Entities;
using RestoreSource = S1API.Internal.Entities.NPCSavedConversationPolicy.RestoreSource;

namespace S1API.Tests.Entities;

public sealed class NPCSavedConversationPolicyTests
{
    [Fact]
    public void SavedConversationWaitsUntilNativeAwakeAssignsTheDialogueHandler()
    {
        Assert.True(NPCSavedConversationPolicy.MustWaitForNativeAwake(hasDialogueHandler: false));
        Assert.False(NPCSavedConversationPolicy.MustWaitForNativeAwake(hasDialogueHandler: true));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(true, 3)]
    public void DeferredSavedConversationIsAuthoritative(bool hasPreSpawnSnapshot, int liveHistoryCount)
    {
        Assert.Equal(
            RestoreSource.SavedConversation,
            NPCSavedConversationPolicy.SelectRestoreSource(true, hasPreSpawnSnapshot, liveHistoryCount));
    }

    [Fact]
    public void PreSpawnSnapshotStillRestoresOnlyIntoAnEmptyHistory()
    {
        Assert.Equal(
            RestoreSource.PreSpawnSnapshot,
            NPCSavedConversationPolicy.SelectRestoreSource(false, true, 0));
        Assert.Equal(
            RestoreSource.None,
            NPCSavedConversationPolicy.SelectRestoreSource(false, true, 1));
    }

    [Fact]
    public void NothingIsRestoredWithoutSavedOrSnapshotData()
    {
        Assert.Equal(
            RestoreSource.None,
            NPCSavedConversationPolicy.SelectRestoreSource(false, false, 0));
    }

    [Fact]
    public void LaterMessagesFollowTheSavedHistoryInOrder()
    {
        var merged = NPCSavedConversationPolicy.AppendLaterMessages(
            new[] { "saved-1", "saved-2" },
            new[] { "later-1", "later-2" });

        Assert.Equal(new[] { "saved-1", "saved-2", "later-1", "later-2" }, merged);
    }

    [Fact]
    public void SavedHistoryIsReturnedUnchangedWhenNothingArrivedLater()
    {
        var saved = new[] { "saved-1" };

        Assert.Same(saved, NPCSavedConversationPolicy.AppendLaterMessages(saved, null));
        Assert.Same(saved, NPCSavedConversationPolicy.AppendLaterMessages(saved, Array.Empty<string>()));
    }

    [Fact]
    public void MissingSavedHistoryKeepsLaterMessages()
    {
        Assert.Equal(
            new[] { "later-1" },
            NPCSavedConversationPolicy.AppendLaterMessages(null, new[] { "later-1" }));
        Assert.Empty(NPCSavedConversationPolicy.AppendLaterMessages<string>(null, null));
    }

#if MONOMELON
    [Fact]
    public void NativeMessageDataKeepsItsIdentityAndOrder()
    {
        var saved = new ScheduleOne.Persistence.Datas.TextMessageData { MessageID = 1 };
        var later = new ScheduleOne.Persistence.Datas.TextMessageData { MessageID = 2 };

        var merged = NPCSavedConversationPolicy.AppendLaterMessages(new[] { saved }, new[] { later });

        Assert.Same(saved, merged[0]);
        Assert.Same(later, merged[1]);
    }
#endif
}
