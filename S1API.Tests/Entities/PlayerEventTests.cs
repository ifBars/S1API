using System.Reflection;
using HarmonyLib;
using S1API.Internal.Entities;
using S1API.Internal.Patches;
using ApiPlayer = S1API.Entities.Player;
using ApiVehicle = S1API.Vehicles.LandVehicle;

#if IL2CPPMELON
using S1PlayerScripts = Il2CppScheduleOne.PlayerScripts;
#elif MONOMELON
using S1PlayerScripts = ScheduleOne.PlayerScripts;
#endif

namespace S1API.Tests.Entities;

[Collection(EntityEventCollection.Name)]
public sealed class PlayerEventTests : IDisposable
{
    private readonly List<(string Level, string Message)> _log = new();

    public PlayerEventTests() => EntityEventInvoker.LogSinkForTesting = (level, message) => _log.Add((level, message));

    public void Dispose() => EntityEventInvoker.LogSinkForTesting = null;

    [Fact]
    public void PatchTargetsExistInTargetRuntime()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var player = typeof(S1PlayerScripts.Player);
        Assert.NotNull(player.GetMethod("ConsumeProduct", flags));
        Assert.NotNull(player.GetMethod("EnterVehicle", flags));
        Assert.NotNull(player.GetMethod("ExitVehicle", flags));
        Assert.NotNull(player.GetMethod("CurrentVehicleChanged", flags));
        Assert.NotNull(player.GetMethod("OnDestroy", flags));
    }

    [Fact]
    public void PatchMethodsCarryHarmonyAttributes()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var patches = typeof(PlayerEventPatches);
        Assert.NotNull(patches.GetMethod("ConsumeProductPostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());
        Assert.NotNull(patches.GetMethod("EnterVehiclePostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());
        Assert.NotNull(patches.GetMethod("ExitVehiclePrefix", flags)!.GetCustomAttribute<HarmonyPrefix>());
        Assert.NotNull(patches.GetMethod("ExitVehiclePostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());
        Assert.NotNull(patches.GetMethod("CurrentVehicleChangedPostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());
        Assert.NotNull(patches.GetMethod("PlayerOnDestroyPostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());
    }

    [Fact]
    public void TrackerRaisesEntryOnceWhenAHostGetsTheChangeTwice()
    {
        var tracker = new RemoteVehicleTracker<string>();

        var first = tracker.Apply(1, "van", 10);
        var repeat = tracker.Apply(1, "van", 10);

        Assert.Null(first.Left);
        Assert.Equal("van", first.Entered);
        Assert.False(repeat.Changed);
        Assert.Equal(1, tracker.Count);
    }

    [Fact]
    public void TrackerRaisesExitOnceWithTheVehicleLeft()
    {
        var tracker = new RemoteVehicleTracker<string>();
        tracker.Apply(1, "van", 10);

        var exit = tracker.Apply(1, null, 0);
        var repeat = tracker.Apply(1, null, 0);

        Assert.Equal("van", exit.Left);
        Assert.Null(exit.Entered);
        Assert.False(repeat.Changed);
        Assert.Equal(0, tracker.Count);
    }

    [Fact]
    public void TrackerIgnoresAFirstReportWithoutAVehicle()
    {
        var tracker = new RemoteVehicleTracker<string>();

        Assert.False(tracker.Apply(1, null, 0).Changed);
        Assert.Equal(0, tracker.Count);
    }

    [Fact]
    public void TrackerReportsASwitchAsExitAndEntry()
    {
        var tracker = new RemoteVehicleTracker<string>();
        tracker.Apply(1, "van", 10);

        var change = tracker.Apply(1, "truck", 11);

        Assert.Equal("van", change.Left);
        Assert.Equal("truck", change.Entered);
    }

    [Fact]
    public void TrackerComparesVehiclesByKeyNotByObject()
    {
        var tracker = new RemoteVehicleTracker<string>();
        tracker.Apply(1, "van", 10);

        // A second wrapper object for the same native vehicle carries the same key.
        Assert.False(tracker.Apply(1, new string("van".ToCharArray()), 10).Changed);
        Assert.True(tracker.Apply(1, "van", 12).Changed);
    }

    [Fact]
    public void TrackerKeepsPlayersApart()
    {
        var tracker = new RemoteVehicleTracker<string>();

        Assert.True(tracker.Apply(1, "van", 10).Changed);
        Assert.True(tracker.Apply(2, "van", 10).Changed);
        Assert.Equal(2, tracker.Count);
    }

    [Fact]
    public void ForgetAndClearDropTheRecordSoTheNextReportIsNew()
    {
        var tracker = new RemoteVehicleTracker<string>();
        tracker.Apply(1, "van", 10);
        tracker.Apply(2, "truck", 11);

        Assert.True(tracker.Forget(1));
        Assert.False(tracker.Forget(1));
        Assert.Equal("van", tracker.Apply(1, "van", 10).Entered);

        tracker.Clear();
        Assert.Equal(0, tracker.Count);
        Assert.False(tracker.Apply(2, null, 0).Changed);
    }

    [Fact]
    public void HandlersAreTrackedPerEventAndPlayer()
    {
        var player = TestObjectFactory.CreateUninitialized<ApiPlayer>();
        var other = TestObjectFactory.CreateUninitialized<ApiPlayer>();
        Action<ApiVehicle> handler = _ => { };

        player.OnEnterVehicle += handler;
        player.OnExitingVehicle += handler;
        Assert.True(player.HasEnterVehicleHandlers);
        Assert.True(player.HasExitingVehicleHandlers);
        Assert.False(player.HasExitVehicleHandlers);
        Assert.False(player.HasProductConsumedHandlers);
        Assert.False(other.HasEnterVehicleHandlers);

        player.OnEnterVehicle -= handler;
        player.OnExitingVehicle -= handler;
        player.OnExitVehicle += handler;
        Assert.False(player.HasEnterVehicleHandlers);
        Assert.False(player.HasExitingVehicleHandlers);
        Assert.True(player.HasExitVehicleHandlers);
        Assert.Empty(_log);
    }

    [Fact]
    public void RaisingWithoutHandlersDoesNothing()
    {
        var player = TestObjectFactory.CreateUninitialized<ApiPlayer>();
        var vehicle = TestObjectFactory.CreateUninitialized<ApiVehicle>();

        player.RaiseEnterVehicle(vehicle);
        player.RaiseExitingVehicle(vehicle);
        player.RaiseExitVehicle(vehicle);

        Assert.Empty(_log);
    }

    [Fact]
    public void PublicSurfaceMatchesTheNpcVehicleEvents()
    {
        var player = typeof(ApiPlayer);
        var npc = typeof(global::S1API.Entities.NPC);
        Assert.Equal(npc.GetEvent("OnEnterVehicle")!.EventHandlerType, player.GetEvent("OnEnterVehicle")!.EventHandlerType);
        Assert.Equal(npc.GetEvent("OnExitVehicle")!.EventHandlerType, player.GetEvent("OnExitVehicle")!.EventHandlerType);
        Assert.Equal(typeof(Action<ApiVehicle>), player.GetEvent("OnExitingVehicle")!.EventHandlerType);
        Assert.Equal(typeof(Action<global::S1API.Products.ProductInstance>), player.GetEvent("OnProductConsumed")!.EventHandlerType);
        Assert.Null(player.GetEvent("OnVehicleChanged"));
    }
}
