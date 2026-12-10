using HarmonyLib;
using Meitou.Simulation;

namespace RaidCommander.Patches;

/// <summary>
/// Notes every raid the game itself ends as a win (<c>PopulationSystem.Victory</c>, a postfix): a raid reaches phase 2 through a defeat too (its leader's
/// platoon all down, too few platoons intact), and only a real win may take captives. Serial (the population step).
/// </summary>
static class VictoryWatch
{
    internal static void Install(Harmony h) => h.Patch(Game.Hooks.VictoryMethod, postfix: new HarmonyMethod(typeof(VictoryWatch), nameof(Postfix)));

    static void Postfix(CampaignInstance inst) => Game.RaidCommanderSystem.Current?.NoteVictory(inst);
}
