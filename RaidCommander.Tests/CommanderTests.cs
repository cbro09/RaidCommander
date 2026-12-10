using System.Numerics;
using RaidCommander.Brain;
using RaidCommander.Game;

namespace RaidCommander.Tests;

public class CommanderTests
{
    static Commander Raid(Stage stage) => new() { Faction = 0, InstanceId = 1, CampaignId = "c", Stage = stage, StageSince = 10, CommandStart = 8 };

    [Fact]
    public void Forgetting_the_plan_clears_every_spot_made_for_the_old_base()
    {
        var c = Raid(Stage.Herald);
        c.HasMuster = true; c.Muster = new Vector2(5, 5); c.Shelter = new Vector2(1, 1); c.HasWeatherSpot = true; c.DefendersDownSince = 3;
        c.EmptySince = 4; c.Breach = Breach.Gate; c.GateBuilding = "gate-1"; c.Way = WayIn.Gate;
        c.ForgetPlan();
        Assert.Equal((false, (Vector2?)null, false, -1.0, -1.0, Breach.None, (string?)null, WayIn.Unknown),
            (c.HasMuster, c.Shelter, c.HasWeatherSpot, c.DefendersDownSince, c.EmptySince, c.Breach, c.GateBuilding, c.Way));
        // What the raid is and how it has done so far is kept.
        Assert.Equal((Stage.Herald, 8.0), (c.Stage, c.CommandStart));
    }

    [Fact]
    public void The_f10_clock_shows_the_stage_against_its_limit_and_the_raid_against_its_own()
    {
        var o = new Options();
        Assert.Equal(" 1.5/6 h (raid 3.5/24 h)", RaidCommanderSystem.Clock(Raid(Stage.Siege), 11.5, o));
        Assert.Equal(" 0.5/12 h (raid 2.5/24 h)", RaidCommanderSystem.Clock(Raid(Stage.WeatherWait), 10.5, o));
        Assert.Equal(" 0.2/0.25 h (raid 2.2/24 h)", RaidCommanderSystem.Clock(Raid(Stage.Muster), 10.2, o with { MusterHours = 0.25 }));
        // A stage with no limit of its own shows only the raid's clock; one not yet seen near your people, nothing.
        Assert.Equal(" (raid 4.0/24 h)", RaidCommanderSystem.Clock(Raid(Stage.Assault), 12, o));
        Assert.Equal("", RaidCommanderSystem.Clock(new Commander { Faction = 0, InstanceId = 1, CampaignId = "c", Stage = Stage.March }, 12, o));
        // Ended: no clock.
        Assert.Equal("", RaidCommanderSystem.Clock(Raid(Stage.Withdraw), 12, o));
    }
}
