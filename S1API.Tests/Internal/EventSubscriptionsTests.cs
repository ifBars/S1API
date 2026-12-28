#if MONOMELON
using S1API.Internal.Abstraction;
using UnityEngine.Events;

namespace S1API.Tests.Internal;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EventSubscriptionsCollection
{
    public const string Name = "Event subscriptions";
}

// The IL2CPP records use native weak handles, which need GameAssembly.
#pragma warning disable CS0618
[Collection(EventSubscriptionsCollection.Name)]
public sealed class EventSubscriptionsTests
{
    [Fact]
    public void SameListenerIsTrackedPerOwnerAndEventName()
    {
        int calls = 0;
        Action listener = () => calls++;
        var first = new Source();
        var second = new Source();

        try
        {
            Add(listener, first, "opened");
            Add(listener, first, "opened");
            Add(listener, first, "closed");
            Add(listener, second, "opened");

            first.Raise("opened");
            Assert.Equal(1, calls);
            first.Raise("closed");
            second.Raise("opened");
            Assert.Equal(3, calls);

            Remove(listener, first, "opened");
            first.Raise("opened");
            Assert.Equal(3, calls);
            first.Raise("closed");
            second.Raise("opened");
            Assert.Equal(5, calls);
        }
        finally
        {
            Remove(listener, first, "opened");
            Remove(listener, first, "closed");
            Remove(listener, second, "opened");
        }
    }

    [Fact]
    public void SameListenerWorksOnSeveralUnityEvents()
    {
        int calls = 0;
        Action listener = () => calls++;
        var first = new UnityEvent();
        var second = new UnityEvent();

        try
        {
            EventHelper.AddListener(listener, first);
            EventHelper.AddListener(listener, first);
            EventHelper.AddListener(listener, second);

            first.Invoke();
            second.Invoke();
            Assert.Equal(2, calls);

            EventHelper.RemoveListener(listener, first);
            first.Invoke();
            second.Invoke();
            Assert.Equal(3, calls);
        }
        finally
        {
            EventHelper.RemoveListener(listener, first);
            EventHelper.RemoveListener(listener, second);
        }
    }

    private static void Add(Action listener, Source source, string name) =>
        EventHelper.AddListener(listener, source, name, handler => source.Handlers[name] = source.Handlers.GetValueOrDefault(name) + handler);

    private static void Remove(Action listener, Source source, string name) =>
        EventHelper.RemoveListener(listener, source, name, handler => source.Handlers[name] = source.Handlers.GetValueOrDefault(name) - handler);

    private sealed class Source
    {
        internal readonly Dictionary<string, Action?> Handlers = new();

        internal void Raise(string name) => Handlers.GetValueOrDefault(name)?.Invoke();
    }
}
#pragma warning restore CS0618
#endif
