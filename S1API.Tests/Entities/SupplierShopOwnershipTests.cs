using S1API.Internal.Entities.Suppliers;

namespace S1API.Tests.Entities;

public sealed class SupplierShopOwnershipTests
{
    [Fact]
    public void GeneratedShopCodeIsTheDurableDeliveryKey()
    {
        // Persisted in DeliveryInstance.ShopCode; it must never change for an existing supplier ID.
        Assert.Equal(
            "s1api_supplier_example_supplier_npc_4cc3c60f",
            SupplierRuntimeIds.GetShopCode("example_supplier_npc"));
    }

    [Theory]
    [InlineData("example_supplier_npc")]
    [InlineData("ifbars.moredrugs:npcs/disco-davey")]
    public void GeneratedShopCodesAreOwned(string stableId)
    {
        Assert.True(SupplierRuntimeIds.IsOwnedShopCode(SupplierRuntimeIds.GetShopCode(stableId)));
    }

    [Fact]
    public void OwnershipMatchIgnoresCase()
    {
        Assert.True(SupplierRuntimeIds.IsOwnedShopCode("S1API_SUPPLIER_example_supplier_npc_4cc3c60f"));
    }

    [Theory]
    [InlineData("Tess Supplier")] // native Supplier.Start renames the generated shop to its LongDisplayName
    [InlineData("vanilla_supplier_shop")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void DisplayNamesAndVanillaCodesAreNotOwned(string? value)
    {
        Assert.False(SupplierRuntimeIds.IsOwnedShopCode(value));
    }
}
