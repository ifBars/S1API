using S1API.Internal.Entities;

namespace S1API.Tests.Entities;

public sealed class DealerLoadRestorePolicyTests
{
    [Fact]
    public void RecruitingWaitsUntilNativeAwakeAssignsTheDialogueHandler()
    {
        Assert.True(DealerLoadRestorePolicy.MustWaitForNativeAwake(hasDialogueHandler: false));
        Assert.False(DealerLoadRestorePolicy.MustWaitForNativeAwake(hasDialogueHandler: true));
    }

    [Fact]
    public void FailedPartIsReportedAndLaterPartsStillRun()
    {
        var restored = new List<string>();
        var failures = new List<string>();
        void Report(string part, Exception ex) => failures.Add($"{part}: {ex.Message}");

        Assert.False(DealerLoadRestorePolicy.TryRestorePart(
            "recruited state", () => throw new NullReferenceException("no handler"), Report));
        Assert.True(DealerLoadRestorePolicy.TryRestorePart("cash", () => restored.Add("cash"), Report));
        Assert.True(DealerLoadRestorePolicy.TryRestorePart("customers", () => restored.Add("customers"), Report));

        Assert.Equal(new[] { "cash", "customers" }, restored);
        Assert.Equal(new[] { "recruited state: no handler" }, failures);
    }

    [Fact]
    public void NativeRecruitRunsWithTheFlagCleared()
    {
        bool recruited = true;
        bool choicesAdded = false;

        DealerLoadRestorePolicy.RecruitAfterNativeAwake(
            value => recruited = value,
            () =>
            {
                if (recruited)
                    return;
                recruited = true;
                choicesAdded = true;
            });

        Assert.True(recruited);
        Assert.True(choicesAdded);
    }

    [Fact]
    public void FailedRecruitKeepsTheDealerRecruitedForTheNextSave()
    {
        bool recruited = true;

        Assert.Throws<InvalidOperationException>(() => DealerLoadRestorePolicy.RecruitAfterNativeAwake(
            value => recruited = value,
            () => throw new InvalidOperationException()));

        Assert.True(recruited);
    }
}
