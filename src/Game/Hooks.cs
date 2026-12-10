using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Locks;
// the game's raid outcome (Meitou 0.26.3); the mod's own RaidOutcome is the win setting (Options)
using GameRaidOutcome = Meitou.Simulation.Population.RaidOutcome;

namespace RaidCommander.Game;

/// <summary>
/// The private and internal game members the mod calls or patches, found by name and parameter types (MeitouClient 96e9409). A missing required one
/// turns the mod off with a log line; a missing optional one turns its part off.
/// </summary>
static class Hooks
{
    static readonly Type[] EndArgs = [typeof(World), typeof(WarManager), typeof(CampaignData), typeof(CampaignInstance), typeof(double)];
    /// <summary>Victory's parameters: the end ones and, from Meitou 0.26.3 (nightly 20261205), the raid's <see cref="GameRaidOutcome"/>.</summary>
    static readonly Type[] VictoryArgs = [.. EndArgs, typeof(GameRaidOutcome)];

    internal static readonly MethodInfo? UpdateCampaign = AccessTools.Method(typeof(PopulationSystem), "UpdateCampaign",
        [typeof(World), typeof(WarManager), typeof(CampaignInstance), typeof(double)]);
    internal static readonly MethodInfo? VictoryMethod = AccessTools.Method(typeof(PopulationSystem), "Victory", VictoryArgs);
    internal static readonly MethodInfo? DefeatMethod = AccessTools.Method(typeof(PopulationSystem), "Defeat", EndArgs);
    internal static readonly MethodInfo? StartMethod = AccessTools.Method(typeof(PopulationSystem), "Start",
        [typeof(World), typeof(WarManager), typeof(CampaignData), typeof(CampaignTown), typeof(CampaignTown), typeof(double)]);
    internal static readonly MethodInfo? GoalDuty = AccessTools.Method(typeof(PopulationSystem), nameof(PopulationSystem.GoalDuty));
    internal static readonly MethodInfo? Die = AccessTools.Method(typeof(MedicalState), "Die");
    internal static readonly MethodInfo? Decapitate = AccessTools.Method(typeof(MedicalState), nameof(MedicalState.Decapitate));
    internal static readonly MethodInfo? BeingEaten = AccessTools.Method(typeof(MedicalState), nameof(MedicalState.BeingEaten));
    internal static readonly MethodInfo? NearestWall = AccessTools.Method(typeof(LockSystem), "NearestWall", [typeof(World), typeof(Vector3), typeof(int), typeof(int), typeof(CharacterCold)]);
    internal static readonly MethodInfo? StrikeWall = AccessTools.Method(typeof(CombatSystem), "StrikeWall", [typeof(World), typeof(BuildSite), typeof(float), typeof(int)]);
    /// <summary>The game's "in reach of this wall" (internal <c>GatePlan</c>): the gap to the site's edge, which a long wall's root position does not give.</summary>
    internal static readonly MethodInfo? AtWallMethod = AccessTools.TypeByName("Meitou.Simulation.Locks.GatePlan") is { } plan
        ? AccessTools.Method(plan, "AtWall", [typeof(World), typeof(LockSystem), typeof(BuildSite), typeof(CharacterHot).MakeByRefType()]) : null;

    /// <summary>The cut and blunt of a basher's blow (its weapon's or fists' packet) and whether it is an animal's: what the game's own wall smash strikes with.</summary>
    internal static readonly MethodInfo? BlowPacket = AccessTools.Method(typeof(LockSystem), "Packet", [typeof(CharacterCold)]);

    internal static readonly (string Name, MethodInfo? Method, bool Required)[] All =
    [
        ("PopulationSystem.UpdateCampaign", UpdateCampaign, true), ("PopulationSystem.Victory", VictoryMethod, true), ("PopulationSystem.Defeat", DefeatMethod, true),
        ("PopulationSystem.Start", StartMethod, false), ("PopulationSystem.GoalDuty", GoalDuty, false), ("MedicalState.Die", Die, false),
        ("MedicalState.Decapitate", Decapitate, false), ("MedicalState.BeingEaten", BeingEaten, false), ("LockSystem.NearestWall", NearestWall, false),
        ("CombatSystem.StrikeWall", StrikeWall, false), ("GatePlan.AtWall", AtWallMethod, false), ("LockSystem.Packet", BlowPacket, false),
    ];

    /// <summary>The fixed blow force used where the game's packet can't be read (Raid Commander 1.0 used it for every blow).</summary>
    internal const float FallbackBlow = 60;

    /// <summary>
    /// The force of one blow at a wall by <paramref name="c"/>, as the game's own wall smash takes it (<c>LockSystem.Smash</c>): 2 x blunt + 0.5 x cut of
    /// its weapon's or fists' packet, an animal's at a quarter; 0 (the game's minimum blow) when the packet can't be made, <see cref="FallbackBlow"/>
    /// without the hook.
    /// </summary>
    internal static float BlowForce(LockSystem locks, CharacterCold c)
    {
        if (BlowPacket is null) return FallbackBlow;
        try
        {
            return BlowPacket.Invoke(locks, [c]) is ValueTuple<float, float, bool> p ? (2 * p.Item2 + 0.5f * p.Item1) * (p.Item3 ? 0.25f : 1) : 0;
        }
        catch (TargetInvocationException) { return FallbackBlow; }
    }

    internal static List<string> MissingRequired() => All.Where(h => h.Required && h.Method is null).Select(h => h.Name).ToList();
    internal static List<string> MissingOptional() => All.Where(h => !h.Required && h.Method is null).Select(h => h.Name).ToList();

    /// <summary>The commander's own win: the game's Victory with <see cref="GameRaidOutcome.Won"/> ("another campaign-specific victory rule was met").</summary>
    internal static void Victory(PopulationSystem pop, World world, CampaignInstance inst) => End(VictoryMethod!, pop, world, inst, GameRaidOutcome.Won);
    internal static void Defeat(PopulationSystem pop, World world, CampaignInstance inst) => End(DefeatMethod!, pop, world, inst, null);

    static void End(MethodInfo method, PopulationSystem pop, World world, CampaignInstance inst, GameRaidOutcome? outcome)
    {
        if (pop.CampaignOf(inst.CampaignId) is not { } c || inst.Faction < 0 || inst.Faction >= pop.Wars.Count) return;
        method.Invoke(pop, outcome is { } o ? [world, pop.Wars[inst.Faction], c, inst, world.GameHours, o] : [world, pop.Wars[inst.Faction], c, inst, world.GameHours]);
    }

    /// <summary>Starts a campaign through the game's own start (gathering, messages, follow-ups); the result's name, or null without the hook.</summary>
    internal static string? Start(PopulationSystem pop, World world, WarManager m, CampaignData c, CampaignTown target) =>
        StartMethod?.Invoke(pop, [world, m, c, target, CampaignTown.None, world.GameHours])?.ToString();

    /// <summary>The nearest wall of <paramref name="code"/>'s side (of <paramref name="town"/> when positive), passing over the walls <paramref name="basher"/>
    /// has marked unreachable, as the game's own wall basher asks (Meitou 0.26.3 nightly 20261206).</summary>
    internal static BuildSite? Wall(LockSystem locks, World world, Vector3 from, int code, int town, CharacterCold basher) =>
        NearestWall?.Invoke(locks, [world, from, code, town, basher]) as BuildSite;

    /// <summary>Whether the character in <paramref name="slot"/> is in reach of <paramref name="wall"/> as the game's wall smash measures it; null without the hook.</summary>
    internal static bool? AtWall(World world, LockSystem locks, BuildSite wall, int slot) =>
        AtWallMethod?.Invoke(null, [world, locks, wall, world.Characters.Next[slot]]) is bool b ? b : null;

    /// <summary>One blow at a wall line; true when it fell.</summary>
    internal static bool Strike(World world, BuildSite wall, float force, int slot) => StrikeWall?.Invoke(null, [world, wall, force, slot]) is true;
}
