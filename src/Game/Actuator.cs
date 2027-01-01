using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Locks;
using RaidCommander.Brain;

namespace RaidCommander.Game;

/// <summary>Carries the brain's decisions out through the game's own levers. Serial steps only.</summary>
static class Actuator
{
    /// <summary>The wander radius of a holding squad (the game's assault mill is half the base's radius, which would walk them up to the walls).</summary>
    const float HoldRadius = 150;

    /// <summary>A stage change: the act, the message, the bookkeeping.</summary>
    internal static void Change(World world, PopulationSystem pop, Look look, CampaignInstance inst, string army, Commander cmd, Decision d, Options o)
    {
        var from = cmd.Stage;
        double inStage = world.GameHours - cmd.StageSince;
        if (from == Stage.Siege && d.Next != Stage.Siege)
        {
            // How it got in: the breach team's gate door broken (by them or anyone), else the wall team's blow that felled a wall (set in upkeep).
            if (cmd.GateBuilding is { } building && MainDoor(world, building) is { DoorBroken: true }) cmd.Breach = Breach.Gate;
            StopBreach(world, look);
        }
        var v = look.View;
        var targetClan = ClanOwnership.TargetClan(world, inst);
        if (cmd.Woken && from is Stage.March or Stage.WeatherWait or Stage.Muster or Stage.Herald && d.Next is Stage.Assault or Stage.Siege && o.Messages)
            ClanOwnership.PostToClan(world, targetClan, Words.Woken(army));
        else if (o.Messages && Words.OnChange(from, d, army, look.Town, cmd.Weather, cmd.Way, o.Outcome != RaidOutcome.Vanilla, cmd.Breach,
                     weatherCleared: o.Weather != WeatherCaution.Ignore) is { } line)
            ClanOwnership.PostToClan(world, targetClan, line);

        cmd.Stage = d.Next;
        cmd.StageSince = world.GameHours;
        if (d.Reason != EndReason.None) cmd.Reason = d.Reason;
        if (d.Next == Stage.WeatherWait)
        {
            // Wait until the spot it halted at is clear: where the leader stood when the storm is there, else the gathering spot it is about.
            cmd.WeatherSpot = v.BadWeatherHere || !cmd.HasMuster ? look.LeaderAt : cmd.Muster;
            cmd.HasWeatherSpot = true;
            cmd.Shelter = FindShelter(world, look, cmd, o);
        }
        else cmd.HasWeatherSpot = false;
        if (d.Next == Stage.Siege) (cmd.Breach, cmd.GateBuilding) = (Breach.None, null);
        if (cmd.Ended) cmd.ReleasedAt = world.GameHours;

        switch (d.Act)
        {
            case RaidAct.StartAssault: StartAssault(world, pop, inst, look, pop.CampaignOf(inst.CampaignId)?.HasPt2 ?? true); break;
            case RaidAct.Victory: cmd.Won = true; Hooks.Victory(pop, world, inst); break;
            case RaidAct.Defeat: Hooks.Defeat(pop, world, inst); break;
            case RaidAct.DefeatAndRout: Hooks.Defeat(pop, world, inst); Rout(world, look); break;
        }
        // The numbers the change was decided on, for "check the log".
        RaidCommanderMod.Log($"{army} -> {look.Town}: {from} -> {d.Next}{(d.Act != RaidAct.None ? $" ({d.Act})" : "")}{(d.Reason != EndReason.None ? $", {d.Reason}" : "")}"
            + $" after {inStage:0.00} h; {v.MenUp}/{v.MenStart} standing{(v.LeaderDown ? ", leader down" : "")}, defenders {v.DefendersUp}, way in {cmd.Way}"
            + $"{(v.RaidersInside > 0 ? $" ({v.RaidersInside} already inside)" : "")}, phase {inst.Phase}");
    }

    /// <summary>
    /// While waiting out weather: when the storm reaches the shelter too, a new one is found further out (else the raid would stand in it until its
    /// longest wait ran out).
    /// </summary>
    internal static void KeepSheltered(World world, Look look, Commander cmd, Options o)
    {
        if (cmd.Stage != Stage.WeatherWait || look.Up.Count == 0) return;
        var army = look.Up.Select(s => world.Characters.Cold(s)!).ToList();
        // No shelter: a save loaded mid-wait (the shelter is found again, not saved), else the wait would hold them at the gathering spot.
        if (cmd.Shelter is { } shelter && !Exposure.Bad(world, shelter, army, o.Weather, out _)) return;
        var from = look.LeaderSlot >= 0 ? look.LeaderAt : cmd.Muster;
        if (Geometry.Shelter(from, cmd.Outward, q => !Exposure.Bad(world, q, army, o.Weather, out _), q => world.Walkability.IsWalkable(q.X, q.Y)) is not { } next)
            return;   // nowhere safe within reach: stay put (and say nothing every look)
        if (cmd.Shelter is { } old && Vector2.Distance(next, old) <= 1) return;
        cmd.Shelter = next;
        RaidCommanderMod.Log($"{look.Town}: the raid shelters from the {cmd.Weather} at {next}");
    }

    /// <summary>The game's assault phase: through the dialogue's own switch (needs a loaded member), else set directly as that switch does.</summary>
    static void StartAssault(World world, PopulationSystem pop, CampaignInstance inst, Look look, bool hasPt2)
    {
        if (inst.Phase != 0) return;
        if (look.LeaderSlot >= 0 && pop.SetCampaignPhase(world, world.Characters.IdOf(look.LeaderSlot), assault: true)) return;
        inst.Phase = hasPt2 ? 1 : 2;   // as SetCampaignPhase: a raid with no assault package goes straight home
        inst.PhaseStart = world.GameHours;
        inst.FightStart = -1;
    }

    /// <summary>Everyone standing runs from the enemies they see, until none is in sight (the flee system's squad rule).</summary>
    static void Rout(World world, Look look)
    {
        foreach (int s in look.Up)
            if (world.Characters.Next[s].Alive && world.Characters.Cold(s)?.Ai is { } mind) mind.FleeRequest = FleeAsk.Enemies;
    }

    /// <summary>Where to wait out the weather: the first safe spot out from the leader (or the gathering spot), else where they stand.</summary>
    static Vector2? FindShelter(World world, Look look, Commander cmd, Options o)
    {
        var army = look.Up.Select(s => world.Characters.Cold(s)!).ToList();
        var from = look.LeaderSlot >= 0 ? new Vector2(world.Characters.Next[look.LeaderSlot].Position.X, world.Characters.Next[look.LeaderSlot].Position.Z) : cmd.Muster;
        return Geometry.Shelter(from, cmd.Outward, q => !Exposure.Bad(world, q, army, o.Weather, out _), q => world.Walkability.IsWalkable(q.X, q.Y)) ?? from;
    }

    /// <summary>
    /// Every tick, for a holding raid: each platoon's goal is its slot round the hold point (the leader platoon slot 0), and holding squads wander
    /// within <see cref="HoldRadius"/>. The game's next loaded step walks them there (the population sets the goals on check ticks, before this system runs).
    /// </summary>
    internal static void Hold(World world, CampaignInstance inst, Commander cmd)
    {
        if (!cmd.Holds || !cmd.HasMuster) return;
        var point = cmd.Stage switch
        {
            Stage.WeatherWait => cmd.Shelter ?? cmd.Muster,
            _ => cmd.Muster,
        };
        int index = 0;
        foreach (int id in inst.Platoons)
        {
            if (world.Platoons.Find(id) is not { } p) continue;
            bool leads = id == inst.Leader;
            var goal = cmd.Stage == Stage.Herald && leads ? cmd.Parley : Geometry.Slot(point, cmd.Outward, leads ? 0 : ++index);
            p.CampaignGoal = goal;
            if (p.State != PlatoonState.Loaded || world.Squads.Find(p.SquadId) is not { } squad) continue;
            squad.HomeRadius = Math.Min(squad.HomeRadius, HoldRadius);
            Redirect(world, squad, goal);
        }
    }

    const float RedirectSlack = 100;

    /// <summary>Redirects the leader without interrupting combat, carrying or looting. The leader's own goal handles the announcement.</summary>
    static void Redirect(World world, Squad squad, Vector2 goal)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(squad.Leader, out int s) || !table.Next[s].Alive || table.Cold(s) is not { } c || c.Medical is { Incapacitated: true } || c.Fleeing) return;
        ref var n = ref table.Next[s];
        byte task = n.Task;
        if (task is (byte)CharacterTask.Attack or (byte)CharacterTask.PickUp or (byte)CharacterTask.PutDown or (byte)CharacterTask.Loot || c.InCombat || !c.Carrying.IsNone) return;
        var at = new Vector2(n.Position.X, n.Position.Z);
        bool elsewhere = task == (byte)CharacterTask.GoTo ? Vector2.Distance(n.Goal, goal) > RedirectSlack : Vector2.Distance(at, goal) > HoldRadius;
        if (elsewhere) Steering.Order(world, s, goal);
    }

    /// <summary>A gate basher counts as at the gate within this of the leaf (the game's <c>GatePlan.AtGate</c> for one standing still: 2 x its 45 reach).</summary>
    const float AtGateReach = 90;

    /// <summary>
    /// Gate breach: up to the team size, people who stand, are not carrying, not squad leaders, not fighting and not already bashing, take the gate's main
    /// door as their errand (the game's own <c>LockSystem.BashForErrand</c>: the lock system swings until the door breaks) and walk to the game's stand spot
    /// 12 out from the leaf on their side, as the ransackers' errand starts with a walk. A team member that something else stopped or turned away (neither
    /// at the gate, walking nor fighting) is sent back each upkeep.
    /// </summary>
    internal static void BreachGate(World world, Look look, Options o)
    {
        if (look.GateBuilding is not { } building || MainDoor(world, building) is not { } door || world.Fixtures.DoorSpotOf(door) is not { } spot) return;
        var table = world.Characters;
        int team = 0;
        foreach (int s in look.Up)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { Bashing: { } id } c || id != door.Id) continue;
            team++;
            byte task = table.Next[s].Task;
            if (task is (byte)CharacterTask.GoTo or (byte)CharacterTask.Attack || AtGate(table.Next[s].Position, spot)) continue;
            WalkToGate(world, s, spot);
        }
        foreach (int s in look.Up)
        {
            if (team >= o.BreachTeam) break;
            if (look.SquadLeaders.Contains(s) || !table.Next[s].Alive || table.Cold(s) is not { } c || c.Bashing is not null || !c.Carrying.IsNone || c.InCombat) continue;
            c.Bashing = door.Id;
            c.BashErrand = true;
            c.BashTime = 0;
            if (!AtGate(table.Next[s].Position, spot)) WalkToGate(world, s, spot);
            team++;
        }
    }

    static bool AtGate(Vector3 at, DoorSpot spot) => Vector2.Distance(new Vector2(at.X, at.Z), new Vector2(spot.Centre.X, spot.Centre.Z)) < AtGateReach;

    /// <summary>A walk to the game's gate stand spot (<c>LockSystem.GateStandSpot</c>): <c>BashStandOff</c> out from the leaf, on the walker's side.</summary>
    static void WalkToGate(World world, int s, DoorSpot spot)
    {
        var n = new Vector2(spot.Normal.X, spot.Normal.Z);
        n = n.LengthSquared() < 1e-6f ? Vector2.UnitY : Vector2.Normalize(n);
        var centre = new Vector2(spot.Centre.X, spot.Centre.Z);
        var me = new Vector2(world.Characters.Next[s].Position.X, world.Characters.Next[s].Position.Z);
        if (Vector2.Dot(me - centre, n) < 0) n = -n;
        Steering.Order(world, s, centre + n * LockSystem.BashStandOff);
    }

    /// <summary>Ends the raid's gate errands (a withdrawing raid stops bashing).</summary>
    internal static void StopBreach(World world, Look look)
    {
        foreach (int s in look.Up)
            if (world.Characters.Cold(s) is { BashErrand: true } c)
            {
                c.Bashing = null;
                c.BashErrand = false;
                c.BashTime = 0;
            }
    }

    /// <summary>A gate's main door: its door fixture of the lowest door index (the game's own pick, <c>LockSystem.MainGateDoor</c>, without the leaf test).</summary>
    internal static Fixture? MainDoor(World world, string building)
    {
        Fixture? main = null;
        foreach (var f in world.Fixtures.OfBuilding(building))
            if (f.Kind == FixtureKind.Door && (main is null || f.DoorIndex < main.DoorIndex)) main = f;
        return main;
    }

    /// <summary>
    /// Siege: a raider who found no path to its target (the game then ignores that target for 20 s and the raider stands) walks back to its slot by
    /// the gathering spot instead of standing under the walls. The breach teams stay: gate bashers (<c>Bashing</c>) and the wall team (<paramref name="wallTeam"/>).
    /// </summary>
    internal static void PullBack(World world, Look look, Commander cmd, IReadOnlySet<int>? wallTeam = null)
    {
        var table = world.Characters;
        int index = 0;
        foreach (int s in look.Up)
        {
            index++;
            if (look.SquadLeaders.Contains(s) || wallTeam?.Contains(s) == true || !table.Next[s].Alive || table.Cold(s) is not { } c || c.Bashing is not null
                || table.Next[s].Task == (byte)CharacterTask.GoTo || !RecentlyStuck(world, c)) continue;
            Steering.Order(world, s, Geometry.Slot(cmd.Muster, cmd.Outward, 1 + index % 25));
        }
    }

    static bool RecentlyStuck(World world, CharacterCold c) => c.Ignored is { Count: > 0 } list && list.Exists(e => e.Key.Name is null && e.Until > world.Tick);
}
