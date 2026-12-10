using HarmonyLib;
using RaidCommander.Game;

namespace RaidCommander.Patches;

/// <summary>The mod's patches by part: the clock is required, captives and no-death are optional parts (off with a line when their hook is missing).</summary>
static class PatchSet
{
    internal static List<string> InstallAll(Harmony h, Action<string> log)
    {
        var on = new List<string>();
        ClockHold.Install(h);
        on.Add("assault clock");
        VictoryWatch.Install(h);
        if (Hooks.GoalDuty is not null) { CaptivePatch.Install(h); on.Add("captives"); } else log("captives off: PopulationSystem.GoalDuty not found");
        if (Hooks.Die is not null) { DeathPatches.Install(h); on.Add("never killed"); } else log("never killed off: MedicalState.Die not found");
        return on;
    }
}
