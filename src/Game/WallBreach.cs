using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace RaidCommander.Game;

/// <summary>
/// The wall breach team (a base no gate leads into): up to the team size walk to the nearest wall of their side (<c>LockSystem.NearestWall</c>) and,
/// once within reach, stop, face it and strike it once every swing of the game's bash clip (<c>LockSystem.BashClipSeconds</c>) with their own blow
/// (<see cref="Hooks.BlowForce"/>: the weapon's or fists' packet, as the game's own wall smash strikes; <c>CombatSystem.StrikeWall</c> is the wall line's
/// own damage rule). In reach is the game's own test (<c>GatePlan.AtWall</c>: the gap to the wall's edge), else within <see cref="Reach"/> of the wall
/// line's root. The game's own smash needs an Attack task, so the blows are driven here. Not saved: a load starts the blows again.
/// </summary>
sealed class WallBreach
{
    const float Reach = 80;
    readonly Dictionary<int, long> next = [];

    /// <summary>The slots on the wall team at the last <see cref="Step"/>: the pull-back leaves them at the wall (they stand under it on purpose).</summary>
    internal HashSet<int> Team { get; } = [];

    /// <summary>One upkeep of the wall team; true when a blow brought a wall down.</summary>
    internal bool Step(World world, LockSystem locks, Look look, Options o, int town)
    {
        Team.Clear();
        if (locks.Regions is not { } regions || Hooks.NearestWall is null || Hooks.StrikeWall is null) return false;
        var table = world.Characters;
        long every = Math.Max(1, (long)MathF.Ceiling(MathF.Max(0.5f, locks.BashClipSeconds) / world.TickSeconds));
        int team = 0;
        bool fell = false;
        foreach (int s in look.Up)
        {
            if (team >= o.BreachTeam) break;
            if (look.SquadLeaders.Contains(s) || !table.Next[s].Alive || table.Cold(s) is not { } c || c.Bashing is not null || !c.Carrying.IsNone) continue;
            team++;
            Team.Add(s);
            var at = table.Next[s].Position;
            if (Hooks.Wall(locks, world, at, regions.CodeAt(at), town, c) is not { } wall) continue;
            var wallAt = new Vector2(wall.Position.X, wall.Position.Z);
            bool inReach = Hooks.AtWall(world, locks, wall, s) ?? Vector2.Distance(new Vector2(at.X, at.Z), wallAt) <= Reach;
            if (!inReach)
            {
                if (table.Next[s].Task != (byte)CharacterTask.GoTo) Steering.Order(world, s, wallAt);
                continue;
            }

            // At the wall: stop walking to its root (the team would crowd onto one spot), and face it as the game's own smash does.
            if (table.Next[s].Task == (byte)CharacterTask.GoTo) TaskStart.Stand(table, s);
            var face = wallAt - new Vector2(at.X, at.Z);
            if (face.LengthSquared() > 1e-4f) table.Next[s].Yaw = MathF.Atan2(face.X, face.Y);

            // The upkeep runs every 10 ticks, the swing every clip: count the blows due since the last look (at most two, so a raider back in reach
            // after a while does not land a burst), which keeps the game's own rhythm on average.
            long due = next.TryGetValue(s, out long d) ? d : world.Tick;
            if (world.Tick < due) continue;
            int blows = 0;
            for (; world.Tick >= due && blows < 2; due += every) blows++;
            if (world.Tick >= due) due = world.Tick + every;
            next[s] = due;
            float force = Hooks.BlowForce(locks, c);
            for (int b = 0; b < blows; b++)
                if (Hooks.Strike(world, wall, force, s))
                {
                    fell = true;
                    RaidCommanderMod.Log($"wall breached at {wallAt} (blow {force:0})");
                    break;
                }
        }
        return fell;
    }

    internal void Clear()
    {
        next.Clear();
        Team.Clear();
    }
}
