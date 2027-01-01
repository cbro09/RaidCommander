using System.Numerics;
using Meitou.Simulation;
using RaidCommander.Brain;

namespace RaidCommander.Game;

/// <summary>One commanded raid (serial state). The saved part is written by <see cref="SaveFile"/>; spots and the breach team are found again after a load.</summary>
public sealed class Commander
{
    /// <summary>The raiding faction, a position in the factions (saved as the faction's record id).</summary>
    public required int Faction { get; init; }
    /// <summary>The game's <c>CampaignInstance.Id</c> (unique within its faction).</summary>
    public required int InstanceId { get; init; }
    public required string CampaignId { get; init; }

    public Stage Stage { get; set; }
    public double StageSince { get; set; }
    /// <summary>The first loaded look (-1: not yet).</summary>
    public double CommandStart { get; set; } = -1;
    public int MenStart { get; set; }
    public bool Woken { get; set; }
    public double DefendersDownSince { get; set; } = -1;
    public Vector2 Outward { get; set; }
    public Vector2 Muster { get; set; }
    public bool HasMuster { get; set; }
    /// <summary>The raid beat the base (it may carry people off).</summary>
    public bool Won { get; set; }
    public EndReason Reason { get; set; }
    /// <summary>When it stopped being commanded (-1: still is): the no-death window runs an hour from here. Saved since save version 2.</summary>
    public double ReleasedAt { get; set; } = -1;
    /// <summary>
    /// The player town the plan was made for (its number; 0: not known yet, as in a version-1 save). The game sends a raid on to another of the
    /// player's bases when nobody of theirs is left in this one; the plan is then made again for the new base.
    /// </summary>
    public int TargetTown { get; set; }
    /// <summary>Where the raid halted for bad weather (it waits until this spot and its gathering spot are clear), while <see cref="HasWeatherSpot"/>.</summary>
    public Vector2 WeatherSpot { get; set; }
    public bool HasWeatherSpot { get; set; }
    /// <summary>Since when the assault has stood in a base nobody of the player's is in, with no raider fighting (-1: not so).</summary>
    public double EmptySince { get; set; } = -1;
    /// <summary>How the siege got in, for the message when it turns into an assault.</summary>
    public Breach Breach { get; set; }

    // ---- found again each think (not saved) ----
    internal CampaignInstance? Instance { get; set; }
    /// <summary>The player clan owning the target base (-1: unknown until looked up from <see cref="TargetTown"/> or <see cref="Instance"/>).</summary>
    internal int TargetFaction { get; set; } = -1;
    internal Vector2 BaseCentre { get; set; }
    internal float BaseRadius { get; set; }
    internal Vector2 Parley { get; set; }
    internal Vector2? Shelter { get; set; }
    internal WayIn Way { get; set; }
    internal string Weather { get; set; } = "bad weather";
    internal string Status { get; set; } = "";
    /// <summary>The herald's nearest approach to the parley spot so far, and the tick it got there (its stall test).</summary>
    /// <summary>The gate building the siege's breach team works on (to tell afterwards whether its door was broken).</summary>
    internal string? GateBuilding { get; set; }

    /// <summary>
    /// Forgets the plan made for one base (gathering spot, shelter, herald approach, breach), so the next look makes it again for the base the raid is
    /// sent against now.
    /// </summary>
    internal void ForgetPlan()
    {
        HasMuster = false;
        Shelter = null;
        HasWeatherSpot = false;
        DefendersDownSince = -1;
        EmptySince = -1;
        Breach = Breach.None;
        GateBuilding = null;
        Way = WayIn.Unknown;
    }

    internal bool Ended => Stage is Stage.Withdraw or Stage.Overrun or Stage.Released;
    internal bool Holds => Stage is Stage.WeatherWait or Stage.Muster or Stage.Herald or Stage.Siege;
    internal bool Fighting => Stage is Stage.Assault or Stage.Siege or Stage.Overrun;
}
