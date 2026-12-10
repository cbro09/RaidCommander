using RaidCommander.Brain;

namespace RaidCommander.Tests;

public class MoraleTests
{
    [Theory]
    [InlineData(0, 0, false, 0f)]       // nobody counted yet
    [InlineData(10, 10, false, 0f)]
    [InlineData(10, 6, false, 0.4f)]
    [InlineData(10, 0, false, 1f)]
    [InlineData(10, 12, false, 0f)]     // more standing than counted: no negative loss
    [InlineData(10, 8, true, 0.35f)]    // 20% lost + 15% for the leader
    [InlineData(10, 1, true, 1f)]       // capped at 1
    public void Loss_share(int start, int up, bool leaderDown, float expected) =>
        Assert.Equal(expected, Morale.LossShare(start, up, leaderDown), 3);
}
