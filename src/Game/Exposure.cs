using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;

namespace RaidCommander.Game;

/// <summary>Damaging weather at a point and how much of an army it would hurt (docs/formats/weather.md "Effects on characters").</summary>
static class Exposure
{
    /// <summary>
    /// The damaging kind at a point: a gas or burning effect whose radius holds it, else the region's acid rain; None otherwise. Only these hurt
    /// (<c>WeatherSystem</c>: a region's weather hurts only as acid; gas and burning come from local effects; dust and rain don't hurt).
    /// </summary>
    internal static WeatherAffecting Damaging(World world, Vector2 at)
    {
        if (world.Weather is not { } weather) return WeatherAffecting.None;
        foreach (var z in weather.Zones)
            if (z.Affect is WeatherAffecting.Gas or WeatherAffecting.Burning && Vector2.DistanceSquared(new Vector2(z.Position.X, z.Position.Z), at) <= z.Radius * z.Radius)
                return z.Affect;
        return weather.At(at.X, at.Y) is { Affect: WeatherAffecting.Acid } ? WeatherAffecting.Acid : WeatherAffecting.None;
    }

    /// <summary>The share of <paramref name="army"/> the kind would hurt: not immune by race, and worn protection under a half.</summary>
    internal static float ExposedShare(IReadOnlyList<CharacterCold> army, WeatherAffecting kind)
    {
        if (army.Count == 0 || kind == WeatherAffecting.None) return 0;
        int hurt = 0;
        foreach (var c in army)
            if (c.Race is not { } race || !race.ImmuneTo(kind))
                if (WeatherSystem.Protection(c, kind) < 0.5f) hurt++;
        return (float)hurt / army.Count;
    }

    internal static float Threshold(WeatherCaution caution) => caution == WeatherCaution.VeryCareful ? 0.2f : 0.5f;

    /// <summary>Whether the weather at a point is bad for this army under the caution setting (and its kind, for the messages).</summary>
    internal static bool Bad(World world, Vector2 at, IReadOnlyList<CharacterCold> army, WeatherCaution caution, out WeatherAffecting kind)
    {
        kind = caution == WeatherCaution.Ignore ? WeatherAffecting.None : Damaging(world, at);
        return kind != WeatherAffecting.None && ExposedShare(army, kind) >= Threshold(caution);
    }
}
