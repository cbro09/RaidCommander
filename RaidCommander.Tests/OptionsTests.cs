namespace RaidCommander.Tests;

public class OptionsTests
{
    [Fact]
    public void Page_defaults_are_the_option_defaults() => Assert.Equal(new Options(), new SettingsPage().ToOptions());

    [Theory]
    [InlineData("As the base game", RaidOutcome.Vanilla)]
    [InlineData("They take captives", RaidOutcome.Captives)]
    [InlineData("They take captives, never kill", RaidOutcome.CaptivesNeverKilled)]
    [InlineData("nonsense", RaidOutcome.CaptivesNeverKilled)]
    public void Outcome_from_the_list(string label, RaidOutcome expected) =>
        Assert.Equal(expected, new SettingsPage { Outcome = label }.ToOptions().Outcome);

    [Theory]
    [InlineData("Ignore", WeatherCaution.Ignore)]
    [InlineData("Very careful", WeatherCaution.VeryCareful)]
    [InlineData("", WeatherCaution.Careful)]
    public void Weather_from_the_list(string label, WeatherCaution expected) =>
        Assert.Equal(expected, new SettingsPage { Weather = label }.ToOptions().Weather);

    [Fact]
    public void Every_list_default_is_one_of_its_options()
    {
        foreach (var p in typeof(SettingsPage).GetProperties())
            if (p.GetCustomAttributes(typeof(Meitou.Modding.SettingAttribute), false) is [Meitou.Modding.SettingAttribute { Options.Length: > 0 } a])
                Assert.Contains((string)p.GetValue(new SettingsPage())!, a.Options);
    }

    [Fact]
    public void Describe_names_the_outcome() => Assert.Contains("captives", new Options().Describe());

    [Fact]
    public void The_gathering_wait_is_a_setting()
    {
        Assert.Equal(1, new SettingsPage().ToOptions().MusterHours);
        Assert.Equal(0.25, new SettingsPage { MusterHours = 0.25 }.ToOptions().MusterHours);
        Assert.Contains("gather at 1.3x, up to 1 h", new Options().Describe());
    }

    [Theory]
    [InlineData(true, RaidOutcome.CaptivesNeverKilled, true)]
    [InlineData(false, RaidOutcome.CaptivesNeverKilled, false)]
    [InlineData(true, RaidOutcome.Captives, false)]
    [InlineData(true, RaidOutcome.Vanilla, false)]
    public void Nobody_is_kept_from_death_unless_the_mod_is_on_and_never_kill_is_chosen(bool enabled, RaidOutcome outcome, bool expected) =>
        Assert.Equal(expected, RaidCommander.Game.Protection.Active(new Options { Enabled = enabled, Outcome = outcome }));
}
