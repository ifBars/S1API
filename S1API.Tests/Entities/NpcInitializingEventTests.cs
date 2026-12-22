using System.Reflection;
using HarmonyLib;
using S1API.Internal.Entities;
using S1API.Internal.Patches;
using ApiNpc = S1API.Entities.NPC;
using NPCInitializingArgs = S1API.Entities.NPCInitializingArgs;

#if IL2CPPMELON
using S1NPCs = Il2CppScheduleOne.NPCs;
#elif MONOMELON
using S1NPCs = ScheduleOne.NPCs;
#endif

namespace S1API.Tests.Entities;

[Collection(EntityEventCollection.Name)]
public sealed class NpcInitializingEventTests : IDisposable
{
    private readonly List<(string Level, string Message)> _log = new();

    public NpcInitializingEventTests() => EntityEventInvoker.LogSinkForTesting = (level, message) => _log.Add((level, message));

    public void Dispose() => EntityEventInvoker.LogSinkForTesting = null;

    [Fact]
    public void PatchTargetExistsAndCarriesThePrefix()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Assert.NotNull(typeof(S1NPCs.NPC).GetMethod("InitializeNPC", flags));
        var prefix = typeof(NpcInitializePatches).GetMethod("InitializeNpcPrefix", BindingFlags.Static | BindingFlags.NonPublic)!;
        Assert.NotNull(prefix.GetCustomAttribute<HarmonyPrefix>());
    }

    [Fact]
    public void HandlersRunInOrderAndShareTheMutableArgs()
    {
        var args = new NPCInitializingArgs("npc_a", null);
        var order = new List<int>();
        ApiNpc.OnInitializing += First;
        ApiNpc.OnInitializing += Second;
        try
        {
            Assert.True(ApiNpc.HasInitializingHandlers);
            ApiNpc.RaiseInitializing(args);
        }
        finally
        {
            ApiNpc.OnInitializing -= First;
            ApiNpc.OnInitializing -= Second;
        }

        Assert.Equal(new[] { 1, 2 }, order);
        Assert.Equal("npc_a", args.Id);
        Assert.Contains(_log, l => l.Level == "debug" && l.Message == "npc_a initializing.");
        Assert.DoesNotContain(_log, l => l.Level != "debug");

        void First(NPCInitializingArgs a) => order.Add(1);
        void Second(NPCInitializingArgs a) => order.Add(a.Id == "npc_a" ? 2 : -1);
    }

    [Fact]
    public void ThrowingHandlerDoesNotStopOthers()
    {
        int calls = 0;
        ApiNpc.OnInitializing += Bad;
        ApiNpc.OnInitializing += Good;
        try
        {
            ApiNpc.RaiseInitializing(new NPCInitializingArgs("npc_b", null));
        }
        finally
        {
            ApiNpc.OnInitializing -= Bad;
            ApiNpc.OnInitializing -= Good;
        }

        Assert.Equal(1, calls);
        Assert.Single(_log, l => l.Level == "error" && l.Message.Contains("A handler of OnInitializing of npc_b threw"));

        void Bad(NPCInitializingArgs a) => throw new InvalidOperationException("boom");
        void Good(NPCInitializingArgs a) => calls++;
    }

    [Fact]
    public void WithoutHandlersNothingIsLogged()
    {
        Assert.False(ApiNpc.HasInitializingHandlers);

        ApiNpc.RaiseInitializing(new NPCInitializingArgs("npc_c", null));

        Assert.Empty(_log);
    }

    [Fact]
    public void PublicSurfaceExists()
    {
        var initializing = typeof(ApiNpc).GetEvent("OnInitializing", BindingFlags.Public | BindingFlags.Static);
        Assert.Equal(typeof(Action<NPCInitializingArgs>), initializing!.EventHandlerType);
        Assert.True(typeof(NPCInitializingArgs).GetProperty("Mugshot")!.SetMethod!.IsPublic);
        Assert.Null(typeof(NPCInitializingArgs).GetProperty("Id")!.SetMethod);
        Assert.Empty(typeof(NPCInitializingArgs).GetFields(BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(ApiNpc).Assembly.GetType("S1API.Entities.NpcInitializingArgs"));
    }

    [Fact]
    public void UntouchedOrNullMugshotIsNotWrittenBack()
    {
        var untouched = new NPCInitializingArgs("npc_a", null);
        Assert.False(untouched.TryGetReplacement(out _));

        var cleared = new NPCInitializingArgs("npc_a", null) { Mugshot = null };
        Assert.False(cleared.TryGetReplacement(out _));
    }

    // Sprites are created uninitialized, which the IL2CPP test host cannot do for Unity objects.
#if MONOMELON
    [Fact]
    public void OnlyANewNonNullMugshotIsWrittenBack()
    {
        var original = TestObjectFactory.CreateUninitialized<UnityEngine.Sprite>();
        var replacement = TestObjectFactory.CreateUninitialized<UnityEngine.Sprite>();

        var replaced = new NPCInitializingArgs("npc_a", original) { Mugshot = replacement };
        Assert.True(replaced.TryGetReplacement(out var written));
        Assert.Same(replacement, written);

        var cleared = new NPCInitializingArgs("npc_a", original) { Mugshot = null };
        Assert.False(cleared.TryGetReplacement(out _));

        var restored = new NPCInitializingArgs("npc_a", original) { Mugshot = replacement };
        restored.Mugshot = original;
        Assert.False(restored.TryGetReplacement(out _));
    }
#endif
}
