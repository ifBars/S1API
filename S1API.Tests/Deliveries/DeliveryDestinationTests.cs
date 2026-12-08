using System.Reflection;
using S1API.Deliveries;
using S1API.Internal.Deliveries;
using UnityEngine;

#if IL2CPPMELON
using S1Delivery = Il2CppScheduleOne.Delivery;
using S1DeliveryUi = Il2CppScheduleOne.UI.Phone.Delivery;
using S1GameTime = Il2CppScheduleOne.GameTime;
using S1Property = Il2CppScheduleOne.Property;
#elif MONOMELON
using S1Delivery = ScheduleOne.Delivery;
using S1DeliveryUi = ScheduleOne.UI.Phone.Delivery;
using S1GameTime = ScheduleOne.GameTime;
using S1Property = ScheduleOne.Property;
#endif

namespace S1API.Tests.Deliveries;

/// <summary>
/// The delivery destination tests share the runtime's static registrations and its <c>GameLifecycle</c> hook, so they
/// never run in parallel with each other.
/// </summary>
[CollectionDefinition("DeliveryDestinations", DisableParallelization = true)]
public sealed class DeliveryDestinationsCollection
{
}

[Collection("DeliveryDestinations")]
public sealed class DeliveryDestinationTests : IDisposable
{
    private const BindingFlags InstanceMembers =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public DeliveryDestinationTests()
    {
        DeliveryDestinationRuntime.ResetForTesting();
    }

    public void Dispose()
    {
        DeliveryDestinationRuntime.ResetForTesting();
    }

    // --- patch targets and members the runtime binds ---------------------------------------------------

    [Fact]
    public void PatchTargetsExistInTargetRuntime()
    {
        MethodInfo? bay = typeof(S1Delivery.DeliveryManager).GetMethod("IsLoadingBayFree", InstanceMembers);
        Assert.NotNull(bay);
        Assert.Equal(
            new[] { typeof(S1Property.Property), typeof(int) },
            Array.ConvertAll(bay!.GetParameters(), p => p.ParameterType));
        Assert.Equal(typeof(bool), bay.ReturnType);

        Assert.NotNull(typeof(S1Delivery.DeliveryInstance).GetMethod("AddItemsToDeliveryVehicle", InstanceMembers));
        Assert.NotNull(typeof(S1Delivery.DeliveryInstance).GetMethod("SetStatus", InstanceMembers));
        Assert.NotNull(typeof(S1DeliveryUi.DeliveryShop).GetMethod("GetPotentialDestinations", InstanceMembers));
        Assert.NotNull(typeof(S1DeliveryUi.DeliveryShop).GetMethod("RefreshDestinationUI", InstanceMembers));
        Assert.NotNull(typeof(S1DeliveryUi.DeliveryShop).GetMethod("RefreshLoadingDockUI", InstanceMembers));
        Assert.NotNull(typeof(S1DeliveryUi.DeliveryShop).GetMethod("SubmitOrder", InstanceMembers));
    }

    [Fact]
    public void FallbackMembersExistInTargetRuntime()
    {
        MethodInfo? state = typeof(S1Delivery.DeliveryManager).GetMethod("SetDeliveryState", InstanceMembers);
        Assert.NotNull(state);
        Assert.Equal(
            new[] { typeof(string), typeof(S1Delivery.EDeliveryStatus) },
            Array.ConvertAll(state!.GetParameters(), p => p.ParameterType));

        Assert.NotNull(typeof(S1DeliveryUi.DeliveryShop).GetMethod("GetDeliveryCost", InstanceMembers));
        Assert.NotNull(typeof(S1DeliveryUi.DeliveryApp).GetMethod("GetShop", InstanceMembers));
        Assert.NotNull(typeof(S1GameTime.TimeManager).GetMethod("GetTotalMinSum", InstanceMembers));
        Assert.NotNull(typeof(S1DeliveryUi.DeliveryShop).GetProperty("MatchingShop"));
        Assert.True(typeof(S1DeliveryUi.DeliveryShop).GetMethod("RefreshLoadingDockUI", InstanceMembers)!.IsPublic);
        Assert.NotNull(typeof(S1Delivery.LoadingDock).GetProperty("IsDestroyed")!.GetSetMethod());
    }

    [Fact]
    public void HoldsNoLongerPatchTheTickTheStateChangeTheSaveOrTheVanLoad()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        Type patches = typeof(global::S1API.Internal.Patches.DeliveryDestinationPatches);

        Assert.Null(patches.GetMethod("OnTimePassPrefix", flags));
        Assert.Null(patches.GetMethod("OnTimePassFinalizer", flags));
        Assert.Null(patches.GetMethod("SetDeliveryStatePrefix", flags));
        Assert.Null(patches.GetMethod("GetSaveStringPrefix", flags));
        Assert.Null(patches.GetMethod("LandVehicleLoadPostfix", flags));
        Assert.NotNull(patches.GetMethod("IsLoadingBayFreePrefix", flags));
        Assert.NotNull(patches.GetMethod("AddItemsToDeliveryVehiclePrefix", flags));
    }

    [Fact]
    public void DeliveryShopDockMembersExist()
    {
        Type shop = typeof(S1DeliveryUi.DeliveryShop);

        Assert.NotNull((MemberInfo?)shop.GetField("_loadingDockDropdown", InstanceMembers) ?? shop.GetProperty("_loadingDockDropdown", InstanceMembers));
        // The one-line setter LoadingDockDropdownSelected must stay unpatched (IL2CPP folds identical bodies).
        Assert.Null(typeof(global::S1API.Internal.Patches.DeliveryDestinationPatches).GetMethod("LoadingDockDropdownSelectedPrefix",
            BindingFlags.Static | BindingFlags.NonPublic));
#if MONOMELON
        // The Mono runtime binds both members with AccessTools.Field.
        Assert.NotNull(shop.GetField("loadingDockIndex", InstanceMembers));
        Assert.NotNull(shop.GetField("destinationProperty", InstanceMembers));
#else
        Assert.NotNull((MemberInfo?)shop.GetField("loadingDockIndex", InstanceMembers) ?? shop.GetProperty("loadingDockIndex", InstanceMembers));
        Assert.NotNull((MemberInfo?)shop.GetField("destinationProperty", InstanceMembers) ?? shop.GetProperty("destinationProperty", InstanceMembers));
#endif
    }

    // --- registration ----------------------------------------------------------------------------------

    [Fact]
    public void RegistryExposesTheDestinationMethods()
    {
        Type registry = typeof(DeliveryRegistry);

        Assert.Equal(typeof(IDisposable), registry.GetMethod(nameof(DeliveryRegistry.AddDestination))!.ReturnType);
        Assert.Equal(typeof(IDisposable), registry.GetMethod(nameof(DeliveryRegistry.AddLoadingDock))!.ReturnType);
        Assert.Equal(typeof(IDisposable), registry.GetMethod(nameof(DeliveryRegistry.AddArrivalHold))!.ReturnType);
        Assert.NotNull(registry.GetMethod(nameof(DeliveryRegistry.RefreshLoadingDocks)));
        Assert.Equal(
            typeof(Func<Transform?>),
            registry.GetMethod(nameof(DeliveryRegistry.AddLoadingDock))!.GetParameters()[1].ParameterType);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => DeliveryRegistry.AddDestination(null!, () => true));
        Assert.Throws<ArgumentNullException>(() => DeliveryRegistry.AddLoadingDock(null!, () => null));
        Assert.Throws<ArgumentNullException>(() => DeliveryRegistry.AddArrivalHold(null!));
    }

    [Fact]
    public void ArrivalHoldIsRemovedOnceOnDispose()
    {
        IDisposable first = DeliveryRegistry.AddArrivalHold(_ => true);
        IDisposable second = DeliveryRegistry.AddArrivalHold(_ => false);
        Assert.Equal(2, DeliveryDestinationRuntime.HoldCount);
        Assert.True(DeliveryDestinationRuntime.LifecycleHookedForTesting);

        first.Dispose();
        first.Dispose();

        Assert.Equal(1, DeliveryDestinationRuntime.HoldCount);
        second.Dispose();
        Assert.Equal(0, DeliveryDestinationRuntime.HoldCount);
    }

    [Fact]
    public void RefreshWithoutRegistrationsDoesNothing()
    {
        DeliveryRegistry.RefreshLoadingDocks();

        Assert.Equal(0, DeliveryDestinationRuntime.DockCount);
    }

    // --- dock numbering --------------------------------------------------------------------------------

    [Fact]
    public void DockSlotsFollowRegistrationOrder()
    {
        Assert.Equal(0, DeliveryDestinationRuntime.FreeSlot(Array.Empty<int>()));
        Assert.Equal(1, DeliveryDestinationRuntime.FreeSlot(new[] { 0 }));
        Assert.Equal(2, DeliveryDestinationRuntime.FreeSlot(new[] { 1, 0 }));
    }

    [Fact]
    public void DisposedRegistrationFreesItsSlotForTheNextOneOnly()
    {
        // Slots 0 and 2 are live, slot 1 was disposed: the next registration takes 1, the one after that 3.
        Assert.Equal(1, DeliveryDestinationRuntime.FreeSlot(new[] { 0, 2 }));
        Assert.Equal(3, DeliveryDestinationRuntime.FreeSlot(new[] { 0, 1, 2 }));
    }

    [Fact]
    public void LayoutPutsSlotsAfterTheOwnDocksAndKeepsEmptySlotsAsPlaceholders()
    {
        var native = new FakeDock("native");
        var b = new FakeDock("b");
        var current = new List<FakeDock?> { native };

        List<FakeDock?> docks = DeliveryDestinationRuntime.LayoutDocks(current, 1, 0, new FakeDock?[] { null, b }, Placeholder);

        Assert.Equal(3, docks.Count);
        Assert.Same(native, docks[0]);
        Assert.True(docks[1]!.IsPlaceholder);
        Assert.Equal("placeholder 0", docks[1]!.Name);
        Assert.Same(b, docks[2]);
    }

    [Fact]
    public void LayoutReplacesOnlyItsOwnSlotsAndKeepsDocksAppendedAfterThem()
    {
        var native = new FakeDock("native");
        var a = new FakeDock("a");
        var b = new FakeDock("b");
        var foreign = new FakeDock("foreign");
        // The previous layout wrote two slots (a, b); another mod appended a dock after them.
        var current = new List<FakeDock?> { native, a, b, foreign };

        List<FakeDock?> docks = DeliveryDestinationRuntime.LayoutDocks(current, 1, 2, new FakeDock?[] { a, null }, Placeholder);

        Assert.Equal(4, docks.Count);
        Assert.Same(native, docks[0]);
        Assert.Same(a, docks[1]);
        Assert.True(docks[2]!.IsPlaceholder);
        Assert.Same(foreign, docks[3]);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(3, 2, false)]
    [InlineData(3, -1, true)]
    public void DockIsMissingOutsideTheArray(int count, int index, bool missing)
    {
        Assert.Equal(missing, DeliveryDestinationRuntime.IsDockMissing(count, index));
    }

    [Fact]
    public void ProviderThatRefreshesIsNotAskedAgainInsideItsOwnCall()
    {
        object registration = new object();
        int calls = 0;
        bool nestedAsked = true;
        Func<Transform?> provider = null!;
        provider = () =>
        {
            calls++;
            if (calls < 5)
                nestedAsked = DeliveryDestinationRuntime.AskProvider(registration, provider, "P", "test", out _);
            return null;
        };

        Assert.True(DeliveryDestinationRuntime.AskProvider(registration, provider, "P", "test", out Transform? dock));

        Assert.Null(dock);
        Assert.Equal(1, calls);
        Assert.False(nestedAsked);
        Assert.True(DeliveryDestinationRuntime.AskProvider(registration, () => null, "P", "test", out _));
        Assert.True(DeliveryDestinationRuntime.AskProvider(new object(), provider, "P", "test", out _));
    }

    // --- arrival holds and the fallback ----------------------------------------------------------------

    [Fact]
    public void FirstHoldThatAppliesNamesItsOwner()
    {
        using IDisposable free = DeliveryDestinationRuntime.AddArrivalHold(_ => false);
        using IDisposable held = DeliveryDestinationRuntime.AddArrivalHold(_ => true);
        var wrapped = new Delivery(TestObjectFactory.CreateUninitialized<S1Delivery.DeliveryInstance>());

        string owner = typeof(DeliveryDestinationTests).Assembly.GetName().Name!;
        Assert.Equal("held by " + owner, DeliveryDestinationRuntime.AskHolds(wrapped, "d1"));
    }

    [Fact]
    public void HoldThatDisposesItselfDoesNotHold()
    {
        IDisposable? self = null;
        int laterCalls = 0;
        self = DeliveryDestinationRuntime.AddArrivalHold(_ =>
        {
            self!.Dispose();
            return true;
        });
        using IDisposable later = DeliveryDestinationRuntime.AddArrivalHold(_ =>
        {
            laterCalls++;
            return false;
        });

        var wrapped = new Delivery(TestObjectFactory.CreateUninitialized<S1Delivery.DeliveryInstance>());

        Assert.Null(DeliveryDestinationRuntime.AskHolds(wrapped, "d1"));
        Assert.Equal(1, laterCalls);
        Assert.Equal(1, DeliveryDestinationRuntime.HoldCount);
    }

    [Fact]
    public void HoldDisposedByAnEarlierHoldIsNotAsked()
    {
        IDisposable? second = null;
        int secondCalls = 0;
        using IDisposable first = DeliveryDestinationRuntime.AddArrivalHold(_ =>
        {
            second!.Dispose();
            return false;
        });
        second = DeliveryDestinationRuntime.AddArrivalHold(_ =>
        {
            secondCalls++;
            return true;
        });
        int thirdCalls = 0;
        using IDisposable third = DeliveryDestinationRuntime.AddArrivalHold(_ =>
        {
            thirdCalls++;
            return false;
        });

        var wrapped = new Delivery(TestObjectFactory.CreateUninitialized<S1Delivery.DeliveryInstance>());

        Assert.Null(DeliveryDestinationRuntime.AskHolds(wrapped, "d1"));
        Assert.Equal(0, secondCalls);
        Assert.Equal(1, thirdCalls);
        Assert.Equal(2, DeliveryDestinationRuntime.HoldCount);
    }

    [Theory]
    [InlineData(100, 100, false)]
    [InlineData(100, 100 + DeliveryDestinationRuntime.FallbackMinutes - 1, false)]
    [InlineData(100, 100 + DeliveryDestinationRuntime.FallbackMinutes, true)]
    [InlineData(100, 100 + 3 * DeliveryDestinationRuntime.FallbackMinutes, true)]
    public void FallbackRunsAfterOneGameDayOfWaiting(int since, int now, bool past)
    {
        Assert.Equal(24 * 60, DeliveryDestinationRuntime.FallbackMinutes);
        Assert.Equal(past, DeliveryDestinationRuntime.IsPastFallback(since, now));
    }

    [Fact]
    public void MissingDockFallsBackToTheFirstExistingOwnDock()
    {
        // Three own docks, the first one gone: dock index 1.
        Assert.Equal(1, DeliveryDestinationRuntime.FirstOwnDock(3, index => index != 0));
        // S1API slots after the own docks never count, even when they exist.
        Assert.Equal(-1, DeliveryDestinationRuntime.FirstOwnDock(0, _ => true));
        Assert.Equal(-1, DeliveryDestinationRuntime.FirstOwnDock(2, _ => false));
    }

    [Fact]
    public void ArrivalWithoutDeliveryIsNotDeferred()
    {
        Assert.False(DeliveryDestinationRuntime.DeferArrival(null, S1Delivery.EDeliveryStatus.Arrived));
        Assert.False(DeliveryDestinationRuntime.SkipVanFill(null));
    }

    // --- delivery app dock list ------------------------------------------------------------------------

    [Fact]
    public void DockPickUsesTheListThePlayerSaw()
    {
        // The dropdown showed docks #1 and #3; dock #2 was attached while it stayed open.
        var shown = new[] { 0, 2 };

        Assert.Equal(3, DeliveryDestinationRuntime.PickedDock(shown, 2, _ => true, out bool gone));
        Assert.False(gone);
        Assert.Equal(1, DeliveryDestinationRuntime.PickedDock(shown, 1, _ => true, out gone));
        Assert.False(gone);
        Assert.Equal(0, DeliveryDestinationRuntime.PickedDock(shown, 0, _ => false, out gone));
        Assert.False(gone);

        // Dock #3 is gone since the list was shown: no other dock is picked in its place.
        Assert.Equal(0, DeliveryDestinationRuntime.PickedDock(shown, 2, index => index != 2, out gone));
        Assert.True(gone);
    }

    [Fact]
    public void DockDropdownSkipsReservedDocks()
    {
        // Docks #1 and #3 are live, dock #2 is a placeholder.
        var offered = new[] { 0, 2 };

        Assert.Equal(1, DeliveryDestinationRuntime.OptionOfDock(offered, 1));
        Assert.Equal(2, DeliveryDestinationRuntime.OptionOfDock(offered, 3));
        Assert.Equal(0, DeliveryDestinationRuntime.OptionOfDock(offered, 2));
        Assert.Equal(0, DeliveryDestinationRuntime.OptionOfDock(offered, 0));
        Assert.Equal(1, DeliveryDestinationRuntime.DockOfOption(offered, 1));
        Assert.Equal(3, DeliveryDestinationRuntime.DockOfOption(offered, 2));
        Assert.Equal(0, DeliveryDestinationRuntime.DockOfOption(offered, 0));
        Assert.Equal(0, DeliveryDestinationRuntime.DockOfOption(offered, 3));
    }

    private static FakeDock Placeholder(int slot) => new FakeDock("placeholder " + slot, isPlaceholder: true);

    private sealed class FakeDock
    {
        public FakeDock(string name, bool isPlaceholder = false)
        {
            Name = name;
            IsPlaceholder = isPlaceholder;
        }

        public string Name { get; }
        public bool IsPlaceholder { get; }
    }
}
