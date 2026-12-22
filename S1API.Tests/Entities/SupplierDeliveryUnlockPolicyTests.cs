using S1API.Internal.Entities.Suppliers;

namespace S1API.Tests.Entities;

public sealed class SupplierDeliveryUnlockPolicyTests
{
    [Fact]
    public void RestoredSupplierEnablesDeliveriesWithoutAnnouncing()
    {
        Assert.Equal(
            SupplierDeliveryUnlockAction.RestoreSilently,
            SupplierDeliveryUnlockPolicy.Resolve(
                isServerInitialized: true,
                relationDelta: 5f,
                deliveriesEnabled: false,
                relationshipLoadedFromSave: true));
    }

    [Fact]
    public void SupplierWithoutSavedRelationshipKeepsNativeUnlockFlow()
    {
        Assert.Equal(
            SupplierDeliveryUnlockAction.ApplyNativeUnlock,
            SupplierDeliveryUnlockPolicy.Resolve(
                isServerInitialized: true,
                relationDelta: 5f,
                deliveriesEnabled: false,
                relationshipLoadedFromSave: false));
    }

    [Theory]
    [InlineData(false, 5f, false, true)]
    [InlineData(false, 5f, false, false)]
    [InlineData(true, 5f, true, true)]
    [InlineData(true, 5f, true, false)]
    [InlineData(true, 4.99f, false, true)]
    [InlineData(true, 0f, false, false)]
    public void NothingToReconcile(
        bool isServerInitialized,
        float relationDelta,
        bool deliveriesEnabled,
        bool relationshipLoadedFromSave)
    {
        Assert.Equal(
            SupplierDeliveryUnlockAction.None,
            SupplierDeliveryUnlockPolicy.Resolve(
                isServerInitialized,
                relationDelta,
                deliveriesEnabled,
                relationshipLoadedFromSave));
    }
}
