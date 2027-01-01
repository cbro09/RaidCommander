using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace RaidCommander.Game;

/// <summary>The F10 "send a test raid" row's command: a faction (part of its name, or empty for any) and the camera target (the base nearest it is raided).</summary>
public sealed record TestRaidCommand(string Faction, Vector3 At) : SimCommand;

/// <summary>
/// Starts a hostile raid against the base nearest the camera through the game's own start (gathering, messages), for testing. Serial (Inputs). With no
/// faction named, the factions hostile to the player are tried first, then any but the player's allies (the game's start does not look at relations).
/// </summary>
static class TestRaid
{
    internal static volatile string Last = "no test raid sent yet";

    internal static void Run(World world, PopulationSystem pop, PopulationData data, TestRaidCommand t)
    {
        var callerClan = ClanOwnership.CallerClan(world, t);
        if (callerClan is null || callerClan.Dissolved)
        {
            RaidCommanderMod.LogError($"test raid: could not resolve an active player clan for seat {t.Seat}.");
            return;
        }
        int player = callerClan.Index;
        PlayerTown? town = null;
        float best = float.MaxValue;
        foreach (var x in world.Buildings.Towns)
        {
            if (x.Owner != player) continue;
            float d = Vector2.DistanceSquared(new Vector2(x.Position.X, x.Position.Z), new Vector2(t.At.X, t.At.Z));
            if (d < best) (town, best) = (x, d);
        }
        if (town is null) { Report(world, callerClan, "Raid Commander test: you have no base to raid."); return; }
        string want = t.Faction.Trim();
        var relations = data.Relations;
        bool known(int f) => relations.Contains(f) && relations.Contains(player);
        // With no name: the factions at odds with you first (a real raid's senders), then any that is not your ally.
        Func<int, bool>[] passes = want.Length > 0
            ? [f => data.Factions[f].Name.Contains(want, StringComparison.OrdinalIgnoreCase)]
            : [f => known(f) && relations.IsHostile(f, player), f => !(known(f) && relations.IsAlly(f, player))];
        foreach (var picks in passes)
            for (int f = 0; f < pop.Wars.Count && f < data.Factions.Count; f++)
            {
                var m = pop.Wars[f];
                if (m.Actives.Count > 0 || f == player || !picks(f)) continue;
                foreach (var k in m.Known.ToList())
                {
                    if (pop.CampaignOf(k.Id) is not { IsHostile: true, Key: CampaignKey.AssaultTown } c) continue;
                    string result = Hooks.Start(pop, world, m, c, CampaignTown.OfPlayer(town.Number)) ?? "no start hook";
                    RaidCommanderMod.Log($"test raid: {data.Factions[f].Name}, {c.DisplayName} against {town.Name}: {result}");
                    if (result == "Started") { Report(world, callerClan, $"Raid Commander test: {c.DisplayName} sent against {town.Name}."); return; }
                }
            }
        Report(world, callerClan, $"Raid Commander test: no faction{(want.Length > 0 ? $" named like '{want}'" : "")} could start a raid now (busy, too weak, or none raids you).");
    }

    static void Report(World world, Meitou.Simulation.Player.PlayerFaction clan, string line)
    {
        Last = line;
        ClanOwnership.PostToClan(world, clan, line);
    }
}
