using RaidCommander.Brain;

namespace RaidCommander.Tests;

public class TypesTests
{
    // Stages and end reasons are saved by number: these numbers must never change.
    [Fact]
    public void Saved_numbers_are_fixed()
    {
        Assert.Equal(0, (int)Stage.March);
        Assert.Equal(6, (int)Stage.Siege);
        Assert.Equal(9, (int)Stage.Released);
        Assert.Equal(3, (int)EndReason.Hopeless);
        Assert.Equal(10, (int)EndReason.Disabled);
        Assert.Equal(11, (int)EndReason.TargetLost);
        Assert.Equal(12, (int)EndReason.EmptyBase);
        Assert.Equal(13, (int)EndReason.Fault);
        Assert.Equal(1, (int)Breach.Gate);
        Assert.Equal(2, (int)Breach.Wall);
    }

    [Fact]
    public void Stay_keeps_the_stage_and_does_nothing()
    {
        var d = Decision.Stay(Stage.Muster);
        Assert.Equal(Stage.Muster, d.Next);
        Assert.Equal(RaidAct.None, d.Act);
        Assert.Equal(EndReason.None, d.Reason);
    }
}
