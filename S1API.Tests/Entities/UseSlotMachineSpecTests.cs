using S1API.Entities.Schedule;

namespace S1API.Tests.Entities;

public sealed class UseSlotMachineSpecTests
{
    [Theory]
    [InlineData(1630, 1800, 90)]
    [InlineData(2200, 200, 240)]
    [InlineData(1830, 1830, 1440)]
    public void SessionLengthCrossesMidnight(int start, int end, int expected)
    {
        Assert.Equal(expected, UseSlotMachineSpec.GetSessionMinutes(start, end));
    }

    [Theory]
    [InlineData(1630, 2300, 395)]
    [InlineData(2200, 200, 245)]
    [InlineData(2359, 2356, 1439)]
    [InlineData(1800, 1800, 1439)]
    public void BuildingStayCoversEntryAndSession(int start, int end, int expected)
    {
        Assert.Equal(expected, UseSlotMachineSpec.GetBuildingStayMinutes(start, end));
    }
}
