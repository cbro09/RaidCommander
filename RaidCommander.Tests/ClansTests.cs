using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using RaidCommander.Brain;
using RaidCommander.Game;

namespace RaidCommander.Tests;

public class ClansTests
{
    sealed class FlatWalkability : IWalkability
    {
        public float GroundHeight(float x, float z) => 0;
        public float GroundHeight(float x, float z, float nearY) => 0;
        public bool IsWalkable(float x, float z) => true;
        public bool IsWalkable(float x, float z, float nearY) => true;
        public bool IsOnSurface(float x, float z, float nearY) => true;
        public Vector3 SurfacePoint(Vector3 at, float inset) => at;
        public bool TryStand(float x, float z, float nearY, out float y) { y = 0; return true; }
        public bool AwaitsMesh(float x, float z) => false;
        public IReadOnlyList<SurfaceFace> SurfaceFaces(Vector3 centre, float reach) => [];
        public Vector2 Slide(Vector3 from, Vector2 step, float radius) => step;
        public bool LineOfSight(Vector3 from, Vector3 to) => true;
        public bool LineOfSight(Vector3 from, Vector3 to, float beside) => true;
        public string? InteriorNear(Vector3 at, float reach) => null;
        public float TerrainHeight(float x, float z) => 0;
        public float WaterBed(float x, float z, float y) => -10;
        public float? FloorNear(float x, float z, float y, float slack) => 0;
        public float? SeatHeight(float x, float z, float y) => null;
        public void TickStarts(long tick, float tickSeconds) { }
        public PathResult FindPath(Vector3 from, Vector3 to) => PathResult.NotFound;
    }

    sealed record TestWorld(
        World World,
        PlayerFaction Seat0,
        PlayerFaction Clan1,
        PlayerFaction Clan2,
        PlayerTown Town1,
        PlayerTown Town2,
        PopulationData Data,
        PopulationSystem Pop);

    const int Seat0Faction = 0;
    const int Clan1Faction = 200;
    const int Clan2Faction = 201;
    const int RaiderFaction = 1;

    static void SetNonPublic(object target, string name, object? value)
    {
        var type = target.GetType();
        var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field is not null) { field.SetValue(target, value); return; }
        var prop = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop is not null) { prop.SetValue(target, value); return; }
        throw new MissingMemberException(type.FullName, name);
    }

    static T InvokeNonPublic<T>(object target, string name, params object?[] args)
    {
        var types = args.Select(a => a!.GetType()).ToArray();
        var method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic, types)
            ?? throw new MissingMethodException(target.GetType().FullName, name);
        return (T)method.Invoke(target, args)!;
    }

    static void InvokeVoid(object target, string name, params object?[] args)
    {
        var types = args.Select(a => a!.GetType()).ToArray();
        var method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic, types)
            ?? throw new MissingMethodException(target.GetType().FullName, name);
        method.Invoke(target, args);
    }

    static PlayerFaction AddFaction(PlayerRoster roster, int index) =>
        InvokeNonPublic<PlayerFaction>(roster, "AddFaction", index);

    static void AddSeat(PlayerRoster roster, PlayerFaction faction, string playerId, string playerName) =>
        InvokeNonPublic<object>(roster, "AddSeat", faction, playerId, playerName);

    static IReadOnlyList<string> TakeMessages(PlayerFaction faction)
    {
        var msgs = typeof(PlayerFaction).GetProperty("Messages", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(faction)!;
        return (IReadOnlyList<string>)msgs.GetType().GetMethod("Take")!.Invoke(msgs, null)!;
    }

    static TestWorld MakeFreeClansWorld(bool emptySeat0Negative = false, int raiderFactionCount = 2)
    {
        var world = new World(new WorldSettings(), new FlatWalkability(), [], new CharacterTable(64));
        world.Players.Mode = PlayerMode.FreeClans;

        // Seat 0: empty headless dedicated-server faction (no towns, no characters).
        var seat0 = world.Players.Factions[0];
        seat0.Index = emptySeat0Negative ? -1 : Seat0Faction;
        seat0.FactionName = "Server";

        // Human Clan 1 (Seat 1) and Human Clan 2 (Seat 2).
        var clan1 = AddFaction(world.Players, Clan1Faction);
        clan1.FactionName = "Ashborne";
        AddSeat(world.Players, clan1, "p1", "Alice");

        var clan2 = AddFaction(world.Players, Clan2Faction);
        clan2.FactionName = "Ironveil";
        AddSeat(world.Players, clan2, "p2", "Bob");

        var town1 = world.Buildings.AddTown(new Vector3(0, 0, 0), Clan1Faction, "Ash Keep");
        var town2 = world.Buildings.AddTown(new Vector3(10_000, 0, 0), Clan2Faction, "Iron Hold");

        var factions = new List<FactionData>();
        for (int i = 0; i < raiderFactionCount; i++)
            factions.Add(new FactionData { Id = $"f-{i}", Name = i == RaiderFaction ? "Hungry Bandits" : $"Faction {i}" });
        var data = new PopulationData { Db = new GameDatabase(), Sites = [], Factions = factions, PlayerFaction = Seat0Faction };
        var pop = new PopulationSystem(data, new PopulationSettings());
        var wars = Enumerable.Range(0, raiderFactionCount).Select(i => new WarManager { Faction = i }).ToArray();
        SetNonPublic(pop, "_wars", wars);
        return new TestWorld(world, seat0, clan1, clan2, town1, town2, data, pop);
    }

    static CharacterId SpawnChar(World world, int faction, bool isPlayer, Vector3 pos, bool incapacitated = false, CharacterId carriedBy = default, bool kidnapped = false, int squadId = -1)
    {
        var med = new MedicalState([]);
        if (incapacitated) SetNonPublic(med, "Unconscious", true);
        var hot = new CharacterHot { Alive = true, Position = pos, Health = 100 };
        var cold = new CharacterCold
        {
            Faction = faction,
            IsPlayer = isPlayer,
            Medical = med,
            CarriedBy = carriedBy,
            Kidnapped = kidnapped,
            SquadId = squadId,
        };
        return world.Characters.Spawn(hot, cold, world.Tick);
    }

    static CampaignInstance MakeRaid(World world, int raiderFaction, int id, int targetTown, int targetOwner, int phase = 0, string campaignId = "raid-1", Vector2? at = null)
    {
        var inst = new CampaignInstance
        {
            Faction = raiderFaction,
            Id = id,
            CampaignId = campaignId,
            Target = CampaignTown.OfPlayer(targetTown),
            Enemy = targetOwner,
            Phase = phase,
            Leader = id * 10,
        };
        var squad = new Squad { Id = id * 10, TemplateId = $"sq-{id}", Faction = raiderFaction, PlatoonId = id * 10 };
        var leaderId = SpawnChar(world, raiderFaction, isPlayer: false, new Vector3(at?.X ?? 0, 0, at?.Y ?? 0), squadId: squad.Id);
        squad.Leader = leaderId;
        squad.Members.Add(leaderId);
        var platoon = new Platoon
        {
            Id = id * 10,
            Origin = id,
            TemplateId = $"pl-{id}",
            Key = (ulong)id,
            Faction = raiderFaction,
            SquadId = squad.Id,
            State = PlatoonState.Loaded,
            Position = at ?? Vector2.Zero,
            Campaign = inst,
        };
        inst.Platoons.Add(platoon.Id);
        world.Squads.Add(squad);
        world.Platoons.Add(platoon);
        return inst;
    }

    [Fact]
    public void Target_and_caller_resolution_work_with_empty_seat0_and_two_clans()
    {
        var tw = MakeFreeClansWorld(emptySeat0Negative: true);
        var raid1 = MakeRaid(tw.World, RaiderFaction, 1, tw.Town1.Number, Clan1Faction);
        var raid2 = MakeRaid(tw.World, RaiderFaction, 2, tw.Town2.Number, Clan2Faction);

        Assert.Equal(Clan1Faction, ClanOwnership.TargetFaction(tw.World, raid1));
        Assert.Same(tw.Clan1, ClanOwnership.TargetClan(tw.World, raid1));
        Assert.Equal(Clan2Faction, ClanOwnership.TargetFaction(tw.World, raid2));
        Assert.Same(tw.Clan2, ClanOwnership.TargetClan(tw.World, raid2));

        // Command routing respects Seat ownership; invalid seat never falls back to Seat 0 in FreeClans.
        Assert.Same(tw.Seat0, tw.World.Players.SeatOf(new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 0 })?.Faction);
        Assert.Same(tw.Clan1, ClanOwnership.CallerClan(tw.World, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 1 }));
        Assert.Same(tw.Clan2, ClanOwnership.CallerClan(tw.World, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 2 }));
        Assert.Null(ClanOwnership.CallerClan(tw.World, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 99 }));

        // Town ownership transfer updates live target clan resolution immediately.
        InvokeVoid(tw.Town1, "GiveTo", Clan2Faction);
        Assert.Equal(Clan2Faction, ClanOwnership.TargetFaction(tw.World, raid1));
        Assert.Same(tw.Clan2, ClanOwnership.TargetClan(tw.World, raid1));
    }

    [Fact]
    public void BelongsToClan_isolates_clans_seat0_and_npcs()
    {
        var tw = MakeFreeClansWorld();
        var c1 = SpawnChar(tw.World, Clan1Faction, true, Vector3.Zero);
        var c2 = SpawnChar(tw.World, Clan2Faction, true, Vector3.Zero);
        var npcSameIdx = SpawnChar(tw.World, Clan1Faction, false, Vector3.Zero);
        tw.World.Characters.TryResolveNext(c1, out int s1);
        tw.World.Characters.TryResolveNext(c2, out int s2);
        tw.World.Characters.TryResolveNext(npcSameIdx, out int sn);

        Assert.True(ClanOwnership.BelongsToClan(tw.World, tw.World.Characters.Cold(s1)!, Clan1Faction));
        Assert.False(ClanOwnership.BelongsToClan(tw.World, tw.World.Characters.Cold(s1)!, Clan2Faction));
        Assert.False(ClanOwnership.BelongsToClan(tw.World, tw.World.Characters.Cold(s1)!, Seat0Faction));

        Assert.True(ClanOwnership.BelongsToClan(tw.World, tw.World.Characters.Cold(s2)!, Clan2Faction));
        Assert.False(ClanOwnership.BelongsToClan(tw.World, tw.World.Characters.Cold(s2)!, Clan1Faction));
        Assert.False(ClanOwnership.BelongsToClan(tw.World, tw.World.Characters.Cold(s2)!, Seat0Faction));

        Assert.False(ClanOwnership.BelongsToClan(tw.World, tw.World.Characters.Cold(sn)!, Clan1Faction));
    }

    [Fact]
    public void IsValidTargetClan_skips_dissolved_clans_for_new_raids_only()
    {
        var tw = MakeFreeClansWorld();
        SetNonPublic(tw.Clan2, "Dissolved", true);

        Assert.True(ClanOwnership.IsValidTargetClan(tw.World, Clan1Faction, requireActive: true));
        Assert.False(ClanOwnership.IsValidTargetClan(tw.World, Clan2Faction, requireActive: true));
        Assert.True(ClanOwnership.IsValidTargetClan(tw.World, Clan2Faction, requireActive: false));
        Assert.False(ClanOwnership.IsValidTargetClan(tw.World, RaiderFaction, requireActive: false));
    }

    [Fact]
    public void Reader_counts_only_the_raided_clans_defenders()
    {
        var tw = MakeFreeClansWorld();
        var raid1 = MakeRaid(tw.World, RaiderFaction, 1, tw.Town1.Number, Clan1Faction, at: new Vector2(100, 0));
        var cData = new CampaignData { Id = "raid-1", Name = "Bandit Raid", DisplayName = "Bandit Raid", IsHostile = true, Key = CampaignKey.AssaultTown };
        var cmd = new Commander { Faction = RaiderFaction, InstanceId = 1, CampaignId = "raid-1", TargetTown = tw.Town1.Number, Stage = Stage.Assault };

        // One Clan 1 defender (downed), two Clan 2 visitors (standing) inside Clan 1's base.
        SpawnChar(tw.World, Clan1Faction, true, new Vector3(0, 0, 0), incapacitated: true);
        SpawnChar(tw.World, Clan2Faction, true, new Vector3(5, 0, 0), incapacitated: false);
        SpawnChar(tw.World, Clan2Faction, true, new Vector3(8, 0, 0), incapacitated: false);

        var look = Reader.Read(tw.World, tw.Pop, null, raid1, cData, cmd, new Options());
        Assert.NotNull(look);
        Assert.Equal(0, look!.View.DefendersUp);
        Assert.True(cmd.DefendersDownSince >= 0); // Clan 1 is beaten even while Clan 2 stands inside the base!
        Assert.Equal(Clan1Faction, cmd.TargetFaction);
    }

    [Fact]
    public void Protection_is_strictly_scoped_per_clan_with_no_cross_clan_leak()
    {
        var tw = MakeFreeClansWorld();
        var opts = new Options { Enabled = true, Outcome = RaidOutcome.CaptivesNeverKilled };

        var c1InOwnBase = SpawnChar(tw.World, Clan1Faction, true, new Vector3(0, 0, 0));
        var c2VisitingBase1 = SpawnChar(tw.World, Clan2Faction, true, new Vector3(5, 0, 0));
        var c2InOwnBase = SpawnChar(tw.World, Clan2Faction, true, new Vector3(10_000, 0, 0));
        var c1VisitingBase2 = SpawnChar(tw.World, Clan1Faction, true, new Vector3(10_005, 0, 0));
        var raider = SpawnChar(tw.World, RaiderFaction, false, new Vector3(50_000, 0, 0));
        var c1CarriedByRaider = SpawnChar(tw.World, Clan1Faction, true, new Vector3(50_001, 0, 0), carriedBy: raider);
        var c1CarriedByClan2 = SpawnChar(tw.World, Clan1Faction, true, new Vector3(50_010, 0, 0), carriedBy: c2VisitingBase1);
        var seat0Char = SpawnChar(tw.World, Seat0Faction, true, new Vector3(0, 0, 0));

        var cmd1 = new Commander
        {
            Faction = RaiderFaction, InstanceId = 1, CampaignId = "r1",
            Stage = Stage.Assault, TargetTown = tw.Town1.Number, TargetFaction = Clan1Faction,
            BaseCentre = Vector2.Zero, BaseRadius = tw.Town1.Radius,
        };
        var cmd2 = new Commander
        {
            Faction = RaiderFaction, InstanceId = 2, CampaignId = "r2",
            Stage = Stage.Assault, TargetTown = tw.Town2.Number, TargetFaction = Clan2Faction,
            BaseCentre = new Vector2(10_000, 0), BaseRadius = tw.Town2.Radius,
        };

        // Only Clan 1's base is under raid first.
        Protection.Refresh(tw.World, [cmd1], opts);
        Assert.True(IsProtected(tw.World, c1InOwnBase));
        Assert.False(IsProtected(tw.World, c2VisitingBase1));
        Assert.False(IsProtected(tw.World, seat0Char));
        Assert.True(IsProtected(tw.World, c1CarriedByRaider));
        Assert.False(IsProtected(tw.World, c1CarriedByClan2));
        Assert.False(IsProtected(tw.World, c2InOwnBase));

        // Both bases under raid simultaneously: each clan protects only its own people inside its own base.
        Protection.Refresh(tw.World, [cmd1, cmd2], opts);
        Assert.True(IsProtected(tw.World, c1InOwnBase));
        Assert.True(IsProtected(tw.World, c2InOwnBase));
        Assert.False(IsProtected(tw.World, c2VisitingBase1));
        Assert.False(IsProtected(tw.World, c1VisitingBase2));
        Protection.Clear();
    }

    static bool IsProtected(World world, CharacterId id)
    {
        Assert.True(world.Characters.TryResolveNext(id, out int s));
        return Protection.Protects(world.Characters.Cold(s)!.Medical!);
    }

    [Fact]
    public void Actuator_and_TestRaid_messages_deliver_only_to_target_clan_never_seat0()
    {
        var tw = MakeFreeClansWorld(emptySeat0Negative: true);
        var raid1 = MakeRaid(tw.World, RaiderFaction, 1, tw.Town1.Number, Clan1Faction);
        var raid2 = MakeRaid(tw.World, RaiderFaction, 2, tw.Town2.Number, Clan2Faction);
        var cmd1 = new Commander { Faction = RaiderFaction, InstanceId = 1, CampaignId = "r1", Stage = Stage.March, TargetTown = tw.Town1.Number, TargetFaction = Clan1Faction };
        var cmd2 = new Commander { Faction = RaiderFaction, InstanceId = 2, CampaignId = "r2", Stage = Stage.March, TargetTown = tw.Town2.Number, TargetFaction = Clan2Faction };
        var look1 = new Look { View = new RaidView { Now = 1 }, Town = tw.Town1.Name, BaseY = 0, Up = [], SquadLeaders = [] };
        var look2 = new Look { View = new RaidView { Now = 1 }, Town = tw.Town2.Name, BaseY = 0, Up = [], SquadLeaders = [] };

        Actuator.Change(tw.World, tw.Pop, look1, raid1, "Bandits", cmd1, new Decision(Stage.Muster), new Options { Messages = true });
        Actuator.Change(tw.World, tw.Pop, look2, raid2, "Raiders", cmd2, new Decision(Stage.Muster), new Options { Messages = true });

        Assert.Empty(TakeMessages(tw.Seat0));
        var m1 = TakeMessages(tw.Clan1);
        var m2 = TakeMessages(tw.Clan2);
        Assert.Single(m1);
        Assert.Contains("Ash Keep", m1[0]);
        Assert.Single(m2);
        Assert.Contains("Iron Hold", m2[0]);

        // TestRaid from ghost Seat 0 (Index = -1, Exists = false) safely no-ops and touches no clan.
        TestRaid.Run(tw.World, tw.Pop, tw.Data, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 0 });
        Assert.Empty(TakeMessages(tw.Seat0));
        Assert.Empty(TakeMessages(tw.Clan1));
        Assert.Empty(TakeMessages(tw.Clan2));

        // TestRaid from empty existing Seat 0 (Index = 0) reports only to Seat 0 and does not target Clan 1 or Clan 2.
        var twExisting0 = MakeFreeClansWorld(emptySeat0Negative: false);
        TestRaid.Run(twExisting0.World, twExisting0.Pop, twExisting0.Data, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 0 });
        var m0 = TakeMessages(twExisting0.Seat0);
        Assert.Single(m0);
        Assert.Contains("no base", m0[0]);
        Assert.Empty(TakeMessages(twExisting0.Clan1));
        Assert.Empty(TakeMessages(twExisting0.Clan2));

        // TestRaid from Clan 1 reports only to Clan 1; TestRaid from Clan 2 gets nothing.
        TestRaid.Run(tw.World, tw.Pop, tw.Data, new TestRaidCommand("Nonexistent", new Vector3(10_000, 0, 0)) { Tick = 1, Seat = 1 });
        Assert.Empty(TakeMessages(tw.Seat0));
        var t1 = TakeMessages(tw.Clan1);
        Assert.Single(t1);
        Assert.Contains("Nonexistent", t1[0]);
        Assert.Empty(TakeMessages(tw.Clan2));

        // Invalid seat in FreeClans does nothing and sends nothing to anyone.
        TestRaid.Run(tw.World, tw.Pop, tw.Data, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 77 });
        Assert.Empty(TakeMessages(tw.Seat0));
        Assert.Empty(TakeMessages(tw.Clan1));
        Assert.Empty(TakeMessages(tw.Clan2));

        // Multi-clan status prefix distinguishes owning clans.
        Assert.Equal("[Ashborne] ", ClanOwnership.ClanPrefix(tw.World, cmd1));
        Assert.Equal("[Ironveil] ", ClanOwnership.ClanPrefix(tw.World, cmd2));
    }

    [Fact]
    public void HitResolved_wakes_only_the_raid_attacked_by_its_target_clan()
    {
        var tw = MakeFreeClansWorld(emptySeat0Negative: true);
        var raid1 = MakeRaid(tw.World, RaiderFaction, 1, tw.Town1.Number, Clan1Faction, phase: 0);
        var raiderId = tw.World.Squads.Find(raid1.Leader)!.Leader;
        var c1 = SpawnChar(tw.World, Clan1Faction, true, Vector3.Zero);
        var c2 = SpawnChar(tw.World, Clan2Faction, true, Vector3.Zero);

        var sys = new RaidCommanderSystem(tw.Pop, null, tw.Data);
        var hitField = typeof(RaidCommanderSystem).GetField("hit", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var hits = (SortedSet<(int Faction, int Id)>)hitField.GetValue(sys)!;

        // Clan 2 hitting Clan 1's raid must NOT wake Clan 1's raid.
        sys.HitResolved(tw.World, new CombatHit(1, CombatHitSource.Melee, c2, raiderId, 1, 1, 0, default, default, Vector3.Zero, Vector3.Zero, 0, 0, false, true, true, false));
        Assert.Empty(hits);

        // Clan 1 hitting Clan 1's raid DOES wake it.
        sys.HitResolved(tw.World, new CombatHit(2, CombatHitSource.Melee, c1, raiderId, 2, 1, 0, default, default, Vector3.Zero, Vector3.Zero, 0, 0, false, true, true, false));
        Assert.Contains((RaiderFaction, 1), hits);
    }

    [Fact]
    public void Save_adoption_restores_TargetFaction_and_protects_per_clan()
    {
        var tw = MakeFreeClansWorld(emptySeat0Negative: true);
        var sys = new RaidCommanderSystem(tw.Pop, null, tw.Data);

        var c1Cmd = new Commander
        {
            Faction = RaiderFaction, InstanceId = 10, CampaignId = "r-c1",
            Stage = Stage.Assault, TargetTown = tw.Town1.Number,
        };
        var c2Cmd = new Commander
        {
            Faction = RaiderFaction, InstanceId = 20, CampaignId = "r-c2",
            Stage = Stage.Assault, TargetTown = tw.Town2.Number,
        };

        using var ms = new MemoryStream();
        SaveFile.Write(ms, [c1Cmd, c2Cmd], _ => tw.Data.Factions[RaiderFaction].Id);
        ms.Position = 0;
        sys.Read(ms);

        // Inputs adopts saved commanders, restores TargetFaction from each town's owner, and protects per clan before first think.
        var c1 = SpawnChar(tw.World, Clan1Faction, true, new Vector3(0, 0, 0));
        var c2Visitor = SpawnChar(tw.World, Clan2Faction, true, new Vector3(5, 0, 0));
        sys.Inputs(tw.World, []);

        var commanders = (SortedDictionary<(int, int), Commander>)typeof(RaidCommanderSystem)
            .GetField("commanders", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sys)!;
        Assert.Equal(Clan1Faction, commanders[(RaiderFaction, 10)].TargetFaction);
        Assert.Equal(Clan2Faction, commanders[(RaiderFaction, 20)].TargetFaction);
        Assert.True(IsProtected(tw.World, c1));
        Assert.False(IsProtected(tw.World, c2Visitor));
        Protection.Clear();
    }

    [Fact]
    public void Think_discovers_and_commands_raids_for_both_clans_with_empty_seat0()
    {
        var tw = MakeFreeClansWorld(emptySeat0Negative: true);
        var raid1 = MakeRaid(tw.World, RaiderFaction, 1, tw.Town1.Number, Clan1Faction, phase: 0, campaignId: "raid-c1", at: new Vector2(100, 0));
        var raid2 = MakeRaid(tw.World, RaiderFaction, 2, tw.Town2.Number, Clan2Faction, phase: 0, campaignId: "raid-c2", at: new Vector2(10_100, 0));
        var raidDissolved = MakeRaid(tw.World, RaiderFaction, 3, tw.Town1.Number, Clan1Faction, phase: 0, campaignId: "raid-npc", at: new Vector2(200, 0));
        // Non-player town target should be ignored.
        raidDissolved.Target = CampaignTown.None;

        var c1 = new CampaignData { Id = "raid-c1", Name = "Bandit Raid", DisplayName = "Ash Raid", IsHostile = true, Key = CampaignKey.AssaultTown };
        var c2 = new CampaignData { Id = "raid-c2", Name = "Reaver Raid", DisplayName = "Iron Raid", IsHostile = true, Key = CampaignKey.AssaultTown };
        var db = new CampaignDatabase(tw.Data.Db);
        var cache = (Dictionary<string, CampaignData>[])typeof(CampaignDatabase).GetField("_cache", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(db)!;
        cache[0]["raid-c1"] = c1;
        cache[0]["raid-c2"] = c2;
        SetNonPublic(tw.Pop, "_campaignDb", db);

        tw.Pop.Wars[RaiderFaction].Actives.Add(raid1);
        tw.Pop.Wars[RaiderFaction].Actives.Add(raid2);
        tw.Pop.Wars[RaiderFaction].Actives.Add(raidDissolved);

        var sys = new RaidCommanderSystem(tw.Pop, null, tw.Data);
        sys.SlowWorld(tw.World); // Tick 0 -> triggers Think!

        var commanders = (SortedDictionary<(int, int), Commander>)typeof(RaidCommanderSystem)
            .GetField("commanders", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sys)!;
        Assert.Equal(2, commanders.Count);
        Assert.Equal(Clan1Faction, commanders[(RaiderFaction, 1)].TargetFaction);
        Assert.Equal(Clan2Faction, commanders[(RaiderFaction, 2)].TargetFaction);
        Assert.Contains(sys.Status, s => s.StartsWith("[Ashborne] Ash Raid -> Ash Keep:", StringComparison.Ordinal));
        Assert.Contains(sys.Status, s => s.StartsWith("[Ironveil] Iron Raid -> Iron Hold:", StringComparison.Ordinal));
        Assert.Empty(TakeMessages(tw.Seat0));
        Protection.Clear();
    }

    [Fact]
    public void SharedCoop_single_clan_behavior_is_preserved()
    {
        var world = new World(new WorldSettings(), new FlatWalkability(), [], new CharacterTable(32));
        world.Players.Mode = PlayerMode.SharedCoop;
        var f0 = world.Players.Factions[0];
        f0.Index = 0;
        f0.FactionName = "Drifters";
        AddSeat(world.Players, f0, "p2", "Partner");
        var town = world.Buildings.AddTown(Vector3.Zero, 0, "Hub Outpost");
        var raid = MakeRaid(world, RaiderFaction, 1, town.Number, 0);

        Assert.Same(f0, ClanOwnership.TargetClan(world, raid));
        Assert.Same(f0, ClanOwnership.CallerClan(world, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 0 }));
        Assert.Same(f0, ClanOwnership.CallerClan(world, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 1 }));
        Assert.Same(f0, ClanOwnership.CallerClan(world, new TestRaidCommand("", Vector3.Zero) { Tick = 1, Seat = 99 }));

        var cmd = new Commander { Faction = RaiderFaction, InstanceId = 1, CampaignId = "r1", TargetTown = town.Number, TargetFaction = 0 };
        Assert.Equal("", ClanOwnership.ClanPrefix(world, cmd));
    }
}
