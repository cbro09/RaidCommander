using RaidCommander.Brain;

namespace RaidCommander.Tests;

public class WordsTests
{
    static string? Say(Stage from, Decision d, WayIn way = WayIn.Gate, bool capture = true, Breach breach = Breach.None, bool cleared = true) =>
        Words.OnChange(from, d, "Holy Nation Army", "Hub Outpost", "acid rain", way, capture, breach, cleared);

    [Theory]
    [InlineData(EndReason.Losses, "heavy losses")]
    [InlineData(EndReason.Rout, "runs")]
    [InlineData(EndReason.Hopeless, "thinks better")]
    [InlineData(EndReason.SiegeGivenUp, "siege")]
    [InlineData(EndReason.WeatherGivenUp, "acid rain")]
    [InlineData(EndReason.TooLong, "gives up")]
    public void Every_withdraw_reason_has_words(EndReason reason, string part) =>
        Assert.Contains(part, Say(Stage.Assault, new Decision(Stage.Withdraw, RaidAct.Defeat, reason)));

    [Fact]
    public void Siege_names_the_gate_or_the_wall()
    {
        Assert.Contains("gate", Say(Stage.Muster, new Decision(Stage.Siege), WayIn.Gate));
        Assert.Contains("wall", Say(Stage.Muster, new Decision(Stage.Siege), WayIn.Wall));
    }

    [Theory]
    [InlineData(Breach.Gate, "breaks down the gate of Hub Outpost")]
    [InlineData(Breach.Wall, "breaks through the wall of Hub Outpost")]
    [InlineData(Breach.None, "finds a way into Hub Outpost")]
    public void Breaking_in_says_how(Breach breach, string part) => Assert.Contains(part, Say(Stage.Siege, new Decision(Stage.Assault), breach: breach));

    [Fact]
    public void The_weather_letting_up_is_told()
    {
        Assert.Equal("The acid rain lets up and Holy Nation Army marches on toward Hub Outpost.", Say(Stage.WeatherWait, new Decision(Stage.March)));
        // Weather caution switched off while it waited: it goes on although the rain has not stopped.
        Assert.Contains("despite the acid rain", Say(Stage.WeatherWait, new Decision(Stage.March), cleared: false));
    }

    [Fact]
    public void Marching_on_from_anywhere_else_says_nothing() => Assert.Null(Say(Stage.Muster, new Decision(Stage.March)));

    [Fact]
    public void The_herald_is_told() => Assert.Equal("Holy Nation Army sends its leader forward to Hub Outpost with a demand.", Say(Stage.Muster, new Decision(Stage.Herald)));

    [Fact]
    public void An_empty_base_is_told() =>
        Assert.Contains("finds Hub Outpost deserted", Say(Stage.Assault, new Decision(Stage.Released, RaidAct.None, EndReason.EmptyBase)));

    [Fact]
    public void Overrun_says_captives_only_when_taken()
    {
        Assert.Contains("captive", Say(Stage.Assault, new Decision(Stage.Overrun, RaidAct.Victory), capture: true));
        Assert.DoesNotContain("captive", Say(Stage.Assault, new Decision(Stage.Overrun, RaidAct.Victory), capture: false));
    }

    [Fact]
    public void Released_says_nothing() => Assert.Null(Say(Stage.Siege, new Decision(Stage.Released)));

    [Fact]
    public void Weather_kind_words()
    {
        Assert.Equal("acid rain", Words.Weather(Meitou.Data.World.WeatherAffecting.Acid));
        Assert.Equal("gas", Words.Weather(Meitou.Data.World.WeatherAffecting.Gas));
        Assert.Equal("burning wind", Words.Weather(Meitou.Data.World.WeatherAffecting.Burning));
    }
}
