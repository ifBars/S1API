using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using S1API.Internal.Lifecycle;
#if MONOMELON
using UnityEngine.Events;
using EventHelper = S1API.Internal.Abstraction.EventHelper;
#endif

namespace S1API.Tests.Lifecycle;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SceneReferencesCollection
{
    public const string Name = "Scene references";
}

#pragma warning disable CS0618 // The internal EventHelper is tested on purpose.
[Collection(SceneReferencesCollection.Name)]
public sealed class SceneReferencesTests
{
    [Fact]
    public void RelayForwardsUntilTheSceneUnloads()
    {
        var calls = new List<string>();
        Action plain = SceneReferences.Relay(() => calls.Add("plain"));
        Action<int> one = SceneReferences.Relay<int>(value => calls.Add($"one {value}"));
        Action<int, bool> two = SceneReferences.Relay<int, bool>((value, flag) => calls.Add($"two {value} {flag}"));

        try
        {
            plain();
            one(1);
            two(2, true);
            SceneReferences.ReleaseAll();
            plain();
            one(3);
            two(4, false);

            Assert.Equal(new[] { "plain", "one 1", "two 2 True" }, calls);
        }
        finally
        {
            SceneReferences.ReleaseAll();
        }
    }

    [Fact]
    public void ReleasedRelayNoLongerHoldsWhatItsListenerCaptured()
    {
        var (relay, captured) = RelayWithCapture();
        try
        {
            Collect();
            Assert.True(captured.IsAlive);

            SceneReferences.ReleaseAll();
            Collect();

            Assert.False(captured.IsAlive);
            GC.KeepAlive(relay);
        }
        finally
        {
            SceneReferences.ReleaseAll();
        }
    }

    [Fact]
    public void EachReleaseRunsOnce()
    {
        var released = 0;
        SceneReferences.ReleaseOnUnload(() => released++);
        try
        {
            SceneReferences.ReleaseAll();
            SceneReferences.ReleaseAll();

            Assert.Equal(1, released);
        }
        finally
        {
            SceneReferences.ReleaseAll();
        }
    }

#if MONOMELON
    // UnityEvent needs GameAssembly on IL2CPP.
    [Fact]
    public void ListenerMovedToAnotherEventCanStillBeRemovedAfterTheUnload()
    {
        var calls = 0;
        Action listener = () => calls++;
        var sceneEvent = new UnityEvent();
        var lastingEvent = new UnityEvent();
        try
        {
            EventHelper.AddSceneListener(listener, sceneEvent);
            EventHelper.RemoveListener(listener, sceneEvent);
            EventHelper.AddListener(listener, lastingEvent);
            SceneReferences.ReleaseAll();

            lastingEvent.Invoke();
            EventHelper.RemoveListener(listener, lastingEvent);
            lastingEvent.Invoke();

            Assert.Equal(1, calls);
        }
        finally
        {
            EventHelper.RemoveListener(listener, lastingEvent);
            SceneReferences.ReleaseAll();
        }
    }

    [Fact]
    public void RemovedListenerIsLetGoBeforeTheUnload()
    {
        var sceneEvent = new UnityEvent();
        try
        {
            var captured = AddAndRemoveWithCapture(sceneEvent);
            Collect();

            Assert.False(captured.IsAlive);
        }
        finally
        {
            SceneReferences.ReleaseAll();
        }
    }

    [Fact]
    public void ListenerStaysOnItsEventWhenRemovedFromAnother()
    {
        var calls = 0;
        Action listener = () => calls++;
        var first = new UnityEvent();
        try
        {
            EventHelper.AddSceneListener(listener, first);
            EventHelper.RemoveListener(listener, new UnityEvent());
            first.Invoke();

            Assert.Equal(1, calls);
        }
        finally
        {
            SceneReferences.ReleaseAll();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddAndRemoveWithCapture(UnityEvent sceneEvent)
    {
        var target = new object();
        Action listener = () => GC.KeepAlive(target);
        EventHelper.AddSceneListener(listener, sceneEvent);
        EventHelper.RemoveListener(listener, sceneEvent);
        return new WeakReference(target);
    }
#endif

    [Fact]
    public void FinishedRoutineLetsGoOfItsSteps()
    {
        var (routine, captured) = RoutineWithCapture();
        while (routine.MoveNext())
        {
        }

        Collect();

        Assert.False(captured.IsAlive);
        Assert.False(routine.MoveNext());
        Assert.Null(routine.Current);
    }

    [Fact]
    public void ReleasedRoutineLetsGoOfItsStepsAndItsNestedRoutine()
    {
        var (routine, captured) = RoutineWithCapture();
        Assert.True(routine.MoveNext());
        var nested = Assert.IsType<SceneCoroutines.Routine>(routine.Current);
        Assert.Same(nested, routine.Current);
        Assert.True(nested.MoveNext());

        routine.Release();
        Collect();

        Assert.False(captured.IsAlive);
        Assert.False(nested.MoveNext());
    }

    [Fact]
    public void FailingRoutineLetsGoAndStillReportsTheFailure()
    {
        var routine = new SceneCoroutines.Routine(Fail());
        Assert.True(routine.MoveNext());
        Assert.Throws<InvalidOperationException>(() => routine.MoveNext());
        Assert.False(routine.MoveNext());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Action Relay, WeakReference Captured) RelayWithCapture()
    {
        var target = new object();
        return (SceneReferences.Relay(() => GC.KeepAlive(target)), new WeakReference(target));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (SceneCoroutines.Routine Routine, WeakReference Captured) RoutineWithCapture()
    {
        var target = new object();
        return (new SceneCoroutines.Routine(Outer(target)), new WeakReference(target));
    }

    private static IEnumerator Outer(object target)
    {
        yield return Inner(target);
        GC.KeepAlive(target);
    }

    private static IEnumerator Inner(object target)
    {
        yield return null;
        GC.KeepAlive(target);
    }

    private static IEnumerator Fail()
    {
        yield return null;
        throw new InvalidOperationException("expected by this test");
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
