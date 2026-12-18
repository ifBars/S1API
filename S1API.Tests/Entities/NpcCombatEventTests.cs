using System.Reflection;
using HarmonyLib;
using S1API.Internal.Entities;
using S1API.Internal.Patches;
using ApiNpc = S1API.Entities.NPC;
using ApiPlayer = S1API.Entities.Player;

#if IL2CPPMELON
using S1NPCs = Il2CppScheduleOne.NPCs;
#elif MONOMELON
using S1NPCs = ScheduleOne.NPCs;
#endif

namespace S1API.Tests.Entities;

[Collection(EntityEventCollection.Name)]
public sealed class NpcCombatEventTests : IDisposable
{
    private readonly List<(string Level, string Message)> _log = new();

    public NpcCombatEventTests()
    {
        EntityEventInvoker.LogSinkForTesting = (level, message) => _log.Add((level, message));
        NpcWrapperFallback.ResetForTesting();
    }

    public void Dispose()
    {
        EntityEventInvoker.LogSinkForTesting = null;
        NpcWrapperFallback.ResetForTesting();
    }

    [Fact]
    public void PatchTargetsExistInTargetRuntime()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Assert.NotNull(NpcImpactPatches.TargetMethod());
        Assert.NotNull(typeof(S1NPCs.NPCHealth).GetMethod("KnockOut", flags, null, Type.EmptyTypes, null));
#if MONOMELON
        Assert.NotNull(typeof(S1NPCs.NPCHealth).GetField("_npc", flags));
        Assert.NotNull(typeof(S1NPCs.NPCHealth).GetField("onKnockedOut", flags));
        Assert.NotNull(typeof(S1NPCs.NPC).GetField("impactHistory", flags));
#else
        Assert.NotNull(typeof(S1NPCs.NPCHealth).GetProperty("_npc"));
        Assert.NotNull(typeof(S1NPCs.NPCHealth).GetProperty("onKnockedOut"));
        Assert.NotNull(typeof(S1NPCs.NPC).GetProperty("impactHistory"));
#endif
    }

    [Fact]
    public void AttackIsRaisedFromTheImpactPatchWithoutASeparateNotifyPatch()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var prefix = typeof(NpcImpactPatches).GetMethod("ReceiveImpactPrefix", flags)!;
        Assert.NotNull(prefix.GetCustomAttribute<HarmonyPrefix>());
        Assert.Equal(typeof(ApiNpc).MakeByRefType(), prefix.GetParameters().Single(p => p.Name == "__state").ParameterType);
        Assert.NotNull(typeof(NpcImpactPatches).GetMethod("ReceiveImpactPostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());
        Assert.NotNull(typeof(NpcKnockOutPatches).GetMethod("KnockOutPostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());

        var patchedMethods = typeof(NpcImpactPatches).Assembly.GetTypes()
            .Where(t => t.Namespace == "S1API.Internal.Patches")
            .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            .SelectMany(m => m.GetCustomAttributes<HarmonyPatch>())
            .Select(a => a.info.methodName);
        Assert.DoesNotContain("NotifyAttackedByPlayer", patchedMethods);
    }

    [Fact]
    public void FallbackTriesEachIdOnceAndRemembersFailures()
    {
        var calls = new List<string>();
        ApiNpc? Create(string id)
        {
            calls.Add(id);
            return null;
        }

        Assert.Null(NpcWrapperFallback.Resolve("krystal_bird", Create));
        Assert.Null(NpcWrapperFallback.Resolve("krystal_bird", Create));
        Assert.Null(NpcWrapperFallback.Resolve("KRYSTAL_BIRD", Create));
        Assert.Null(NpcWrapperFallback.Resolve("other", Create));

        Assert.Equal(new[] { "krystal_bird", "other" }, calls);
        Assert.Equal(2, _log.Count(l => l.Level == "debug" && l.Message.Contains("has no S1API wrapper")));
        Assert.DoesNotContain(_log, l => l.Level == "warn" || l.Level == "error");
    }

    [Fact]
    public void FallbackSkipsEmptyIdsWithoutCallingTheFactory()
    {
        var called = false;
        Assert.Null(NpcWrapperFallback.Resolve(null, _ => { called = true; return null; }));
        Assert.Null(NpcWrapperFallback.Resolve(string.Empty, _ => { called = true; return null; }));
        Assert.False(called);
    }

    [Fact]
    public void AnyEventsReportHandlersOnlyWhileSubscribed()
    {
        Action<global::S1API.Entities.NPCAttackedByPlayerArgs> attacked = _ => { };
        Action<ApiNpc> knockedOut = _ => { };
        Assert.False(ApiNpc.HasAnyAttackedByPlayerHandlers);
        Assert.False(ApiNpc.HasAnyKnockedOutHandlers);

        ApiNpc.OnAnyAttackedByPlayer += attacked;
        ApiNpc.OnAnyKnockedOut += knockedOut;
        try
        {
            Assert.True(ApiNpc.HasAnyAttackedByPlayerHandlers);
            Assert.True(ApiNpc.HasAnyKnockedOutHandlers);
        }
        finally
        {
            ApiNpc.OnAnyAttackedByPlayer -= attacked;
            ApiNpc.OnAnyKnockedOut -= knockedOut;
        }

        Assert.False(ApiNpc.HasAnyAttackedByPlayerHandlers);
        Assert.False(ApiNpc.HasAnyKnockedOutHandlers);
    }

    [Fact]
    public void LastAttackerKeepsTheLastWrappedPlayer()
    {
        var npc = (ApiNpc)TestObjectFactory.CreateUninitialized(typeof(global::S1API.Entities.NPCs.DanSamwell));
        var first = TestObjectFactory.CreateUninitialized<ApiPlayer>();
        var second = TestObjectFactory.CreateUninitialized<ApiPlayer>();

        Assert.Null(npc.LastAttacker);
        npc.RaiseAttackedByPlayer(first);
        Assert.Same(first, npc.LastAttacker);
        npc.RaiseAttackedByPlayer(null);
        Assert.Same(first, npc.LastAttacker);
        npc.RaiseAttackedByPlayer(second);
        Assert.Same(second, npc.LastAttacker);
        Assert.Empty(_log);
    }

    [Fact]
    public void ImpactHandlersAreTrackedPerNpc()
    {
        var npc = (ApiNpc)TestObjectFactory.CreateUninitialized(typeof(global::S1API.Entities.NPCs.DanSamwell));
        var other = (ApiNpc)TestObjectFactory.CreateUninitialized(typeof(global::S1API.Entities.NPCs.DanSamwell));
        Action<global::S1API.Entities.NPCImpact> handler = _ => { };

        npc.OnImpact += handler;
        Assert.True(npc.HasImpactHandlers);
        Assert.False(other.HasImpactHandlers);
        npc.OnImpact -= handler;
        Assert.False(npc.HasImpactHandlers);
    }

    [Fact]
    public void PublicSurfaceExists()
    {
        var npc = typeof(ApiNpc);
        Assert.Equal(typeof(Action<ApiPlayer>), npc.GetEvent("OnAttackedByPlayer")!.EventHandlerType);
        Assert.Equal(typeof(Action), npc.GetEvent("OnKnockedOut")!.EventHandlerType);
        Assert.Equal(typeof(Action<global::S1API.Entities.NPCImpact>), npc.GetEvent("OnImpact")!.EventHandlerType);
        Assert.Equal(typeof(Action<global::S1API.Entities.NPCAttackedByPlayerArgs>), npc.GetEvent("OnAnyAttackedByPlayer", BindingFlags.Public | BindingFlags.Static)!.EventHandlerType);
        Assert.Equal(typeof(Action<ApiNpc>), npc.GetEvent("OnAnyKnockedOut", BindingFlags.Public | BindingFlags.Static)!.EventHandlerType);
        Assert.Equal(typeof(ApiPlayer), npc.GetProperty("LastAttacker")!.PropertyType);
        Assert.False(npc.GetProperty("LastAttacker")!.SetMethod?.IsPublic ?? false);
    }

    [Fact]
    public void NewPublicTypesUseTheNpcPrefix()
    {
        var assembly = typeof(ApiNpc).Assembly;
        Assert.NotNull(assembly.GetType("S1API.Entities.NPCImpact"));
        Assert.NotNull(assembly.GetType("S1API.Entities.NPCImpactType"));
        Assert.NotNull(assembly.GetType("S1API.Entities.NPCAttackedByPlayerArgs"));
        Assert.Null(assembly.GetType("S1API.Entities.NpcImpact"));
        Assert.Null(assembly.GetType("S1API.Entities.NpcImpactType"));
    }

    [Fact]
    public void AttackedByPlayerArgsAreReadOnly()
    {
        var type = typeof(global::S1API.Entities.NPCAttackedByPlayerArgs);
        Assert.True(type.IsSealed);
        Assert.Empty(type.GetConstructors(BindingFlags.Instance | BindingFlags.Public));
        Assert.Empty(type.GetFields(BindingFlags.Instance | BindingFlags.Public));
        Assert.Null(type.GetProperty("NPC")!.SetMethod);
        Assert.Null(type.GetProperty("Attacker")!.SetMethod);
    }

    // NPC.ID reaches Unity's native null check, which the IL2CPP test host cannot run, so the raise paths that log
    // or pass the id are covered on Mono only.
#if MONOMELON
    [Fact]
    public void AnyAttackedByPlayerPassesTheNpcAndAttacker()
    {
        var npc = (ApiNpc)TestObjectFactory.CreateUninitialized(typeof(global::S1API.Entities.NPCs.DanSamwell));
        var player = TestObjectFactory.CreateUninitialized<ApiPlayer>();
        global::S1API.Entities.NPCAttackedByPlayerArgs? received = null;
        Action<global::S1API.Entities.NPCAttackedByPlayerArgs> handler = args => received = args;
        ApiNpc.OnAnyAttackedByPlayer += handler;
        try
        {
            ApiNpc.RaiseAnyAttackedByPlayer(npc, player);
        }
        finally
        {
            ApiNpc.OnAnyAttackedByPlayer -= handler;
        }

        Assert.NotNull(received);
        Assert.Same(npc, received!.NPC);
        Assert.Same(player, received.Attacker);
    }

    [Fact]
    public void KnockedOutRelayRetriesOnLaterSubscribesAndWarnsOnce()
    {
        // An unbound wrapper has no native NPC, so the relay cannot attach yet.
        var npc = (ApiNpc)TestObjectFactory.CreateUninitialized(typeof(global::S1API.Entities.NPCs.DanSamwell));
        Action first = () => { };
        Action second = () => { };

        npc.OnKnockedOut += first;
        npc.OnKnockedOut += second;
        npc.OnKnockedOut -= first;
        npc.OnKnockedOut -= second;

        var warning = Assert.Single(_log, entry => entry.Level == "warn");
        Assert.Contains("attached when a later handler subscribes", warning.Message);
        Assert.Contains(_log, entry => entry.Level == "debug" && entry.Message.Contains("still has no native knockout event"));
        Assert.DoesNotContain(_log, entry => entry.Level == "error");
    }
#endif
}
