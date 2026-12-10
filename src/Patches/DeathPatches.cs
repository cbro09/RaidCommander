using HarmonyLib;
using Meitou.Simulation.Bodies;
using RaidCommander.Game;

namespace RaidCommander.Patches;

/// <summary>
/// No death while protected (<see cref="Protection"/>). <c>MedicalState.Die</c> is the only place a character dies, and the game calls it every tick while the
/// cause lasts, so skipping it keeps the person at death's door; once protection ends the game lets them die as it would have. The same three patches
/// LastStand uses: Harmony runs both mods' prefixes, and either one skipping keeps the person alive.
/// </summary>
static class DeathPatches
{
    internal static void Install(Harmony h)
    {
        h.Patch(Hooks.Die, prefix: new HarmonyMethod(typeof(DeathPatches), nameof(SkipDeath)));
        if (Hooks.Decapitate is { } cut) h.Patch(cut, prefix: new HarmonyMethod(typeof(DeathPatches), nameof(KeepHead)));
        if (Hooks.BeingEaten is { } eat) h.Patch(eat, postfix: new HarmonyMethod(typeof(DeathPatches), nameof(NotEatenYet)));
    }

    static bool SkipDeath(MedicalState __instance) => __instance.Dead || !Protection.Protects(__instance);

    static bool KeepHead(MedicalState __instance) => __instance.Dead || !Protection.Protects(__instance);

    /// <summary>A protected captive eaten past the point of death: the meal is not over (as LastStand).</summary>
    static void NotEatenYet(MedicalState __instance, ref bool __result)
    {
        if (__result && !__instance.Dead && Protection.Protects(__instance)) __result = false;
    }
}
