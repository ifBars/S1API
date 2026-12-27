#if MONOMELON
using System.Reflection;
using S1API.Internal.Entities;
using S1API.Internal.Localization;
using ScheduleOne.Core.Localization;
using ScheduleOne.ItemFramework;
using ScheduleOne.Messaging;
using ScheduleOne.NPCs.Framework;
using ScheduleOne.UI.Phone;

namespace S1API.Tests.Entities;

/// <summary>
/// Game 0.4.8 dealer and supplier deep copies dereference <c>_unlockHint</c>, which a freshly created data object
/// leaves null (issue #481).
/// </summary>
public sealed class NPCUnlockHintTests
{
    private static readonly FieldInfo DealerHintField =
        typeof(DealerNPCData).GetField("_unlockHint", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly FieldInfo SupplierHintField =
        typeof(SupplierNPCData).GetField("_unlockHint", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [Fact]
    public void FreshDealerDataCannotBeDeepCopiedWithoutAnUnlockHint()
    {
        DealerNPCData data = WithEmptyArrays(new DealerNPCData());

        Assert.Null(DealerHint(data));
        Assert.Throws<NullReferenceException>(() => data.GetDeepCopy());
    }

    [Fact]
    public void FreshDealerDataDeepCopiesOnceTheHintIsEnsured()
    {
        DealerNPCData data = WithEmptyArrays(new DealerNPCData());

        NpcUnlockHints.EnsurePresent(data, () => null);

        Assert.NotNull(DealerHint(data));
        DealerNPCData copy = Assert.IsType<DealerNPCData>(data.GetDeepCopy());
        Assert.NotNull(DealerHint(copy));
        Assert.NotSame(DealerHint(data), DealerHint(copy));
    }

    // Customer.RecommendDealer shows Dealer.GetUnlockHint() for every dealer it recommends, custom ones included.
    [Fact]
    public void FreshDealerDataGetsACopyOfTheNativeDealerHint()
    {
        var data = new DealerNPCData();
        LocalizableString nativeHint = LocalizableStrings.SetPlainText(null, "native dealer hint");

        NpcUnlockHints.EnsurePresent(data, () => nativeHint);

        LocalizableString? hint = DealerHint(data);
        Assert.NotNull(hint);
        Assert.NotSame(nativeHint, hint);
        Assert.Equal("native dealer hint", hint!.Value);
    }

    [Fact]
    public void FreshDealerDataFallsBackToThePlainHintWithoutANativeDealer()
    {
        var data = new DealerNPCData();

        NpcUnlockHints.EnsurePresent(data, () => null);

        LocalizableString? hint = DealerHint(data);
        Assert.NotNull(hint);
        Assert.Equal(LocalizableString.EMode.NonLocalized, hint!.Mode);
        Assert.Equal(NpcUnlockHints.FallbackDealerHint, hint.Value);
    }

    [Fact]
    public void ExistingDealerHintIsKeptWithoutLookingForANativeOne()
    {
        var dealer = new DealerNPCData();
        LocalizableString dealerHint = LocalizableStrings.SetPlainText(null, "dealer hint");
        DealerHintField.SetValue(dealer, dealerHint);
        bool looked = false;

        NpcUnlockHints.EnsurePresent(dealer, () =>
        {
            looked = true;
            return null;
        });

        Assert.Same(dealerHint, DealerHint(dealer));
        Assert.False(looked);
    }

    [Fact]
    public void FreshSupplierDataDeepCopiesOnceTheHintIsEnsured()
    {
        SupplierNPCData data = WithEmptyArrays(new SupplierNPCData());
        data.DeliveryShopListings = Array.Empty<PhoneShopInterface.Listing>();

        Assert.Throws<NullReferenceException>(() => data.GetDeepCopy());

        NpcUnlockHints.EnsurePresent(data);

        Assert.IsType<SupplierNPCData>(data.GetDeepCopy());
    }

    [Fact]
    public void ExistingHintsAreKept()
    {
        var dealer = new DealerNPCData();
        LocalizableString dealerHint = LocalizableStrings.SetPlainText(null, "dealer hint");
        DealerHintField.SetValue(dealer, dealerHint);
        var supplier = new SupplierNPCData();
        LocalizableString supplierHint = LocalizableStrings.SetPlainText(null, "supplier hint");
        SupplierHintField.SetValue(supplier, supplierHint);

        NpcUnlockHints.EnsurePresent(dealer);
        NpcUnlockHints.EnsurePresent(supplier);

        Assert.Same(dealerHint, DealerHint(dealer));
        Assert.Same(supplierHint, SupplierHint(supplier));
    }

    [Fact]
    public void SupplierTextIsWrittenIntoAMissingHint()
    {
        var supplier = new SupplierNPCData();

        NpcUnlockHints.SetSupplierText(supplier, "order from {Name}");

        Assert.NotNull(SupplierHint(supplier));
    }

    [Fact]
    public void PlainDataIsIgnored()
    {
        NPCData data = WithEmptyArrays(new NPCData());

        NpcUnlockHints.EnsurePresent(data);

        Assert.IsType<NPCData>(data.GetDeepCopy());
    }

    // NPCDataAccess.PrepareData fills these for every fresh data object before it is copied.
    private static T WithEmptyArrays<T>(T data) where T : NPCData
    {
        data.Inventory.RandomInventoryItems = Array.Empty<Inventory.WeightedItem>();
        data.Inventory.StartingInventoryItems = Array.Empty<ItemDefinition>();
        data.Messaging.ConversationCategories = Array.Empty<EConversationCategory>();
        data.Appearance.AlternativeAppearances = Array.Empty<Appearance.LabelledAppearance>();
        data.Appearance.AlternativeOutfits = Array.Empty<Appearance.LabelledOutfit>();
        return data;
    }

    private static LocalizableString? DealerHint(DealerNPCData data) =>
        (LocalizableString?)DealerHintField.GetValue(data);

    private static LocalizableString? SupplierHint(SupplierNPCData data) =>
        (LocalizableString?)SupplierHintField.GetValue(data);
}
#endif
