using S1API.Internal.Entities.Suppliers;

namespace S1API.Tests.Entities;

public sealed class SupplierSetupFailuresTests
{
    [Fact]
    public void FirstFailureRollsBackOnceAndReportsOneError()
    {
        var failures = new SupplierSetupFailures();
        int rollbacks = 0;

        string? first = failures.Record(
            7,
            "probe_supplier",
            "Dead drop 'Behind motel office' is already assigned to another supplier stash.",
            () => rollbacks++);
        string? second = failures.Record(
            7,
            "probe_supplier",
            "Dead drop 'Behind motel office' is already assigned to another supplier stash.",
            () => rollbacks++);

        Assert.Equal(1, rollbacks);
        Assert.NotNull(first);
        Assert.Contains("'probe_supplier' was not started", first);
        Assert.Contains("Dead drop 'Behind motel office' is already assigned to another supplier stash.", first);
        Assert.DoesNotContain("stash..", first);
        Assert.Null(second);
        Assert.True(failures.IsFailed(7));
    }

    [Fact]
    public void FailuresAreTrackedPerSupplier()
    {
        var failures = new SupplierSetupFailures();

        failures.Record(1, "first", "reason", () => { });

        Assert.True(failures.IsFailed(1));
        Assert.False(failures.IsFailed(2));
        Assert.NotNull(failures.Record(2, "second", "reason", () => { }));
    }

    [Fact]
    public void RollbackExceptionStillProducesTheSingleError()
    {
        var failures = new SupplierSetupFailures();

        string? error = failures.Record(
            3,
            "probe_supplier",
            "its shop could not be created",
            () => throw new InvalidOperationException("vehicle already despawned"));

        Assert.NotNull(error);
        Assert.Contains("its shop could not be created", error);
        Assert.Contains("Cleanup was incomplete: vehicle already despawned", error);
        Assert.True(failures.IsFailed(3));
    }

    [Fact]
    public void ForgetAndClearAllowANewInstanceToRetry()
    {
        var failures = new SupplierSetupFailures();
        failures.Record(4, "a", "reason", () => { });
        failures.Record(5, "b", "reason", () => { });

        failures.Forget(4);
        Assert.False(failures.IsFailed(4));
        Assert.True(failures.IsFailed(5));

        failures.Clear();
        Assert.False(failures.IsFailed(5));
    }

    [Fact]
    public void ReadySupplierHasNoMissingService()
    {
        Assert.Null(SupplierSetupFailures.FirstMissing(true, true, true, true, true));
    }

    [Theory]
    [InlineData(false, true, true, true, true, "meeting action")]
    [InlineData(true, false, true, true, true, "shop")]
    [InlineData(true, true, false, true, true, "delivery vehicle")]
    [InlineData(true, true, true, false, true, "meeting dialogue")]
    [InlineData(true, true, true, true, false, "stash")]
    [InlineData(false, false, false, false, false, "meeting action")]
    [InlineData(true, false, false, false, false, "shop")]
    public void FirstMissingNamesTheEarliestServiceInSetupOrder(
        bool meeting,
        bool shop,
        bool vehicle,
        bool dialogue,
        bool stash,
        string expected)
    {
        string? missing = SupplierSetupFailures.FirstMissing(meeting, shop, vehicle, dialogue, stash);

        Assert.NotNull(missing);
        Assert.Contains(expected, missing);
    }
}
