using S1API.Internal.Entities;

namespace S1API.Tests.Entities;

public sealed class NPCRelationshipReplicationTests
{
    private static readonly NPCRelationshipReplication.State LockedAtSpawn = new(false, 2f);

    [Fact]
    public void UnlockAppliedAfterSpawnIsSentToObservers()
    {
        Assert.True(NPCRelationshipReplication.ShouldSendToObservers(
            isServer: true,
            isSpawned: true,
            LockedAtSpawn,
            new NPCRelationshipReplication.State(true, 2f)));
    }

    [Fact]
    public void DeltaAppliedAfterSpawnIsSentToObservers()
    {
        Assert.True(NPCRelationshipReplication.ShouldSendToObservers(
            isServer: true,
            isSpawned: true,
            LockedAtSpawn,
            new NPCRelationshipReplication.State(false, 4f)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnchangedStateIsNotResent(bool unlocked)
    {
        var state = new NPCRelationshipReplication.State(unlocked, 3f);

        Assert.False(NPCRelationshipReplication.ShouldSendToObservers(
            isServer: true,
            isSpawned: true,
            state,
            state));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void OnlyASpawnedServerNpcSends(bool isServer, bool isSpawned)
    {
        Assert.False(NPCRelationshipReplication.ShouldSendToObservers(
            isServer,
            isSpawned,
            LockedAtSpawn,
            new NPCRelationshipReplication.State(true, 2f)));
    }
}
