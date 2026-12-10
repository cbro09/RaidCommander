using HarmonyLib;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;

namespace RaidCommander.Patches;

/// <summary>
/// A raid that won kidnaps: <c>PopulationSystem.GoalDuty</c> answers yes to goal 254 "find and kidnap (with cages)" for its squads, so the game's kidnap
/// system lifts the downed defenders and cages them in a town of the raiders' faction or an ally. The set is published whole (GoalDuty is read by
/// several systems).
/// </summary>
static class CaptivePatch
{
    static volatile HashSet<CampaignInstance>? taking;

    internal static void Publish(HashSet<CampaignInstance>? raids) => taking = raids is { Count: > 0 } ? raids : null;

    internal static void Install(Harmony h) => h.Patch(Game.Hooks.GoalDuty, postfix: new HarmonyMethod(typeof(CaptivePatch), nameof(Postfix)));

    static void Postfix(World world, Squad squad, TaskType type, ref bool __result)
    {
        if (__result || type != TaskType.FinalKidnapperCageJob || taking is not { } set || squad.PlatoonId < 0) return;
        if (world.Platoons.Find(squad.PlatoonId)?.Campaign is { } inst && set.Contains(inst)) __result = true;
    }
}
