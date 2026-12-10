using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;

namespace RaidCommander.Game;

static class Steering
{
    internal static bool TalkPending(World world, CharacterId announcer) =>
        world.Systems.OfType<DialogueSystem>().FirstOrDefault()?.HasInterrupt(announcer) == true;

    internal static string Forms() => "talk pending: DialogueSystem.HasInterrupt; raiders steered by orders (World.GiveOrder)";

    static readonly Dictionary<CharacterId, (Vector2 To, long Tick)> lastOrders = [];

    internal static void Reset() => lastOrders.Clear();

    const float OrderAgainSeconds = 5;
    const float SamePoint = 100;

    internal static bool Order(World world, int slot, Vector2 to)
    {
        var id = world.Characters.IdOf(slot);
        long again = (long)MathF.Ceiling(OrderAgainSeconds / world.TickSeconds);
        if (lastOrders.TryGetValue(id, out var last) && Vector2.Distance(last.To, to) <= SamePoint && world.Tick - last.Tick < again)
            return false;

        lastOrders[id] = (to, world.Tick);
        var point = new Vector3(to.X, world.Walkability.GroundHeight(to.X, to.Y), to.Y);
        world.GiveOrder(id, TaskType.MoveCusOrdered, point: point);
        return true;
    }
}
