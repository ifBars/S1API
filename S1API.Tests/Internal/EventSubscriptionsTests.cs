#if MONOMELON
using S1API.Internal.Abstraction;

namespace S1API.Tests.Internal;

// The IL2CPP records use native weak handles, which need GameAssembly.
public sealed class EventSubscriptionsTests
{
    [Fact]
    public void SameListenerIsRecordedPerEvent()
    {
        Action listener = () => { };
        var first = new object();
        var second = new object();

        EventSubscriptions.For(first, create: true)!.Add((listener, null), listener);

        Assert.True(EventSubscriptions.For(first, create: false)!.ContainsKey((listener, null)));
        Assert.Null(EventSubscriptions.For(second, create: false));
    }
}
#endif
