using S1API.Lifecycle;

namespace S1API.Tests.Lifecycle;

public sealed class GameLifecycleDispatchTests
{
    [Fact]
    public void AThrowingSubscriberDoesNotSkipTheOnesAfterIt()
    {
        var calls = new List<string>();
        var errors = new List<Exception>();
        var failure = new InvalidOperationException("subscriber failed");
        Action handlers = () => calls.Add("first");
        handlers += () => throw failure;
        handlers += () => calls.Add("last");

        GameLifecycle.InvokeEach(handlers, errors.Add);

        Assert.Equal(new[] { "first", "last" }, calls);
        Assert.Same(failure, Assert.Single(errors));
    }
}
