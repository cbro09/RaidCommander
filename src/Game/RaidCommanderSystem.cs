using Meitou.Data.Gameplay;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;
using RaidCommander.Brain;
using RaidCommander.Patches;

namespace RaidCommander.Game;

/// <summary>
/// The commanders of the raids against the player's bases. Serial, at the end of the tick: every 20 ticks a think (find the raids, look, decide, act),
/// every tick the hold goals and the herald, every 10 ticks the siege upkeep and the protection list. Remembers who the player attacked (a hit observer)
/// for the one-shot-wakes rule. Saved and hashed.
/// </summary>
public sealed class RaidCommanderSystem(PopulationSystem pop, LockSystem? locks, PopulationData data) : ITickSystem, IModSaveData, IStateHashed, ICombatHitObserver
{
    internal static RaidCommanderSystem? Current;

    /// <summary>A new world (new game or load): the order memory of the world before goes.</summary>
    readonly bool reset = ResetSteering();

    static bool ResetSteering()
    {
        Steering.Reset();
        return true;
    }

    const int ThinkTicks = 20, UpkeepTicks = 10;
    readonly SortedDictionary<(int Faction, int Id), Commander> commanders = [];
    readonly SortedSet<(int Faction, int Id)> hit = [];
    readonly WallBreach walls = new();
    /// <summary>The newest look per raid, for the steps between thinks (positions move little in 20 ticks).</summary>
    readonly Dictionary<(int, int), Look> lastLooks = [];
    List<Commander>? loadedFromSave;
    Options options = new();

    /// <summary>The F10 lines (window thread reads them).</summary>
    internal volatile string[] Status = [];

    /// <summary>The raids the game itself ended as won (<see cref="VictoryWatch"/>), until the next think reads them.</summary>
    readonly SortedSet<(int Faction, int Id)> victories = [];

    internal void NoteVictory(CampaignInstance inst)
    {
        if (inst.Target.PlayerTown > 0) victories.Add((inst.Faction, inst.Id));
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        options = Options.Current;
        // Right after a load: the saved commanders join and the no-death list is made again before the body step can let anyone die (their bases
        // are known from the saved target; the first think finds the rest).
        if (loadedFromSave is not null && !broken)
        {
            AdoptSaved();
            foreach (var c in commanders.Values)
                if (c.TargetTown > 0 && world.Buildings.FindTown(c.TargetTown) is { } town)
                {
                    if (c.BaseRadius <= 0) (c.BaseCentre, c.BaseRadius) = (new System.Numerics.Vector2(town.Position.X, town.Position.Z), town.Radius);
                    c.TargetFaction = town.Owner;
                }
            Protection.Refresh(world, commanders.Values, options);
        }
        foreach (var c in commands)
            if (c is TestRaidCommand t) TestRaid.Run(world, pop, data, t);
    }

    /// <summary>A landed hit by one of the raided clan's characters on someone of a raid: noted for the next think (own state only).</summary>
    public void HitResolved(World world, in CombatHit h)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(h.Attacker, out int a) || table.Cold(a) is not { IsPlayer: true } attacker) return;
        if (!table.TryResolveNext(h.Victim, out int v) || table.Cold(v) is not { SquadId: >= 0 } victim) return;
        if (world.Squads.Find(victim.SquadId) is { PlatoonId: >= 0 } squad && world.Platoons.Find(squad.PlatoonId)?.Campaign is { Phase: 0 } inst
            && inst.Target.PlayerTown > 0 && ClanOwnership.BelongsToClan(world, attacker, ClanOwnership.TargetFaction(world, inst)))
            hit.Add((inst.Faction, inst.Id));
    }

    /// <summary>Set when the system's own step threw outside any one raid: it then stands down for this world (logged once).</summary>
    bool broken;

    public void SlowWorld(World world)
    {
        // The game calls each system's step unguarded: a throw here would end its tick and the session. A fault in one raid hands that raid back to
        // the game (Fault); one outside the raids stands the whole commander down for this world. Either is logged once.
        if (broken) return;
        try
        {
            if (world.Tick % ThinkTicks == 0) Think(world);
            foreach (var cmd in commanders.Values)
            {
                if (cmd.Instance is not { } inst || cmd.Reason == EndReason.Fault) continue;
                try
                {
                    Actuator.Hold(world, inst, cmd);
                }
                catch (Exception e) { Fault(world, cmd, "holding", e); }
            }
            if (world.Tick % UpkeepTicks == 0) Upkeep(world);
        }
        catch (Exception e)
        {
            broken = true;
            Protection.Clear();
            CaptivePatch.Publish(null);
            RaidCommanderMod.LogError($"the raid commander failed ({e.GetType().Name}: {e.Message}) and stands down for this world; raids go on as in the base game. {Where(e)}");
        }
    }

    /// <summary>A raid whose commanding threw: logged, handed back to the game (its clock is no longer held, so the game's own rules end it).</summary>
    void Fault(World world, Commander cmd, string doing, Exception e)
    {
        if (cmd.Reason != EndReason.Fault)
            RaidCommanderMod.LogError($"{doing} the raid {cmd.CampaignId} ({cmd.Faction}:{cmd.InstanceId}) failed ({e.GetType().Name}: {e.Message}); it is handed back to the game. {Where(e)}");
        cmd.Stage = Stage.Released;
        cmd.Reason = EndReason.Fault;
        cmd.StageSince = world.GameHours;
        if (cmd.ReleasedAt < 0) cmd.ReleasedAt = world.GameHours;
        cmd.Status = $"{cmd.CampaignId}: Released (Fault: {e.GetType().Name})";
    }

    /// <summary>The first frame of the stack, for the log.</summary>
    static string Where(Exception e) => e.StackTrace?.Split('\n').FirstOrDefault()?.Trim() ?? "";

    /// <summary>Whether a raid is under command now (the clock patch asks).</summary>
    internal bool Commands(CampaignInstance inst) => commanders.TryGetValue((inst.Faction, inst.Id), out var cmd) && !cmd.Ended;

    void Think(World world)
    {
        AdoptSaved();
        var live = new HashSet<(int, int)>();
        foreach (var m in pop.Wars)
            foreach (var inst in m.Actives)
            {
                if (inst.Target.PlayerTown <= 0) continue;
                int targetFaction = ClanOwnership.TargetFaction(world, inst);
                var key = (inst.Faction, inst.Id);
                bool known = commanders.TryGetValue(key, out var cmd);
                if (!ClanOwnership.IsValidTargetClan(world, targetFaction, requireActive: !known)) continue;
                if (pop.CampaignOf(inst.CampaignId) is not { IsHostile: true, Key: CampaignKey.AssaultTown } c) continue;
                // A raid handed back because its base was gone, and since sent on by the game to another base of a player clan, is taken up again.
                bool resent = known && cmd!.Reason == EndReason.TargetLost && cmd.Stage == Stage.Released && inst.Target.PlayerTown != cmd.TargetTown
                    && world.Buildings.FindTown(inst.Target.PlayerTown) is not null;
                if (!known || resent)
                {
                    if (inst.Phase == 2 || !options.Enabled) continue;
                    if (resent && !ClanOwnership.IsValidTargetClan(world, targetFaction, requireActive: true)) continue;
                    double now = world.GameHours;
                    cmd = new Commander { Faction = inst.Faction, InstanceId = inst.Id, CampaignId = inst.CampaignId, StageSince = now, CommandStart = -1,
                        Stage = inst.Phase == 1 && !resent ? Stage.Assess : Stage.March, TargetTown = inst.Target.PlayerTown, TargetFaction = targetFaction };
                    commanders[key] = cmd;
                    lastLooks.Remove(key);
                    if (resent) RaidCommanderMod.Log($"{c.DisplayName}: sent on to a base again; commanded from March");
                }
                live.Add(key);
                cmd!.Instance = inst;
                cmd.TargetFaction = targetFaction;
                if (hit.Contains(key)) cmd.Woken = true;
                if (cmd.Reason == EndReason.Fault) continue;
                try { Step(world, inst, c, cmd); }
                catch (Exception e) { Fault(world, cmd, "commanding", e); }
            }
        foreach (var gone in commanders.Keys.Where(k => !live.Contains(k)).ToList())
        {
            commanders.Remove(gone);
            lastLooks.Remove(gone);
        }
        hit.Clear();
        victories.Clear();
        Status = commanders.Values.Select(c => c.Status).Where(s => s.Length > 0).ToArray();
        CaptivePatch.Publish(options.Outcome == RaidOutcome.Vanilla ? null
            : commanders.Values.Where(c => c.Won && c.Instance is { Phase: 2 }).Select(c => c.Instance!).ToHashSet());
    }

    void Step(World world, CampaignInstance inst, CampaignData c, Commander cmd)
    {
        var key = (inst.Faction, inst.Id);
        // The game sends a raid on to another base when nobody of the raided clan is left in this one (its redirect): plan again for the new one.
        if (!cmd.Ended && cmd.TargetTown != inst.Target.PlayerTown)
        {
            if (cmd.TargetTown > 0) Replan(world, inst, c, cmd, key);
            cmd.TargetTown = inst.Target.PlayerTown;
            cmd.TargetFaction = ClanOwnership.TargetFaction(world, inst);
        }
        if (Reader.Read(world, pop, locks, inst, c, cmd, options) is not { } look)
        {
            // The base no longer exists: nothing to command. Holding the raid at its gathering spot would keep it there for good (with no look the
            // brain never runs, not even its longest-raid limit); the game sends it on to another base or lets it end.
            if (!cmd.Ended) Lost(world, c, cmd, key);
            return;
        }
        // The game ended the assault itself with nobody standing in the base (its own early win): that is a win too.
        if (inst.Phase == 2 && victories.Contains(key) && cmd.Stage is Stage.Assault or Stage.Siege && cmd.DefendersDownSince >= 0) cmd.Won = true;
        var d = RaidCommander.Brain.Brain.Next(look.View, cmd.Stage, cmd.StageSince, options);
        if (d.Next != cmd.Stage) Actuator.Change(world, pop, look, inst, c.DisplayName, cmd, d, options);
        else Actuator.KeepSheltered(world, look, cmd, options);
        if (cmd.Stage == Stage.Siege && look.GateBuilding is { } gate) cmd.GateBuilding = gate;
        cmd.Woken = false;
        var v = look.View;
        int morale = 100 - (int)MathF.Round(Morale.LossShare(v.MenStart, v.MenUp, v.LeaderDown) * 100);
        cmd.Status = $"{ClanOwnership.ClanPrefix(world, cmd)}{c.DisplayName} -> {look.Town}: {cmd.Stage}{(cmd.Reason != EndReason.None ? $" ({cmd.Reason})" : "")}{Clock(cmd, v.Now, options)}, "
            + $"{v.MenUp}/{v.MenStart} standing, morale {morale}%, way in {cmd.Way}{(v.RaidersInside > 0 ? $" ({v.RaidersInside} inside)" : "")}, "
            + $"weather {(v.BadWeatherHere || v.BadWeatherAhead ? cmd.Weather : "fine")}, defenders {v.DefendersUp}";
        lastLooks[key] = look;
    }

    /// <summary>
    /// The F10 clock: game hours in the stage against the stage's own limit (weather wait, gathering, herald, siege), and the raid's against the
    /// longest-raid limit. Empty once the raid is no longer commanded.
    /// </summary>
    internal static string Clock(Commander cmd, double now, Options o)
    {
        if (cmd.Ended) return "";
        double limit = cmd.Stage switch
        {
            Stage.WeatherWait => o.MaxWeatherWaitHours,
            Stage.Muster => o.MusterHours,
            Stage.Herald => RaidCommander.Brain.Brain.HeraldPatience,
            Stage.Siege => o.SiegeHours,
            _ => 0,
        };
        string stage = limit > 0 ? $" {now - cmd.StageSince:0.0}/{limit:0.##} h" : "";
        string raid = cmd.CommandStart >= 0 ? $" (raid {now - cmd.CommandStart:0.0}/{o.MaxRaidHours:0.##} h)" : "";
        return stage + raid;
    }

    /// <summary>The raid is now sent against another base: forget the plan made for the old one and march on the new one.</summary>
    void Replan(World world, CampaignInstance inst, CampaignData c, Commander cmd, (int, int) key)
    {
        if (cmd.Stage == Stage.Siege && lastLooks.TryGetValue(key, out var old)) Actuator.StopBreach(world, old);
        var was = cmd.Stage;
        cmd.ForgetPlan();
        cmd.Stage = Stage.March;
        cmd.StageSince = world.GameHours;
        lastLooks.Remove(key);
        RaidCommanderMod.Log($"{c.DisplayName}: sent on from {TownName(world, cmd.TargetTown)} to {TownName(world, inst.Target.PlayerTown)}: {was} -> March, plans again");
    }

    /// <summary>The raid's base is gone: handed back to the game.</summary>
    void Lost(World world, CampaignData c, Commander cmd, (int, int) key)
    {
        if (cmd.Stage == Stage.Siege && lastLooks.TryGetValue(key, out var old)) Actuator.StopBreach(world, old);
        var was = cmd.Stage;
        cmd.Stage = Stage.Released;
        cmd.Reason = EndReason.TargetLost;
        cmd.StageSince = cmd.ReleasedAt = world.GameHours;
        cmd.Status = $"{ClanOwnership.ClanPrefix(world, cmd)}{c.DisplayName} -> {TownName(world, cmd.TargetTown)}: Released (TargetLost)";
        lastLooks.Remove(key);
        RaidCommanderMod.Log($"{c.DisplayName}: its target base {TownName(world, cmd.TargetTown)} is gone: {was} -> Released, TargetLost");
    }

    static string TownName(World world, int number) => world.Buildings.FindTown(number)?.Name ?? $"base {number}";

    void Upkeep(World world)
    {
        foreach (var (key, cmd) in commanders)
        {
            if (cmd.Instance is null || cmd.Stage != Stage.Siege || !lastLooks.TryGetValue(key, out var look)) continue;
            try
            {
                bool wall = cmd.Way == WayIn.Wall && locks is not null;
                if (cmd.Way == WayIn.Gate) Actuator.BreachGate(world, look, options);
                else if (wall && cmd.Breach != Breach.Wall && walls.Step(world, locks!, look, options, cmd.TargetTown)) cmd.Breach = Breach.Wall;   // one wall down is a way in
                Actuator.PullBack(world, look, cmd, wall ? walls.Team : null);
            }
            catch (Exception e)
            {
                Actuator.StopBreach(world, look);
                Fault(world, cmd, "the siege of", e);
            }
        }
        if (commanders.Values.All(c => c.Stage != Stage.Siege)) walls.Clear();
        Protection.Refresh(world, commanders.Values, options);
    }

    // ---- save ----

    public void Write(Stream stream) => SaveFile.Write(stream, commanders.Values.ToList(), f => f >= 0 && f < data.Factions.Count ? data.Factions[f].Id : "");

    public void Read(Stream stream)
    {
        Protection.Clear();   // the list of the world before this load matches nobody here
        var index = new Dictionary<string, int>();
        for (int f = 0; f < data.Factions.Count; f++) index.TryAdd(data.Factions[f].Id, f);
        loadedFromSave = SaveFile.Read(stream, id => index.GetValueOrDefault(id, -1));
    }

    /// <summary>The saved commanders join at the first think (the war managers are made then).</summary>
    void AdoptSaved()
    {
        if (loadedFromSave is null) return;
        foreach (var c in loadedFromSave) commanders.TryAdd((c.Faction, c.InstanceId), c);
        loadedFromSave = null;
    }

    // ---- hash ----

    public void Hash(ref StateHasher h)
    {
        if (commanders.Count == 0 && hit.Count == 0) return;
        h.Add(commanders.Count);
        foreach (var ((f, id), c) in commanders)
        {
            h.Add(f); h.Add(id); h.Add((int)c.Stage); h.Add(c.StageSince); h.Add(c.MenStart); h.Add(c.Woken); h.Add(c.Won); h.Add(c.Muster);
            h.Add(c.TargetTown); h.Add(c.ReleasedAt); h.Add(c.HasWeatherSpot); h.Add(c.WeatherSpot); h.Add(c.EmptySince);
        }
        h.Add(hit.Count);
        h.Add(victories.Count);
    }
}
