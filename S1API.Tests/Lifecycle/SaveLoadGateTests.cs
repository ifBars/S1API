using System.Reflection;
using HarmonyLib;
using S1API.Internal.Lifecycle;
using S1API.Internal.Patches;
using S1API.Lifecycle;

#if IL2CPPMELON
using S1Persistence = Il2CppScheduleOne.Persistence;
#elif MONOMELON
using S1Persistence = ScheduleOne.Persistence;
#endif

namespace S1API.Tests.Lifecycle;

[CollectionDefinition(SaveLoadGateCollection.Name, DisableParallelization = true)]
public sealed class SaveLoadGateCollection
{
    public const string Name = "SaveLoadGates";
}

[Collection(SaveLoadGateCollection.Name)]
public sealed class SaveLoadGateTests : IDisposable
{
    private readonly List<(string Level, string Message)> _log = new();

    public SaveLoadGateTests()
    {
        SaveLoadGates.ResetForTesting();
        SaveLoadGates.LogSinkForTesting = (level, message) => _log.Add((level, message));
    }

    public void Dispose() => SaveLoadGates.ResetForTesting();

    [Fact]
    public void PatchTargetsExistInTargetRuntime()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        Assert.NotNull(typeof(S1Persistence.SaveManager).GetMethod("Save", flags, null, Type.EmptyTypes, null));
        Assert.NotNull(typeof(S1Persistence.SaveManager).GetMethod("Save", flags, null, new[] { typeof(string) }, null));
        Assert.NotNull(typeof(S1Persistence.LoadManager).GetMethod("StartGame", flags, null,
            new[] { typeof(S1Persistence.SaveInfo), typeof(bool), typeof(bool) }, null));
        Assert.NotNull(typeof(S1Persistence.LoadManager).GetMethod("LoadAsClient", flags, null, new[] { typeof(string) }, null));
    }

    [Fact]
    public void GatePrefixesRunFirst()
    {
        foreach (var name in new[] { "SavePrefix", "SaveToFolderPrefix", "StartGamePrefix", "LoadAsClientPrefix" })
        {
            var method = typeof(SaveLoadGatePatches).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(method);
            var priority = method!.GetCustomAttribute<HarmonyPriority>();
            Assert.NotNull(priority);
            Assert.Equal(Priority.First, priority!.info.priority);
        }
    }

    [Fact]
    public void ExistingSavePostfixesSkipABlockedSave()
    {
        var postfixes = new[]
        {
            typeof(GenericSaveablesPatches).GetMethod("SaveManager_Save_Postfix", BindingFlags.Static | BindingFlags.NonPublic),
            typeof(QuestPatches).GetMethod("SaveManager_Save_Postfix", BindingFlags.Static | BindingFlags.NonPublic),
            typeof(CustomProductSavePatches).GetMethod("SavePostfix", BindingFlags.Static | BindingFlags.NonPublic),
        };
        foreach (var postfix in postfixes)
        {
            Assert.NotNull(postfix);
            Assert.Contains(postfix!.GetParameters(), p => p.Name == "__runOriginal" && p.ParameterType == typeof(bool));
        }
    }

    [Fact]
    public void SaveThroughShortOverloadAsksVetoesOnce()
    {
        int asked = 0;
        GameLifecycle.AddSaveVeto("Counter", () => { asked++; return null; });

        Assert.True(SaveLoadGates.BeginSave(null));
        Assert.True(SaveLoadGates.AllowSaveToFolder(null));
        SaveLoadGates.EndSave();
        Assert.Equal(1, asked);

        Assert.True(SaveLoadGates.AllowSaveToFolder(null));
        Assert.Equal(2, asked);
    }

    [Fact]
    public void BlockedShortSaveSkipsTheNestedCallToo()
    {
        GameLifecycle.AddSaveVeto("Mod", () => "busy");

        Assert.False(SaveLoadGates.BeginSave(null));
        Assert.Single(_log, l => l.Level == "warn");
        SaveLoadGates.EndSave();
    }

    [Theory]
    [InlineData("not the server")]
    [InlineData("a save is already running")]
    public void SaveVanillaIgnoresIsNotAskedAndNotReported(string vanillaRejection)
    {
        int asked = 0;
        int raised = 0;
        GameLifecycle.OnSaveBlocked += _ => raised++;
        GameLifecycle.AddSaveVeto("Mod", () => { asked++; return "busy"; });

        Assert.True(SaveLoadGates.BeginSave(vanillaRejection));
        Assert.True(SaveLoadGates.AllowSaveToFolder(vanillaRejection));
        SaveLoadGates.EndSave();

        Assert.Equal(0, asked);
        Assert.Equal(0, raised);
        Assert.DoesNotContain(_log, l => l.Level == "warn" || l.Level == "error");
        Assert.Contains(_log, l => l.Level == "debug" && l.Message.Contains(vanillaRejection));
    }

    [Fact]
    public void VetoThatDisposesAnotherDoesNotSkipOrCrash()
    {
        IDisposable? second = null;
        GameLifecycle.AddSaveVeto("First", () => { second?.Dispose(); return null; });
        second = GameLifecycle.AddSaveVeto("Second", () => "never asked");

        Assert.True(SaveLoadGates.AllowSave("Save"));
    }

    [Fact]
    public void ThrowingVetoIsLoggedAgainForTheNextLoad()
    {
        GameLifecycle.AddSaveVeto("Faulty", () => throw new InvalidOperationException("boom"));
        SaveLoadGates.AllowSave("Save");
        SaveLoadGates.TryDefer("StartGame", () => { }, 0f);
        SaveLoadGates.AllowSave("Save");

        Assert.Equal(2, _log.Count(l => l.Level == "error" && l.Message.StartsWith("Save veto from Faulty threw")));
    }

    [Fact]
    public void SaveRunsWithoutVetoes()
    {
        Assert.True(SaveLoadGates.AllowSave("Save"));
    }

    [Fact]
    public void VetoWithReasonBlocksAndRaisesEvent()
    {
        SaveBlockedEventArgs? blocked = null;
        GameLifecycle.OnSaveBlocked += args => blocked = args;
        GameLifecycle.AddSaveVeto("Allow", () => null);
        GameLifecycle.AddSaveVeto("Broken", () => "the expansion failed");

        Assert.False(SaveLoadGates.AllowSave("Save"));
        Assert.NotNull(blocked);
        Assert.Equal("Broken", blocked!.Owner);
        Assert.Equal("the expansion failed", blocked.Reason);
        Assert.Contains(_log, l => l.Level == "warn" && l.Message == "Save blocked by Broken: the expansion failed");
    }

    [Fact]
    public void DisposedVetoNoLongerBlocks()
    {
        var veto = GameLifecycle.AddSaveVeto("Mod", () => "busy");
        Assert.False(SaveLoadGates.AllowSave("Save"));

        veto.Dispose();
        veto.Dispose();

        Assert.True(SaveLoadGates.AllowSave("Save"));
        Assert.Single(_log, l => l.Message == "Save veto from Mod removed.");
    }

    [Fact]
    public void ThrowingVetoIsLoggedOnceAndSkipped()
    {
        GameLifecycle.AddSaveVeto("Faulty", () => throw new InvalidOperationException("boom"));

        Assert.True(SaveLoadGates.AllowSave("Save"));
        Assert.True(SaveLoadGates.AllowSave("Save"));
        Assert.Single(_log, l => l.Level == "error" && l.Message.StartsWith("Save veto from Faulty threw"));
    }

    [Fact]
    public void ThrowingSaveBlockedHandlerIsLogged()
    {
        GameLifecycle.OnSaveBlocked += _ => throw new InvalidOperationException("handler");
        GameLifecycle.AddSaveVeto("Mod", () => "busy");

        Assert.False(SaveLoadGates.AllowSave("Save"));
        Assert.Contains(_log, l => l.Level == "error" && l.Message.StartsWith("OnSaveBlocked handler"));
    }

    [Fact]
    public void RegistrationAndDeferralStayAtDebugLevel()
    {
        bool ready = false;
        var gate = GameLifecycle.AddLoadGate("Capture", () => ready);
        var veto = GameLifecycle.AddSaveVeto("Mod", () => null);
        SaveLoadGates.TryDefer("StartGame", () => { }, 0f);
        ready = true;
        SaveLoadGates.Poll(1f);
        gate.Dispose();
        veto.Dispose();

        Assert.NotEmpty(_log);
        Assert.All(_log, l => Assert.Equal("debug", l.Level));
    }

    [Fact]
    public void LoadRunsAtOnceWhenGatesAreOpen()
    {
        GameLifecycle.AddLoadGate("Mod", () => true);

        Assert.False(SaveLoadGates.TryDefer("StartGame", () => throw new InvalidOperationException("must not resume"), 0f));
        Assert.False(SaveLoadGates.HasPendingLoad);
    }

    [Fact]
    public void ClosedGateDefersAndResumesOnce()
    {
        bool ready = false;
        int runs = 0;
        GameLifecycle.AddLoadGate("Capture", () => ready);

        Assert.True(SaveLoadGates.TryDefer("StartGame", () => runs++, 0f));
        Assert.Contains(_log, l => l.Message == "StartGame deferred until the load gate of Capture opens.");

        Assert.False(SaveLoadGates.Poll(2f));
        Assert.Equal(0, runs);

        ready = true;
        Assert.True(SaveLoadGates.Poll(3f));
        Assert.Equal(1, runs);
        Assert.False(SaveLoadGates.HasPendingLoad);
        Assert.Contains(_log, l => l.Message == "Deferred StartGame starts now (gates open after 3.0 s).");
    }

    [Fact]
    public void ResumedCallIsNotDeferredAgain()
    {
        bool ready = false;
        bool? deferredAgain = null;
        GameLifecycle.AddLoadGate("Capture", () => ready);
        Assert.True(SaveLoadGates.TryDefer("StartGame", () => deferredAgain = SaveLoadGates.TryDefer("StartGame", () => { }, 1f), 0f));

        ready = true;
        SaveLoadGates.Poll(1f);

        Assert.False(deferredAgain);
    }

    [Fact]
    public void GateTimesOutWithErrorAndLoadContinues()
    {
        int runs = 0;
        GameLifecycle.AddLoadGate("Stuck", () => false, 5f);
        Assert.True(SaveLoadGates.TryDefer("LoadAsClient", () => runs++, 0f));

        Assert.False(SaveLoadGates.Poll(4.9f));
        Assert.True(SaveLoadGates.Poll(5f));

        Assert.Equal(1, runs);
        Assert.Contains(_log, l => l.Level == "error" && l.Message == "Load gate from Stuck did not open within 5 s. The load continues without it.");
        Assert.Contains(_log, l => l.Message.StartsWith("Deferred LoadAsClient starts now (waited 5.0 s, 1 gate(s) timed out)"));
    }

    [Fact]
    public void DisposingTheLastClosedGateResumes()
    {
        int runs = 0;
        var gate = GameLifecycle.AddLoadGate("Mod", () => false);
        Assert.True(SaveLoadGates.TryDefer("StartGame", () => runs++, 0f));

        gate.Dispose();
        Assert.True(SaveLoadGates.Poll(0.5f));
        Assert.Equal(1, runs);
    }

    [Fact]
    public void ThrowingGateCountsAsOpen()
    {
        GameLifecycle.AddLoadGate("Faulty", () => throw new InvalidOperationException("boom"));

        Assert.False(SaveLoadGates.TryDefer("StartGame", () => { }, 0f));
        Assert.Single(_log, l => l.Level == "error" && l.Message.StartsWith("Load gate from Faulty threw"));
    }

    [Fact]
    public void SecondDeferredLoadReplacesTheFirstAndAbandonsIt()
    {
        string? ran = null;
        bool firstAbandoned = false;
        bool ready = false;
        GameLifecycle.AddLoadGate("Mod", () => ready);
        SaveLoadGates.TryDefer("StartGame", () => ran = "first", 0f, onAbandoned: () => firstAbandoned = true);
        SaveLoadGates.TryDefer("LoadAsClient", () => ran = "second", 0f);

        ready = true;
        SaveLoadGates.Poll(1f);

        Assert.Equal("second", ran);
        Assert.True(firstAbandoned);
        Assert.Contains(_log, l => l.Level == "warn" && l.Message == "LoadAsClient replaces the deferred StartGame.");
    }

    [Fact]
    public void ThrowingResumeIsLoggedAndAbandoned()
    {
        bool ready = false;
        bool abandoned = false;
        GameLifecycle.AddLoadGate("Mod", () => ready);
        SaveLoadGates.TryDefer("StartGame", () => throw new InvalidOperationException("load"), 0f, onAbandoned: () => abandoned = true);

        ready = true;
        Assert.True(SaveLoadGates.Poll(1f));
        Assert.Contains(_log, l => l.Level == "error" && l.Message.StartsWith("Deferred StartGame failed"));
        Assert.True(abandoned);
    }

    [Fact]
    public void StaleLoadIsDroppedWithWarningAndCleanedUp()
    {
        bool ready = false;
        int runs = 0;
        bool abandoned = false;
        GameLifecycle.AddLoadGate("Mod", () => ready);
        SaveLoadGates.TryDefer("StartGame", () => runs++, 0f,
            staleReason: () => "another load started meanwhile",
            onAbandoned: () => abandoned = true);

        ready = true;
        Assert.True(SaveLoadGates.Poll(1f));

        Assert.Equal(0, runs);
        Assert.True(abandoned);
        Assert.False(SaveLoadGates.HasPendingLoad);
        Assert.Contains(_log, l => l.Level == "warn" && l.Message == "Deferred StartGame dropped: another load started meanwhile.");
    }

    [Fact]
    public void LoadResumesWhenStateCheckReportsNothingStale()
    {
        bool ready = false;
        int runs = 0;
        GameLifecycle.AddLoadGate("Mod", () => ready);
        SaveLoadGates.TryDefer("StartGame", () => runs++, 0f, staleReason: () => null);

        ready = true;
        SaveLoadGates.Poll(1f);

        Assert.Equal(1, runs);
    }

    [Fact]
    public void ThrowingStateCheckIsLoggedAndTheLoadStarts()
    {
        bool ready = false;
        int runs = 0;
        GameLifecycle.AddLoadGate("Mod", () => ready);
        SaveLoadGates.TryDefer("StartGame", () => runs++, 0f, staleReason: () => throw new InvalidOperationException("scene"));

        ready = true;
        SaveLoadGates.Poll(1f);

        Assert.Equal(1, runs);
        Assert.Contains(_log, l => l.Level == "error" && l.Message.StartsWith("State check for the deferred StartGame failed"));
    }

    [Fact]
    public void ForceResumeStartsTheDeferredLoad()
    {
        int runs = 0;
        GameLifecycle.AddLoadGate("Mod", () => false);
        SaveLoadGates.TryDefer("StartGame", () => runs++, 0f);

        SaveLoadGates.ForceResume();

        Assert.Equal(1, runs);
        Assert.False(SaveLoadGates.HasPendingLoad);
    }

    private static LoadSnapshot State(bool loading = false, bool gameLoaded = false, bool menu = true, bool lobbyClient = false) =>
        new(loading, gameLoaded, menu, lobbyClient);

    [Fact]
    public void UnchangedStateIsNotStale()
    {
        Assert.Null(LoadSnapshot.StaleReason(State(), State(), hostOnly: true));
        Assert.Null(LoadSnapshot.StaleReason(State(), State(), hostOnly: false));
    }

    [Fact]
    public void LoadStartedMeanwhileIsStale()
    {
        Assert.NotNull(LoadSnapshot.StaleReason(State(), State(loading: true), hostOnly: true));
        Assert.NotNull(LoadSnapshot.StaleReason(State(), State(loading: true), hostOnly: false));
    }

    [Fact]
    public void GameLoadedMeanwhileIsStale()
    {
        Assert.NotNull(LoadSnapshot.StaleReason(State(), State(gameLoaded: true), hostOnly: true));
    }

    [Fact]
    public void LeavingTheMenuIsStale()
    {
        Assert.NotNull(LoadSnapshot.StaleReason(State(menu: true), State(menu: false), hostOnly: true));
    }

    [Fact]
    public void HostedLoadIsStaleForALobbyClientButAClientJoinIsNot()
    {
        Assert.NotNull(LoadSnapshot.StaleReason(State(), State(lobbyClient: true), hostOnly: true));
        Assert.Null(LoadSnapshot.StaleReason(State(lobbyClient: true), State(lobbyClient: true), hostOnly: false));
    }

    [Fact]
    public void LeavingTheLobbyIsStaleForAClientJoin()
    {
        Assert.Equal("the player left the lobby meanwhile",
            LoadSnapshot.StaleReason(State(lobbyClient: true), State(lobbyClient: false), hostOnly: false));
        Assert.Null(LoadSnapshot.StaleReason(State(lobbyClient: false), State(lobbyClient: false), hostOnly: false));
    }

    [Fact]
    public void ClientJoinVanillaStartsFromARunningStateIsNotStale()
    {
        // LoadManager.ExitToMenu calls LoadAsClient while IsLoading is set; a join from inside a running game
        // exits to the menu itself. Neither is a change since the deferral.
        var exitingToMenu = State(loading: true, lobbyClient: true);
        var insideGame = State(gameLoaded: true, menu: false, lobbyClient: true);

        Assert.Null(LoadSnapshot.StaleReason(exitingToMenu, exitingToMenu, hostOnly: false));
        Assert.Null(LoadSnapshot.StaleReason(insideGame, insideGame, hostOnly: false));
    }

    [Fact]
    public void InvalidArgumentsThrow()
    {
        Assert.Throws<ArgumentException>(() => GameLifecycle.AddSaveVeto(" ", () => null));
        Assert.Throws<ArgumentNullException>(() => GameLifecycle.AddSaveVeto("Mod", null!));
        Assert.Throws<ArgumentException>(() => GameLifecycle.AddLoadGate("", () => true));
        Assert.Throws<ArgumentNullException>(() => GameLifecycle.AddLoadGate("Mod", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => GameLifecycle.AddLoadGate("Mod", () => true, 0f));
    }

    [Theory]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.NaN)]
    [InlineData(-1f)]
    public void NonFiniteOrNegativeTimeoutIsRejected(float timeout)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GameLifecycle.AddLoadGate("Mod", () => true, timeout));
    }
}
