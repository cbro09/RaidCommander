using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using RaidCommander.Brain;

namespace RaidCommander.Game;

/// <summary>One look at a raid: the brain's view plus what the actuator needs (who stands, where the leader is, which gate).</summary>
sealed class Look
{
    public required RaidView View { get; init; }
    public required string Town { get; init; }
    public required float BaseY { get; init; }
    /// <summary>Slots of the raid's people who stand, loaded squads only, in platoon order.</summary>
    public required List<int> Up { get; init; }
    /// <summary>The leader squad's leader (-1: none loaded).</summary>
    public int LeaderSlot { get; init; } = -1;
    /// <summary>Every loaded squad's leader: the game walks squad leaders to their goal every 4 s, so they are never on the breach team.</summary>
    public required HashSet<int> SquadLeaders { get; init; }
    /// <summary>The gate building on the way in when <see cref="WayIn.Gate"/>.</summary>
    public string? GateBuilding { get; init; }
    /// <summary>Where the leader stands (XZ); the gathering spot when no leader is loaded.</summary>
    public Vector2 LeaderAt { get; init; }
}

/// <summary>Builds a <see cref="Look"/> from the world, serial. Measures only: no decisions here.</summary>
static class Reader
{
    /// <summary>Squads within this of the gathering spot count as gathered (150 m).</summary>
    const float GatherRadius = 1500;
    /// <summary>The standing defenders the way in is measured to, at most (their region codes; a base rarely has more than a few).</summary>
    const int MaxDefenderLooks = 16;

    internal static Look? Read(World world, PopulationSystem pop, LockSystem? locks, CampaignInstance inst, CampaignData c, Commander cmd, Options o)
    {
        if (inst.Target.PlayerTown <= 0 || world.Buildings.FindTown(inst.Target.PlayerTown) is not { } town) return null;
        var table = world.Characters;
        var centre = new Vector2(town.Position.X, town.Position.Z);
        float radius = town.Radius;
        cmd.BaseCentre = centre;
        cmd.BaseRadius = radius;

        // The raid's people. A platoon not in the world yet (still on its way, out of sight) is a straggler the gathering waits for.
        var up = new List<int>();
        var army = new List<CharacterCold>();
        int counted = 0, leaderSlot = -1;
        bool loaded = false, leaderDown = false, stragglers = false, fighting = false;
        Vector2 leaderAt = default;
        var platoonsAt = new List<Vector2>();
        var squadLeaders = new HashSet<int>();
        foreach (int id in inst.Platoons)
        {
            if (world.Platoons.Find(id) is not { } p) continue;
            if (p.State != PlatoonState.Loaded)
            {
                if (!p.Dead) stragglers = true;
                continue;
            }
            if (world.Squads.Find(p.SquadId) is not { } squad) continue;
            bool anyUp = false;
            counted += squad.Members.Count;
            foreach (var m in squad.Members)
            {
                if (!table.TryResolveNext(m, out int s) || table.Cold(s) is not { } mc || !table.Next[s].Alive) continue;
                if (!mc.CarriedBy.IsNone || mc.IsImprisoned || mc.Medical is { Incapacitated: true }) continue;
                up.Add(s);
                army.Add(mc);
                anyUp = true;
                if (mc.InCombat) fighting = true;
            }
            if (anyUp) platoonsAt.Add(p.Position);
            if (table.TryResolveNext(squad.Leader, out int sl)) squadLeaders.Add(sl);
            if (id != inst.Leader) continue;
            loaded = true;
            if (table.TryResolveNext(squad.Leader, out int ls))
            {
                leaderSlot = ls;
                leaderAt = new Vector2(table.Next[ls].Position.X, table.Next[ls].Position.Z);
                leaderDown = !table.Next[ls].Alive || table.Cold(ls)?.Medical is { Incapacitated: true };
            }
            else leaderAt = p.Position;
        }
        cmd.MenStart = Math.Max(cmd.MenStart, counted);
        double now = world.GameHours;
        if (loaded && cmd.CommandStart < 0) cmd.CommandStart = now;

        // The spots: where they gather, where the herald talks.
        if (loaded && !cmd.HasMuster)
        {
            cmd.Outward = Geometry.Outward(centre, leaderAt);
            cmd.Muster = Geometry.MusterPoint(centre, radius, cmd.Outward, (float)o.MusterDistance, q => world.Walkability.IsWalkable(q.X, q.Y));
            cmd.HasMuster = true;
        }
        cmd.Parley = Geometry.Parley(centre, radius, cmd.HasMuster ? cmd.Outward : Vector2.UnitX);

        // Weather here and at the gathering spot. While the raid waits out weather, "here" is the spot where it halted: the leader stands at its shelter,
        // outside the storm, and measuring there would send the raid straight back into the same storm (then halt it again, message and all).
        WeatherAffecting kindHere = WeatherAffecting.None, kindAhead = WeatherAffecting.None;
        bool badHere = false, badAhead = false;
        if (loaded)
        {
            var hereAt = cmd.Stage == Stage.WeatherWait && cmd.HasWeatherSpot ? cmd.WeatherSpot : leaderAt;
            badHere = Exposure.Bad(world, hereAt, army, o.Weather, out kindHere);
        }
        if (loaded && cmd.HasMuster) badAhead = Exposure.Bad(world, cmd.Muster, army, o.Weather, out kindAhead);
        var kind = badHere ? kindHere : badAhead ? kindAhead : WeatherAffecting.None;
        if (kind != WeatherAffecting.None) cmd.Weather = Words.Weather(kind);

        // Defenders: the raided clan's characters inside the base, and where the standing ones are (the way in is measured to them).
        int targetFaction = town.Owner >= 0 ? town.Owner : inst.Enemy;
        cmd.TargetFaction = targetFaction;
        var targetClan = world.Players.Of(targetFaction);
        int defendersUp = 0, defendersDown = 0;
        var standing = new List<Vector3>();
        for (int i = 0; i < table.HighWater; i++)
        {
            if (!table.Next[i].Alive || table.Cold(i) is not { IsPlayer: true } pc) continue;
            if (!ClanOwnership.BelongsToClan(pc, targetClan, targetFaction)) continue;
            var at = table.Next[i].Position;
            if (Vector2.DistanceSquared(new Vector2(at.X, at.Z), centre) > radius * radius) continue;
            if (pc.Medical is { Incapacitated: true } || !pc.CarriedBy.IsNone || pc.IsImprisoned) { defendersDown++; continue; }
            defendersUp++;
            if (standing.Count < MaxDefenderLooks) standing.Add(at);
        }
        // Overrun = someone of yours lies in the base and nobody stands there. An empty base (everyone sallied out) is not a win.
        bool beaten = defendersUp == 0 && defendersDown > 0;
        cmd.DefendersDownSince = !beaten ? -1 : cmd.DefendersDownSince >= 0 ? cmd.DefendersDownSince : now;
        // An assault standing in a base nobody of yours is in, with no raider fighting anyone: the empty-base clock (the brain hands the raid back after it).
        bool empty = cmd.Stage == Stage.Assault && defendersUp == 0 && defendersDown == 0 && !fighting;
        cmd.EmptySince = !empty ? -1 : cmd.EmptySince >= 0 ? cmd.EmptySince : now;

        // The way in, from the gathering spot to the defenders (or the base centre when none stands): the most open route to any of them, so one
        // defender standing where the navmesh can't be read (a roof, a tower) no longer makes the way unknown. The spot is looked up at its own ground
        // height: the gate codes find the navmesh only within 40 units, so the base's height on a slope would read as unknown.
        var way = WayIn.Unknown;
        string? gate = null;
        int inside = 0;
        if (locks is { Regions: { } regions } lk && cmd.HasMuster)
        {
            float musterY = world.Walkability.GroundHeight(cmd.Muster.X, cmd.Muster.Y);
            int from = regions.CodeAt(new Vector3(cmd.Muster.X, musterY, cmd.Muster.Y));
            var targets = new List<int>();
            foreach (var at in standing)
                if (regions.CodeAt(at) is >= 0 and var code && !targets.Contains(code)) targets.Add(code);
            // The centre at its ground height, as the gathering spot: on a slope the town's own height misses the navmesh.
            var centreAt = new Vector3(centre.X, world.Walkability.GroundHeight(centre.X, centre.Y), centre.Y);
            if (targets.Count == 0 && regions.CodeAt(centreAt) is >= 0 and var centreCode) targets.Add(centreCode);

            int best = int.MaxValue;
            string? bestGate = null;
            if (from >= 0)
                foreach (int t in targets)
                {
                    int state = lk.RouteState(world, from, t, cmd.Muster, out var first);
                    // Ties go to a route through a gate, so "locked gate" and "no gate at all" do not swap with the order of the defenders.
                    if (state >= 0 && (state < best || state == best && bestGate is null && first is not null)) (best, bestGate) = (state, first?.Building);
                }
            way = best switch { 0 or 1 or 2 => WayIn.Open, 3 when bestGate is not null => WayIn.Gate, 3 => WayIn.Wall, _ => WayIn.Unknown };
            if (way == WayIn.Gate) gate = bestGate;

            // Shut out: are some of the raid inside already (the gate shut behind them)? A standing raider whose own region has an open route to a
            // defender while the gathering spot's has none. One route search per region, not per raider.
            if (way is WayIn.Gate or WayIn.Wall)
            {
                var reaches = new Dictionary<int, bool>();
                foreach (int s in up)
                {
                    var at = table.Next[s].Position;
                    int code = regions.CodeAt(at);
                    if (code < 0 || code == from) continue;
                    if (!reaches.TryGetValue(code, out bool open))
                    {
                        var near = new Vector2(at.X, at.Z);
                        reaches[code] = open = targets.Exists(t => lk.RouteState(world, code, t, near, out _) is >= 0 and <= 2);
                    }
                    if (open) inside++;
                }
            }
        }
        // A siege keeps its last reading through a look that can't tell (a defender on a wall turret or a tower reads no region): without this the
        // breach team stopped work until the siege ran out of time.
        if (way == WayIn.Unknown && cmd.Stage == Stage.Siege && cmd.Way is WayIn.Gate or WayIn.Wall)
        {
            way = cmd.Way;
            if (way == WayIn.Gate) gate = cmd.GateBuilding;
        }
        cmd.Way = way;

        var view = new RaidView
        {
            Now = now, CommandStart = cmd.CommandStart, Phase = inst.Phase, Loaded = loaded,
            LeaderToBase = loaded ? Vector2.Distance(leaderAt, centre) : float.MaxValue,
            MusterDistance = cmd.HasMuster ? Vector2.Distance(cmd.Muster, centre) : radius * (float)o.MusterDistance,
            AllAtMuster = cmd.HasMuster && !stragglers && platoonsAt.All(q => Vector2.Distance(q, cmd.Muster) <= GatherRadius),
            HasAnnouncement = c.DialogAnnouncement is not null,
            Announced = inst.AnnouncedAt >= 0,
            TalkPending = inst.AnnouncedAt >= 0 && Steering.TalkPending(world, inst.Announcer),
            BadWeatherHere = badHere, BadWeatherAhead = badAhead, Way = way,
            MenStart = cmd.MenStart, MenUp = up.Count, LeaderDown = leaderDown,
            DefendersUp = defendersUp, Woken = cmd.Woken, DefendersDownSince = cmd.DefendersDownSince,
            RaidersInside = inside, EmptyHours = cmd.EmptySince >= 0 ? now - cmd.EmptySince : 0,
        };
        return new Look
        {
            View = view, Town = town.Name, BaseY = town.Position.Y, Up = up, LeaderSlot = leaderSlot, SquadLeaders = squadLeaders, GateBuilding = gate,
            LeaderAt = loaded ? leaderAt : cmd.Muster,
        };
    }
}
