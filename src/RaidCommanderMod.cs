using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using RaidCommander.Game;
using RaidCommander.Patches;

namespace RaidCommander;

/// <summary>
/// Raid Commander: every hostile raid on your base gets a commander. It waits out acid rain, gathers outside, sends its leader with the demand, sizes the
/// base up, assaults or lays siege with a breach team, pulls back or runs when losses mount, and on a win takes your downed people captive instead of
/// killing them (raid-commander-plan.md in the notes).
/// </summary>
public sealed class RaidCommanderMod : IMod
{
    internal static ModContext? Context;

    public void Initialize(ModContext c)
    {
        Context = c;
        Options.Current = SettingsPage.Register(c) ?? new Options();
        if (Hooks.MissingRequired() is { Count: > 0 } missing)
        {
            c.LogError($"not found: {string.Join(", ", missing)}. This game version is not supported: Raid Commander is off");
            return;
        }
        c.AddSystem("raids", build =>
        {
            if (build.Find<PopulationSystem>() is not { } pop)
            {
                RaidCommanderSystem.Current = null;
                c.LogError("no population system in this world: off for it");
                return null!;
            }
            return RaidCommanderSystem.Current = new RaidCommanderSystem(pop, build.Find<LockSystem>(), c.Population);
        }, SystemAnchor.End);

        List<string> on;
        try { on = PatchSet.InstallAll(c.Harmony, c.Log); }
        catch (Exception e)
        {
            c.LogError($"patches failed ({e.GetType().Name}: {e.Message}): Raid Commander is off");
            throw;   // a throwing Initialize drops the registrations and removes the patches
        }

        c.AddDebugCommand("Raid Commander: raids", _ =>
            (RaidCommanderSystem.Current?.Status is { Length: > 0 } lines ? string.Join("  |  ", lines) : "Raid Commander: no raid under command")
            + $"; protected now: {Protection.Count}");
        c.AddDebugCommand("Raid Commander: send a test raid (faction name or blank)", ctx =>
        {
            ctx.Enqueue(new TestRaidCommand(ctx.Field, ctx.Target) { Tick = ctx.Tick + 1 });
            return $"sent (last: {TestRaid.Last})";
        }, hasField: true);

        var optional = Hooks.MissingOptional();
        c.Log($"ready ({typeof(RaidCommanderMod).Assembly.GetName().Version?.ToString(3)}): {Options.Current.Describe()}; parts on [{string.Join(", ", on)}]{(optional.Count > 0 ? $"; missing [{string.Join(", ", optional)}]" : "")}; {Game.Steering.Forms()}");
    }

    internal static void Log(string line) => Context?.Log(line);
    internal static void LogError(string line) => Context?.LogError(line);
}
