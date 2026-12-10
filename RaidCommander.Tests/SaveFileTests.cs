using System.Numerics;
using RaidCommander.Brain;
using RaidCommander.Game;

namespace RaidCommander.Tests;

public class SaveFileTests
{
    [Fact]
    public void Commanders_round_trip_by_faction_id()
    {
        var a = new Commander { Faction = 3, InstanceId = 7, CampaignId = "123-gamedata.base" };
        a.Stage = Stage.Siege; a.StageSince = 101.5; a.CommandStart = 99; a.MenStart = 24; a.Woken = true; a.DefendersDownSince = -1;
        a.Outward = new Vector2(0.6f, 0.8f); a.Muster = new Vector2(1234, 5678); a.HasMuster = true; a.Won = false; a.Reason = EndReason.None;
        var ids = new[] { "f0", "f1", "f2", "holy-nation", "f4" };

        var stream = new MemoryStream();
        SaveFile.Write(stream, [a], f => ids[f]);
        stream.Position = 0;
        // Another load order: the same faction now sits at position 1.
        var back = SaveFile.Read(stream, id => id == "holy-nation" ? 1 : -1);

        var b = Assert.Single(back);
        Assert.Equal(1, b.Faction);
        Assert.Equal((7, "123-gamedata.base", Stage.Siege, 101.5, 99.0, 24, true), (b.InstanceId, b.CampaignId, b.Stage, b.StageSince, b.CommandStart, b.MenStart, b.Woken));
        Assert.Equal((a.Outward, a.Muster, true, false, EndReason.None, -1.0), (b.Outward, b.Muster, b.HasMuster, b.Won, b.Reason, b.DefendersDownSince));
    }

    [Fact]
    public void A_faction_missing_now_is_dropped()
    {
        var stream = new MemoryStream();
        SaveFile.Write(stream, [new Commander { Faction = 0, InstanceId = 1, CampaignId = "x" }], _ => "gone");
        stream.Position = 0;
        Assert.Empty(SaveFile.Read(stream, _ => -1));
    }

    [Fact]
    public void A_newer_save_version_is_skipped()
    {
        var stream = new MemoryStream([99, 0, 0, 0]);
        Assert.Empty(SaveFile.Read(stream, _ => 0));
    }

    [Fact]
    public void Version_2_keeps_the_target_the_no_death_window_and_the_weather_spot()
    {
        var a = new Commander { Faction = 0, InstanceId = 2, CampaignId = "c" };
        a.Stage = Stage.WeatherWait; a.TargetTown = 5; a.ReleasedAt = 77.25; a.HasWeatherSpot = true; a.WeatherSpot = new Vector2(-300, 1200);
        a.EmptySince = 80.5; a.Breach = Breach.Wall;
        var stream = new MemoryStream();
        SaveFile.Write(stream, [a], _ => "f");
        stream.Position = 0;
        var b = Assert.Single(SaveFile.Read(stream, _ => 0));
        Assert.Equal((5, 77.25, true, new Vector2(-300, 1200), 80.5, Breach.Wall), (b.TargetTown, b.ReleasedAt, b.HasWeatherSpot, b.WeatherSpot, b.EmptySince, b.Breach));
    }

    [Fact]
    public void A_version_1_save_from_raid_commander_1_0_still_loads()
    {
        // Written field by field as 1.0 wrote it.
        var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(1); w.Write(1);
            w.Write("holy-nation"); w.Write(4); w.Write("raid");
            w.Write((byte)Stage.Muster); w.Write(12.5); w.Write(12.0); w.Write(18); w.Write(false); w.Write(-1.0);
            w.Write(1f); w.Write(0f); w.Write(500f); w.Write(-200f); w.Write(true); w.Write(false); w.Write((byte)EndReason.None);
        }
        stream.Position = 0;
        var b = Assert.Single(SaveFile.Read(stream, _ => 2));
        Assert.Equal((2, 4, Stage.Muster, 12.5, 18, new Vector2(500, -200), true), (b.Faction, b.InstanceId, b.Stage, b.StageSince, b.MenStart, b.Muster, b.HasMuster));
        // What 1.0 did not save starts unknown: the target is learnt at the first look (no re-plan), no window, no halt spot.
        Assert.Equal((0, -1.0, false, -1.0, Breach.None), (b.TargetTown, b.ReleasedAt, b.HasWeatherSpot, b.EmptySince, b.Breach));
    }
}
