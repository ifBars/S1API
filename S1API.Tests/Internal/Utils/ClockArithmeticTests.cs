using S1API.Internal.Utils;

namespace S1API.Tests.Internal.Utils;

public sealed class ClockArithmeticTests
{
    [Theory]
    [InlineData(2100, 500, 480)]
    [InlineData(2200, 500, 420)]
    [InlineData(101, 500, 239)]
    [InlineData(2155, 2300, 65)]
    [InlineData(2355, 200, 125)]
    public void MinutesBetweenTimesCrossesMidnight(int from, int to, int expected)
    {
        Assert.Equal(expected, ClockArithmetic.MinutesBetween(from, to));
    }

    [Theory]
    [InlineData(2200, 2155)]
    [InlineData(2210, 2205)]
    [InlineData(3, 2358)]
    public void SubtractingMinutesKeepsAValidTime(int time, int expected)
    {
        Assert.Equal(expected, ClockArithmetic.Subtract(time, 5));
    }
}
