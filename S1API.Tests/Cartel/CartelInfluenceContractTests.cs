using S1API.Cartel;
using S1API.Map;

namespace S1API.Tests.Cartel;

public sealed class CartelInfluenceContractTests
{
    [Fact]
    public void InfluenceChangedEventExistsOnEveryRuntime()
    {
        var influenceChanged = typeof(CartelInfluence).GetEvent(nameof(CartelInfluence.OnInfluenceChanged));

        Assert.NotNull(influenceChanged);
        Assert.Equal(typeof(Action<Region, float, float>), influenceChanged!.EventHandlerType);
    }
}
