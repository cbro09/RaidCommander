using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using RaidCommander.Brain;

namespace RaidCommander.Game;

/// <summary>
/// Who may not die now, under "They take captives, never kill" with the mod on: the player's characters in the area of a base a commanded raid is
/// fighting over or has won (the base and its gathering spot, <see cref="Geometry.ProtectedRadius"/>; and for one game hour after the raid leaves, a
/// window that survives a save and load), those carried by someone not of the player's, and those caged as someone's captives
/// (<c>CharacterCold.Kidnapped</c>).
/// Rebuilt serially every 10 ticks and published whole, because <c>MedicalState.Die</c> runs in the parallel body step and only reads it.
/// </summary>
static class Protection
{
    static volatile HashSet<MedicalState>? current;

    internal static bool Protects(MedicalState m) => current is { } set && set.Contains(m);

    internal static int Count => current?.Count ?? 0;

    /// <summary>Nobody is kept from death any more (the commander stood down after a fault).</summary>
    internal static void Clear() => current = null;

    /// <summary>Whether anyone is kept from death: only with the mod on ("Raid Commander on" off means raids behave as in the base game) and never kill chosen.</summary>
    internal static bool Active(Options o) => o.Enabled && o.Outcome == RaidOutcome.CaptivesNeverKilled;

    internal static void Refresh(World world, IEnumerable<Commander> commanders, Options o)
    {
        if (!Active(o)) { current = null; return; }
        double now = world.GameHours;
        // A raid that won (overrun, or the game's own early win over your downed people) keeps the area protected while it is still about (the game
        // keeps an ended raid 3 hours): its captives are being lifted there. Before 1.1 a win the game ended itself kept it for one hour only.
        var areas = commanders.Where(c => (c.Fighting || c.Won) && c.BaseRadius > 0 || c.ReleasedAt >= 0 && now - c.ReleasedAt < 1 && c.BaseRadius > 0)
            .Select(c =>
            {
                int faction = ClanOwnership.TargetFaction(world, c);
                return (c.BaseCentre, R: Geometry.ProtectedRadius(c.BaseRadius, c.HasMuster ? Vector2.Distance(c.Muster, c.BaseCentre) : 0),
                    Faction: faction, Clan: faction >= 0 ? world.Players.Of(faction) : null);
            }).ToList();
        var table = world.Characters;
        var set = new HashSet<MedicalState>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < table.HighWater; i++)
        {
            if (!table.Next[i].Alive || table.Cold(i) is not { IsPlayer: true, Medical: { } med } c) continue;
            if (ClanOwnership.PlayerClanOf(world, c) is null) continue;
            var at = table.Next[i].Position;
            var flat = new Vector2(at.X, at.Z);
            bool inFight = areas.Exists(a => ClanOwnership.BelongsToClan(c, a.Clan, a.Faction)
                && Vector2.DistanceSquared(flat, a.BaseCentre) <= a.R * a.R);
            bool carried = !c.CarriedBy.IsNone && table.TryResolveNext(c.CarriedBy, out int k) && table.Cold(k) is { IsPlayer: false };
            if (inFight || carried || c.Kidnapped) set.Add(med);
        }
        current = set.Count > 0 ? set : null;
    }
}
