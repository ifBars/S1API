using S1API.Internal.Entities;

namespace S1API.Tests.Entities;

public sealed class DealerCashRestorePolicyTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void RpcIsOnlySentOnceTheDealerIsClientInitialized(bool isClientInitialized, bool expected)
    {
        Assert.Equal(expected, DealerCashRestorePolicy.CanSendRpcNow(isClientInitialized));
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.005f, false)]
    [InlineData(0.01f, true)]
    [InlineData(2500f, true)]
    public void DeferredRestoreOnlyRunsForSavedCash(float savedCash, bool expected)
    {
        Assert.Equal(expected, DealerCashRestorePolicy.NeedsDeferredRestore(savedCash));
    }

    [Theory]
    [InlineData(2500f, 2500f, true)]
    [InlineData(2500f, 0f, false)]
    [InlineData(0f, 0f, true)]
    public void LocalWriteLandedComparesTheSavedValue(float savedCash, float currentCash, bool expected)
    {
        Assert.Equal(expected, DealerCashRestorePolicy.LocalWriteLanded(savedCash, currentCash));
    }

    [Theory]
    [InlineData(2500f, 0f, 2500f)]
    [InlineData(2500f, 0.005f, 2500f)]
    [InlineData(2500f, 2500f, 2500f)]
    [InlineData(2500f, 40f, 40f)]
    public void CashAfterSpawnNeverOverwritesHeldCash(float savedCash, float currentCash, float expected)
    {
        Assert.Equal(expected, DealerCashRestorePolicy.CashAfterSpawn(savedCash, currentCash));
    }
}
