using System.Reflection;
using HarmonyLib;
using S1API.Dialogues;
using S1API.Internal.Dialogues;
using S1API.Internal.Patches;

#if IL2CPPMELON
using S1Dialogue = Il2CppScheduleOne.Dialogue;
using S1UI = Il2CppScheduleOne.UI;
#elif MONOMELON
using S1Dialogue = ScheduleOne.Dialogue;
using S1UI = ScheduleOne.UI;
#endif

namespace S1API.Tests.Dialogues;

[Collection("DialogueHolds")]
public sealed class DialogueHoldTests : IDisposable
{
    private readonly List<(string Level, string Message)> _log = new();
    private readonly object _ray = new();
    private readonly object _other = new();

    public DialogueHoldTests()
    {
        DialogueHolds.ResetForTesting();
        DialogueHolds.LogSinkForTesting = (level, message) => _log.Add((level, message));
    }

    public void Dispose() => DialogueHolds.ResetForTesting();

    [Fact]
    public void PatchTargetsExistInTargetRuntime()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetMethod("Update", flags, null, Type.EmptyTypes, null));
#if MONOMELON
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetField("_continuePressed", flags));
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetField("_continueChoice", flags));
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetField("_currentHandler", flags));
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetField("_dialogueText", flags));
#else
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetProperty("_continuePressed"));
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetProperty("_continueChoice"));
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetProperty("_currentHandler"));
        Assert.NotNull(typeof(S1UI.DialogueCanvas).GetProperty("_dialogueText"));
#endif
    }

    [Fact]
    public void PatchMethodsCarryHarmonyAttributes()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        // No prefix on ContinueSubmitted: the canvas coroutine has already hidden the prompt when it calls it.
        Assert.Null(typeof(DialogueFlowPatches).GetMethod("ContinueSubmittedPrefix", flags));
        Assert.NotNull(typeof(DialogueFlowPatches).GetMethod("CanvasUpdatePostfix", flags)!.GetCustomAttribute<HarmonyPostfix>());
    }

    [Fact]
    public void HoldBlocksOnlyItsOwnerWhileTrue()
    {
        bool hold = true;
        DialogueHolds.Add(_ray, "ray", () => hold);

        Assert.True(DialogueHolds.IsHeld(o => o == _ray));
        Assert.False(DialogueHolds.IsHeld(o => o == _other));
        hold = false;
        Assert.False(DialogueHolds.IsHeld(o => o == _ray));
        hold = true;
        Assert.True(DialogueHolds.IsHeld(o => o == _ray));
    }

    [Fact]
    public void RoutineHoldAndPressStateLogsOnlyAtDebugLevel()
    {
        bool hold = true;
        var handle = DialogueHolds.Add(_ray, "ray", () => hold);
        DialogueHolds.IsHeld(o => o == _ray);
        DialogueHolds.IsHeld(o => o == _ray);
        hold = false;
        DialogueHolds.IsHeld(o => o == _ray);
        DialogueHolds.PendingContinue = true;
        DialogueHolds.TakePendingContinue();
        DialogueHolds.PendingContinue = true;
        DialogueHolds.DropPendingContinue();
        handle.Dispose();
        DialogueHolds.Add(_other, "other", () => true);
        DialogueHolds.ClearForSceneChange();

        Assert.NotEmpty(_log);
        Assert.All(_log, l => Assert.Equal("debug", l.Level));
    }

    [Fact]
    public void SceneChangeRemovesHoldsAndPendingPress()
    {
        DialogueHolds.Add(_ray, "ray", () => true);
        DialogueHolds.Add(_other, "other", () => true);
        DialogueHolds.PendingContinue = true;

        DialogueHolds.ClearForSceneChange();

        Assert.Equal(0, DialogueHolds.Count);
        Assert.False(DialogueHolds.PendingContinue);
        Assert.False(DialogueHolds.IsHeld(_ => true));
    }

    [Fact]
    public void DroppedPendingPressIsNotApplied()
    {
        DialogueHolds.PendingContinue = true;

        DialogueHolds.DropPendingContinue();
        DialogueHolds.DropPendingContinue();

        Assert.False(DialogueHolds.TakePendingContinue());
    }

    [Fact]
    public void DisposeRemovesTheHold()
    {
        var handle = DialogueHolds.Add(_ray, "ray", () => true);
        handle.Dispose();
        handle.Dispose();

        Assert.False(DialogueHolds.IsHeld(o => o == _ray));
        Assert.Equal(0, DialogueHolds.Count);
    }

    [Fact]
    public void ThrowingConditionIsReportedOnceAndRemoved()
    {
        DialogueHolds.Add(_ray, "ray", () => throw new InvalidOperationException("boom"));
        DialogueHolds.Add(_other, "other", () => true);

        Assert.False(DialogueHolds.IsHeld(o => o == _ray));
        Assert.False(DialogueHolds.IsHeld(o => o == _ray));
        Assert.True(DialogueHolds.IsHeld(o => o == _other));
        Assert.Equal(1, DialogueHolds.Count);
        Assert.Single(_log, l => l.Level == "error");
    }

    [Fact]
    public void ThrowingOwnerMatchIsReportedOnceAndRemovesOnlyThatHold()
    {
        // Mirrors an NPC destroyed mid-scene: resolving its dialogue handler throws on every press.
        DialogueHolds.Add(_ray, "ray", () => true);
        DialogueHolds.Add(_other, "other", () => true);
        bool Matches(object owner) => owner == _ray ? throw new InvalidOperationException("destroyed") : owner == _other;

        Assert.True(DialogueHolds.IsHeld(Matches));
        Assert.True(DialogueHolds.IsHeld(Matches));
        Assert.True(DialogueHolds.IsHeld(Matches));

        Assert.Equal(1, DialogueHolds.Count);
        Assert.Single(_log, l => l.Level == "error");
    }

    [Fact]
    public void PendingContinueIsTakenOnce()
    {
        DialogueHolds.PendingContinue = true;

        Assert.True(DialogueHolds.TakePendingContinue());
        Assert.False(DialogueHolds.TakePendingContinue());
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => DialogueHolds.Add(_ray, "ray", null!));
        Assert.Throws<ArgumentNullException>(() => DialogueHolds.Add(null!, "ray", () => true));
        var dialogue = new global::S1API.Entities.NPCDialogue(null!);
        var ex = Assert.Throws<ArgumentNullException>(() => dialogue.HoldContinue(null!));
        Assert.Equal("hold", ex.ParamName);
        Assert.Equal(0, DialogueHolds.Count);
    }
    [Fact]
    public void PublicSurfaceExists()
    {
        Assert.NotNull(typeof(DialogueFlow).GetMethod("TryContinue", Type.EmptyTypes));
        Assert.NotNull(typeof(DialogueFlow).GetProperty("IsOpen"));
        Assert.NotNull(typeof(global::S1API.Entities.NPCDialogue).GetMethod("HoldContinue", new[] { typeof(Func<bool>) }));
    }
}
