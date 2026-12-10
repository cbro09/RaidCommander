using HarmonyLib;
using Meitou.Simulation;

namespace RaidCommander.Patches;

/// <summary>
/// The game ends a raid's assault phase as a victory after 4 game hours, whatever happened. For a raid under command the clock is held at 3.5 hours
/// before each update, so only the commander ends it. The game's own early win can still end it: 0.2 h after the first fight, once nobody fights or no
/// player stands, with every house door open and no gate locked, and only while 2 or fewer of the player's people hold the base (PlayersHold).
/// A prefix on the large <c>UpdateCampaign</c>, which is not inlined.
/// </summary>
static class ClockHold
{
    internal const double HoldHours = 3.5;

    internal static void Install(Harmony h) => h.Patch(Game.Hooks.UpdateCampaign, prefix: new HarmonyMethod(typeof(ClockHold), nameof(Prefix)));

    static void Prefix(CampaignInstance inst, double now)
    {
        if (inst.Phase != 1 || Game.RaidCommanderSystem.Current?.Commands(inst) != true) return;
        if (now - inst.PhaseStart > HoldHours) inst.PhaseStart = now - HoldHours;
    }
}
