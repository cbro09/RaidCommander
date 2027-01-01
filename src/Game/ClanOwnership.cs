using Meitou.Simulation;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;

namespace RaidCommander.Game;

/// <summary>
/// Resolves which player clan owns a raided town, campaign instance, character, or command in both single-player/Shared Co-op and Free Clans mode.
/// On a dedicated Clans server Seat 0 (<c>world.Player</c> / <c>Players.Factions[0]</c>) is an empty server seat, so nothing here assumes
/// <c>world.Player.Faction</c> is the only or active player clan.
/// </summary>
static class ClanOwnership
{
    /// <summary>The owning player clan faction index of a raid (target town owner if the town exists, else <see cref="CampaignInstance.Enemy"/>).</summary>
    internal static int TargetFaction(World world, CampaignInstance inst)
    {
        if (inst.Target.PlayerTown > 0 && world.Buildings.FindTown(inst.Target.PlayerTown) is { Owner: >= 0 } town)
            return town.Owner;
        return inst.Enemy;
    }

    /// <summary>The owning player clan faction index of a commander (live town owner if known, else instance enemy, else cached <see cref="Commander.TargetFaction"/>).</summary>
    internal static int TargetFaction(World world, Commander cmd)
    {
        if (cmd.TargetTown > 0 && world.Buildings.FindTown(cmd.TargetTown) is { Owner: >= 0 } town)
            return town.Owner;
        if (cmd.Instance is { } inst) return TargetFaction(world, inst);
        return cmd.TargetFaction;
    }

    /// <summary>The owning <see cref="PlayerFaction"/> of a raid, or null when the target is not a player clan.</summary>
    internal static PlayerFaction? TargetClan(World world, CampaignInstance inst)
    {
        int faction = TargetFaction(world, inst);
        return faction >= 0 ? world.Players.Of(faction) : null;
    }

    /// <summary>The owning <see cref="PlayerFaction"/> of a commander, or null when unknown or not a player clan.</summary>
    internal static PlayerFaction? TargetClan(World world, Commander cmd)
    {
        int faction = TargetFaction(world, cmd);
        return faction >= 0 ? world.Players.Of(faction) : null;
    }

    /// <summary>Whether a raid targets a valid player clan (optionally rejecting dissolved clans when taking command of a new or redirected raid).</summary>
    internal static bool IsValidTargetClan(World world, int faction, bool requireActive)
    {
        if (faction < 0) return false;
        return world.Players.Of(faction) is { Exists: true } pf && (!requireActive || !pf.Dissolved);
    }

    /// <summary>Whether <paramref name="c"/> is a player character belonging to <paramref name="clan"/> (or matching <paramref name="faction"/> when the roster has no entry).</summary>
    internal static bool BelongsToClan(CharacterCold c, PlayerFaction? clan, int faction)
    {
        if (!c.IsPlayer) return false;
        if (clan is not null) return clan.Includes(c);
        return faction >= 0 && c.Faction == faction;
    }

    /// <summary>Whether <paramref name="c"/> is a player character belonging to the clan that owns <paramref name="faction"/>.</summary>
    internal static bool BelongsToClan(World world, CharacterCold c, int faction)
    {
        if (!c.IsPlayer || faction < 0) return false;
        return BelongsToClan(c, world.Players.Of(faction), faction);
    }

    /// <summary>The <see cref="PlayerFaction"/> of a player character, or null if not a member of any valid player clan.</summary>
    internal static PlayerFaction? PlayerClanOf(World world, CharacterCold c)
    {
        if (!c.IsPlayer) return null;
        if (world.Players.Of(c.Faction) is { Exists: true } pf) return pf;
        if (world.Players.Factions.Count > 0 && world.Players.Factions[0] is { Exists: true } first && first.Includes(c))
            return first;
        return null;
    }

    /// <summary>
    /// The <see cref="PlayerFaction"/> issuing a <see cref="SimCommand"/>. Resolves from <see cref="PlayerRoster.SeatOf"/> first; falls back to
    /// <c>world.Player.Faction</c> only in single-player / Shared Co-op when there is at most one player clan.
    /// </summary>
    internal static PlayerFaction? CallerClan(World world, SimCommand command)
    {
        if (world.Players.SeatOf(command)?.Faction is { Exists: true } seated)
            return seated;
        if (world.Players.Mode == PlayerMode.SharedCoop && world.Players.Factions.Count <= 1)
        {
            int fallback = world.Player.Faction;
            if (fallback >= 0 && world.Players.Of(fallback) is { Exists: true } pf) return pf;
            if (world.Players.Factions.Count == 1 && world.Players.Factions[0] is { Exists: true } first) return first;
        }
        return null;
    }

    /// <summary>Posts a message strictly to <paramref name="clan"/> when known; never leaks a raid message to Seat 0 or other clans.</summary>
    internal static void PostToClan(World world, PlayerFaction? clan, string message)
    {
        if (clan is { Exists: true }) world.Post(clan, message);
    }

    /// <summary>Status prefix identifying the raided clan when more than one player clan exists; empty in single-player / Shared Co-op.</summary>
    internal static string ClanPrefix(World world, Commander cmd) =>
        world.Players.Factions.Count > 1 && TargetClan(world, cmd) is { FactionName: { Length: > 0 } name }
            ? $"[{name}] "
            : "";
}
