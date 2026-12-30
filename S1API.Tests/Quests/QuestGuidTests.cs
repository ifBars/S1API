using S1API.Quests;

namespace S1API.Tests.Quests;

public sealed class QuestGuidTests
{
    private const string Id = "0f2b7a1c-5d7e-4b52-9b1b-3a4c0d9e1f22";

    [Theory]
    [InlineData(Id)]
    [InlineData("{0F2B7A1C-5D7E-4B52-9B1B-3A4C0D9E1F22}")]
    public void ValidGuidIsStoredInTheGameFormat(string requested)
    {
        Assert.Equal(Id, QuestManager.ResolveGuid(requested, new string?[] { null, "" }));
    }

    [Theory]
    [InlineData("my-quest")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void InvalidGuidIsRejected(string requested)
    {
        Assert.Null(QuestManager.ResolveGuid(requested, Array.Empty<string?>()));
    }

    [Fact]
    public void GuidOfAnotherActiveQuestIsRejected()
    {
        Assert.Null(QuestManager.ResolveGuid(Id, new[] { Id.ToUpperInvariant() }));
    }

    [Theory]
    [InlineData("0f2b7aff-0000-4000-8000-000000000001", null)]
    [InlineData("0f2b7bff-0000-4000-8000-000000000001", Id)]
    public void GuidThatWouldShareASaveFolderIsRejected(string active, string? expected)
    {
        Assert.Equal(expected, QuestManager.ResolveGuid(Id, new[] { active }));
    }
}
