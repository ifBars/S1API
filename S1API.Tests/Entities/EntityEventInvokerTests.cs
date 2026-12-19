using S1API.Internal.Entities;

namespace S1API.Tests.Entities;

/// <summary>Serializes the tests that swap the static log sink of <see cref="EntityEventInvoker"/>.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EntityEventCollection
{
    public const string Name = "EntityEvents";
}

[Collection(EntityEventCollection.Name)]
public sealed class EntityEventInvokerTests : IDisposable
{
    private readonly List<(string Level, string Message)> _log = new();

    public EntityEventInvokerTests() => EntityEventInvoker.LogSinkForTesting = (level, message) => _log.Add((level, message));

    public void Dispose() => EntityEventInvoker.LogSinkForTesting = null;

    [Fact]
    public void ThrowingHandlerIsLoggedAndLaterHandlersRun()
    {
        var calls = new List<int>();
        Action<int> handlers = value => calls.Add(value);
        handlers += _ => throw new InvalidOperationException("boom");
        handlers += value => calls.Add(value * 10);

        EntityEventInvoker.Invoke(handlers, 2, "OnTest", "npc_a");

        Assert.Equal(new[] { 2, 20 }, calls);
        var error = Assert.Single(_log);
        Assert.Equal("error", error.Level);
        Assert.Contains("A handler of OnTest of npc_a threw", error.Message);
        Assert.Contains("boom", error.Message);
    }

    [Fact]
    public void ParameterlessAndTwoArgumentOverloadsIsolateHandlers()
    {
        int plain = 0;
        Action plainHandlers = () => throw new InvalidOperationException("first");
        plainHandlers += () => plain++;
        var pairs = new List<string>();
        Action<string, int> pairHandlers = (_, _) => throw new InvalidOperationException("second");
        pairHandlers += (name, value) => pairs.Add(name + value);

        EntityEventInvoker.Invoke(plainHandlers, "OnPlain", "npc_a");
        EntityEventInvoker.Invoke(pairHandlers, "x", 1, "OnPair", "any NPC");

        Assert.Equal(1, plain);
        Assert.Equal(new[] { "x1" }, pairs);
        Assert.Equal(2, _log.Count(l => l.Level == "error"));
    }

    [Fact]
    public void RepeatedFailureOfTheSameHandlerIsLoggedOnceAtErrorLevel()
    {
        Action<int> handlers = _ => throw new InvalidOperationException("again");

        EntityEventInvoker.Invoke(handlers, 1, "OnRepeat", "npc_a");
        EntityEventInvoker.Invoke(handlers, 2, "OnRepeat", "npc_b");
        EntityEventInvoker.Invoke(handlers, 3, "OnRepeat", "npc_a");

        var error = Assert.Single(_log, entry => entry.Level == "error");
        Assert.Contains("A handler of OnRepeat of npc_a threw", error.Message);
        Assert.Equal(2, _log.Count(entry => entry.Level == "debug" && entry.Message.Contains("threw again")));
    }

    [Fact]
    public void FailuresOfDifferentHandlersOrEventsAreEachLoggedOnce()
    {
        Action<int> first = _ => throw new InvalidOperationException("first");
        Action<int> second = _ => throw new InvalidOperationException("second");

        EntityEventInvoker.Invoke(first, 1, "OnOne", "npc_a");
        EntityEventInvoker.Invoke(second, 1, "OnOne", "npc_a");
        EntityEventInvoker.Invoke(first, 1, "OnTwo", "npc_a");
        EntityEventInvoker.Invoke(first, 1, "OnOne", "npc_a");

        Assert.Equal(3, _log.Count(entry => entry.Level == "error"));
    }

    [Fact]
    public void NullHandlersDoNothingAndLogNothing()
    {
        EntityEventInvoker.Invoke(null, "OnPlain", "npc_a");
        EntityEventInvoker.Invoke<int>(null, 1, "OnTest", "npc_a");
        EntityEventInvoker.Invoke<int, int>(null, 1, 2, "OnPair", "npc_a");

        Assert.Empty(_log);
    }

    [Fact]
    public void DebugGoesToTheSinkAtDebugLevel()
    {
        Assert.True(EntityEventInvoker.DebugEnabled);

        EntityEventInvoker.Debug("line");

        Assert.Equal(("debug", "line"), Assert.Single(_log));
    }
}
