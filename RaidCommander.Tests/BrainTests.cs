using RaidCommander.Brain;

namespace RaidCommander.Tests;

public class BrainTests
{
    static readonly Options O = new();

    /// <summary>A loaded raid far from the base on a clear day, nobody lost.</summary>
    static RaidView Far() => new()
    {
        Now = 10, CommandStart = 9, Phase = 0, Loaded = true, LeaderToBase = 20000, MusterDistance = 3250, MenStart = 20, MenUp = 20,
        HasAnnouncement = true, Way = WayIn.Open, DefendersUp = 3, DefendersDownSince = -1,
    };

    static RaidView Near() => Far() with { LeaderToBase = 3400 };

    static Decision Next(RaidView v, Stage s, double since = 9, Options? o = null) => RaidCommander.Brain.Brain.Next(v, s, since, o ?? O);

    [Theory]
    [InlineData(Stage.Released)]
    [InlineData(Stage.Withdraw)]
    [InlineData(Stage.Overrun)]
    public void Ended_stages_stay(Stage s) => Assert.Equal(Decision.Stay(s), Next(Far(), s));

    [Fact]
    public void Turned_off_releases() => Assert.Equal(new Decision(Stage.Released, RaidAct.None, EndReason.Disabled), Next(Far(), Stage.March, o: O with { Enabled = false }));

    [Fact]
    public void A_raid_the_game_ended_is_released() =>
        Assert.Equal(new Decision(Stage.Released, RaidAct.None, EndReason.EndedByGame), Next(Far() with { Phase = 2 }, Stage.Siege));

    [Fact]
    public void Far_away_and_unloaded_it_just_waits() => Assert.Equal(Decision.Stay(Stage.March), Next(Far() with { Loaded = false }, Stage.March));

    [Fact]
    public void Unloaded_during_the_assault_is_handed_back() =>
        Assert.Equal(new Decision(Stage.Released, RaidAct.None, EndReason.Unloaded), Next(Far() with { Loaded = false, Phase = 1 }, Stage.Siege));

    [Fact]
    public void Too_long_gives_up() =>
        Assert.Equal(new Decision(Stage.Withdraw, RaidAct.Defeat, EndReason.TooLong), Next(Far() with { Now = 9 + 24.1 }, Stage.Siege));

    [Fact]
    public void Long_unloaded_travel_does_not_count()
    {
        // A whole-map raid walks 65+ game hours unloaded; the limit counts from the first loaded look.
        Assert.Equal(Stage.Muster, Next(Near() with { Now = 80, CommandStart = 79.9 }, Stage.March).Next);
        Assert.Equal(Decision.Stay(Stage.March), Next(Far() with { Now = 80, CommandStart = -1 }, Stage.March));
    }

    [Fact]
    public void Marching_on_a_clear_day() => Assert.Equal(Decision.Stay(Stage.March), Next(Far(), Stage.March));

    [Fact]
    public void Acid_rain_where_they_walk_makes_them_wait() => Assert.Equal(Stage.WeatherWait, Next(Far() with { BadWeatherHere = true }, Stage.March).Next);

    [Fact]
    public void Ignoring_weather_never_waits() =>
        Assert.Equal(Stage.Muster, Next(Near() with { BadWeatherHere = true, BadWeatherAhead = true }, Stage.March, o: O with { Weather = WeatherCaution.Ignore }).Next);

    [Fact]
    public void Near_the_base_they_gather() => Assert.Equal(Stage.Muster, Next(Near(), Stage.March).Next);

    [Fact]
    public void Near_the_base_in_acid_rain_they_wait() => Assert.Equal(Stage.WeatherWait, Next(Near() with { BadWeatherAhead = true }, Stage.March).Next);

    [Fact]
    public void Without_gathering_the_herald_goes_straight_up() => Assert.Equal(Stage.Herald, Next(Near(), Stage.March, o: O with { Muster = false }).Next);

    [Fact]
    public void The_weather_clears_and_they_march_on() => Assert.Equal(Stage.March, Next(Far(), Stage.WeatherWait).Next);

    [Fact]
    public void A_wait_too_long_turns_them_back() =>
        Assert.Equal(new Decision(Stage.Withdraw, RaidAct.Defeat, EndReason.WeatherGivenUp), Next(Far() with { BadWeatherHere = true, Now = 22 }, Stage.WeatherWait, since: 9.5));

    [Fact]
    public void Still_raining_they_keep_waiting() => Assert.Equal(Decision.Stay(Stage.WeatherWait), Next(Far() with { BadWeatherAhead = true }, Stage.WeatherWait));

    [Fact]
    public void Gathered_they_send_the_herald() => Assert.Equal(Stage.Herald, Next(Near() with { AllAtMuster = true }, Stage.Muster).Next);

    [Fact]
    public void Stragglers_waited_for_an_hour_at_most() => Assert.Equal(Stage.Herald, Next(Near() with { Now = 10.1 }, Stage.Muster, since: 9).Next);

    [Fact]
    public void Still_gathering() => Assert.Equal(Decision.Stay(Stage.Muster), Next(Near(), Stage.Muster, since: 9.5));

    [Fact]
    public void Weather_turning_while_gathering() => Assert.Equal(Stage.WeatherWait, Next(Near() with { BadWeatherHere = true }, Stage.Muster).Next);

    // ---- herald and size-up ----

    [Fact]
    public void No_demand_skips_the_herald_and_attacks() =>
        Assert.Equal(new Decision(Stage.Assault, RaidAct.StartAssault), Next(Near() with { HasAnnouncement = false, AllAtMuster = true }, Stage.Muster));

    [Fact]
    public void Refused_demand_attacks() => Assert.Equal(new Decision(Stage.Assault), Next(Near() with { Phase = 1 }, Stage.Herald));

    [Fact]
    public void Said_and_no_answer_attacks() =>
        Assert.Equal(new Decision(Stage.Assault, RaidAct.StartAssault), Next(Near() with { Announced = true }, Stage.Herald));

    [Fact]
    public void Talk_still_open_waits() => Assert.Equal(Decision.Stay(Stage.Herald), Next(Near() with { Announced = true, TalkPending = true }, Stage.Herald, since: 9.5));

    [Fact]
    public void Herald_waits_an_hour_at_most() => Assert.Equal(Stage.Assault, Next(Near() with { Now = 10.5 }, Stage.Herald, since: 9.4).Next);

    [Fact]
    public void Outnumbered_two_to_one_turns_back() =>
        Assert.Equal(new Decision(Stage.Withdraw, RaidAct.Defeat, EndReason.Hopeless), Next(Near() with { DefendersUp = 40 }, Stage.Assess));

    [Fact]
    public void Attacked_first_they_never_turn_back() => Assert.Equal(Stage.Assault, Next(Near() with { DefendersUp = 40, Woken = true }, Stage.Assess).Next);

    [Fact]
    public void Size_up_off() => Assert.Equal(Stage.Assault, Next(Near() with { DefendersUp = 40 }, Stage.Assess, o: O with { SizeUp = false }).Next);

    [Fact]
    public void A_locked_gate_means_siege() =>
        Assert.Equal(new Decision(Stage.Siege, RaidAct.StartAssault), Next(Near() with { Way = WayIn.Gate }, Stage.Assess));

    [Fact]
    public void No_gate_at_all_means_siege_too() => Assert.Equal(Stage.Siege, Next(Near() with { Way = WayIn.Wall }, Stage.Assess).Next);

    [Fact]
    public void Siege_off_attacks_anyway() => Assert.Equal(Stage.Assault, Next(Near() with { Way = WayIn.Gate }, Stage.Assess, o: O with { Siege = false }).Next);

    [Fact]
    public void Shot_while_gathering_fights_back_at_once() =>
        Assert.Equal(new Decision(Stage.Assault, RaidAct.StartAssault), Next(Near() with { Woken = true }, Stage.Muster));

    [Fact]
    public void Shot_on_the_road_fights_back_too() => Assert.Equal(Stage.Assault, Next(Far() with { Woken = true }, Stage.March).Next);

    [Fact]
    public void Wake_off_ignores_the_shot() => Assert.Equal(Decision.Stay(Stage.March), Next(Far() with { Woken = true }, Stage.March, o: O with { WakeOnFirstShot = false }));

    // ---- the fight ----

    static RaidView Fighting() => Near() with { Phase = 1, Way = WayIn.Open };

    [Fact]
    public void Assault_goes_on() => Assert.Equal(Decision.Stay(Stage.Assault), Next(Fighting(), Stage.Assault));

    [Fact]
    public void Gate_shut_in_their_face_means_siege() => Assert.Equal(Stage.Siege, Next(Fighting() with { Way = WayIn.Gate }, Stage.Assault).Next);

    [Fact]
    public void Breach_open_means_assault() => Assert.Equal(Stage.Assault, Next(Fighting(), Stage.Siege).Next);

    [Fact]
    public void Siege_goes_on() => Assert.Equal(Decision.Stay(Stage.Siege), Next(Fighting() with { Way = WayIn.Gate }, Stage.Siege, since: 9));

    [Fact]
    public void Siege_given_up_after_its_hours() =>
        Assert.Equal(new Decision(Stage.Withdraw, RaidAct.Defeat, EndReason.SiegeGivenUp), Next(Fighting() with { Way = WayIn.Gate, Now = 16 }, Stage.Siege, since: 9.9));

    [Fact]
    public void Forty_five_percent_lost_pulls_back() =>
        Assert.Equal(new Decision(Stage.Withdraw, RaidAct.Defeat, EndReason.Losses), Next(Fighting() with { MenUp = 11 }, Stage.Assault));

    [Fact]
    public void Seventy_five_percent_lost_runs() =>
        Assert.Equal(new Decision(Stage.Withdraw, RaidAct.DefeatAndRout, EndReason.Rout), Next(Fighting() with { MenUp = 5 }, Stage.Siege));

    [Fact]
    public void Leader_down_counts_extra() => Assert.Equal(EndReason.Losses, Next(Fighting() with { MenUp = 14, LeaderDown = true }, Stage.Assault).Reason);   // 30% + 15%

    [Fact]
    public void Under_the_line_fights_on() => Assert.Equal(Decision.Stay(Stage.Assault), Next(Fighting() with { MenUp = 14 }, Stage.Assault));   // 30%

    [Fact]
    public void Nobody_standing_for_two_minutes_is_overrun() =>
        Assert.Equal(new Decision(Stage.Overrun, RaidAct.Victory, EndReason.Overrun), Next(Fighting() with { DefendersDownSince = 9.9 }, Stage.Assault));

    [Fact]
    public void Nobody_standing_for_a_moment_is_not_yet_overrun() => Assert.Equal(Decision.Stay(Stage.Assault), Next(Fighting() with { DefendersDownSince = 9.99 }, Stage.Assault));

    [Fact]
    public void Losses_beat_a_win() => Assert.Equal(EndReason.Rout, Next(Fighting() with { MenUp = 2, DefendersDownSince = 5 }, Stage.Assault).Reason);

    // ---- 1.1: the way in that can't be read, raiders already inside ----

    [Fact]
    public void A_moment_the_way_cant_be_read_keeps_the_siege() =>
        // 1.0 read Unknown as broken in: a false "has broken into" message, then "goes back to the siege" at the next look.
        Assert.Equal(Decision.Stay(Stage.Siege), Next(Fighting() with { Way = WayIn.Unknown }, Stage.Siege));

    [Fact]
    public void A_way_that_cant_be_read_keeps_the_assault_too() => Assert.Equal(Decision.Stay(Stage.Assault), Next(Fighting() with { Way = WayIn.Unknown }, Stage.Assault));

    [Fact]
    public void Raiders_already_inside_fight_on_when_the_gate_shuts_behind_them() =>
        Assert.Equal(Decision.Stay(Stage.Assault), Next(Fighting() with { Way = WayIn.Gate, RaidersInside = 3 }, Stage.Assault));

    [Fact]
    public void Nobody_inside_any_more_goes_back_to_the_siege() => Assert.Equal(Stage.Siege, Next(Fighting() with { Way = WayIn.Gate, RaidersInside = 0 }, Stage.Assault).Next);

    [Fact]
    public void Someone_getting_inside_ends_the_siege() => Assert.Equal(Stage.Assault, Next(Fighting() with { Way = WayIn.Wall, RaidersInside = 1 }, Stage.Siege).Next);

    [Fact]
    public void Already_inside_at_the_size_up_means_assault() =>
        Assert.Equal(new Decision(Stage.Assault, RaidAct.StartAssault), Next(Near() with { Way = WayIn.Gate, RaidersInside = 2 }, Stage.Assess));

    [Fact]
    public void A_fresh_assault_does_not_swap_straight_back_to_a_siege() =>
        Assert.Equal(Decision.Stay(Stage.Assault), Next(Fighting() with { Way = WayIn.Gate, Now = 10.02 }, Stage.Assault, since: 10));

    [Fact]
    public void A_demand_already_given_sends_no_second_herald() =>
        Assert.Equal(new Decision(Stage.Assault, RaidAct.StartAssault), Next(Near() with { AllAtMuster = true, Announced = true }, Stage.Muster));

    // ---- 1.1: herald down ----

    [Fact]
    public void A_herald_who_went_down_does_not_keep_the_army_waiting() =>
        Assert.Equal(new Decision(Stage.Assault, RaidAct.StartAssault), Next(Near() with { LeaderDown = true }, Stage.Herald, since: 9.9));

    [Fact]
    public void No_herald_is_sent_when_the_leader_is_down() =>
        Assert.Equal(new Decision(Stage.Assault, RaidAct.StartAssault), Next(Near() with { AllAtMuster = true, LeaderDown = true }, Stage.Muster));

    // ---- 1.1: an empty base ----

    [Fact]
    public void An_empty_base_is_handed_back_after_an_hour() =>
        Assert.Equal(new Decision(Stage.Released, RaidAct.None, EndReason.EmptyBase), Next(Fighting() with { EmptyHours = 1.0 }, Stage.Assault));

    [Fact]
    public void Empty_for_a_while_fights_on() => Assert.Equal(Decision.Stay(Stage.Assault), Next(Fighting() with { EmptyHours = 0.5 }, Stage.Assault));

    [Fact]
    public void The_empty_base_rule_is_for_the_assault_only() =>
        Assert.Equal(Decision.Stay(Stage.Siege), Next(Fighting() with { Way = WayIn.Gate, EmptyHours = 5 }, Stage.Siege));

    [Fact]
    public void Losses_still_come_before_an_empty_base() => Assert.Equal(EndReason.Rout, Next(Fighting() with { MenUp = 2, EmptyHours = 5 }, Stage.Assault).Reason);

    // ---- 1.1: the gathering wait is a setting ----

    [Fact]
    public void The_gathering_wait_follows_its_setting()
    {
        var quick = O with { MusterHours = 0.25 };
        Assert.Equal(Stage.Herald, Next(Near() with { Now = 9.3 }, Stage.Muster, since: 9, o: quick).Next);
        Assert.Equal(Decision.Stay(Stage.Muster), Next(Near() with { Now = 9.2 }, Stage.Muster, since: 9, o: quick));
    }
}
