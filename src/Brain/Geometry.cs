using System.Numerics;

namespace RaidCommander.Brain;

/// <summary>Where a raid stands: all XZ, world units (10 = 1 m).</summary>
public static class Geometry
{
    /// <summary>Spacing of the hold slots round a hold point.</summary>
    public const float SlotSpacing = 150;
    /// <summary>The parley spot's distance from the centre, in base radii: just outside the game's 0.8 x radius arrival line, so the herald's walk never ends the march.</summary>
    public const float ParleyFactor = 0.9f;

    /// <summary>The unit direction from the base centre towards the raid (east when the raid stands on the centre).</summary>
    public static Vector2 Outward(Vector2 baseCentre, Vector2 from)
    {
        var d = from - baseCentre;
        return d.LengthSquared() < 1 ? Vector2.UnitX : Vector2.Normalize(d);
    }

    /// <summary>
    /// The gathering spot: <paramref name="factor"/> x radius out along <paramref name="outward"/>, turned 15 degrees at a time both ways up to 90, then
    /// pushed 250 further out at a time up to 2000, until <paramref name="walkable"/>; straight out when nothing is.
    /// </summary>
    public static Vector2 MusterPoint(Vector2 baseCentre, float radius, Vector2 outward, float factor, Func<Vector2, bool> walkable)
    {
        float distance = radius * factor;
        for (float extra = 0; extra <= 2000; extra += 250)
            for (int k = 0; k <= 12; k++)
            {
                float angle = (k + 1) / 2 * (MathF.PI / 12) * (k % 2 == 1 ? 1 : -1);
                var spot = baseCentre + Rotate(outward, angle) * (distance + extra);
                if (walkable(spot)) return spot;
            }
        return baseCentre + outward * distance;
    }

    public static Vector2 Parley(Vector2 baseCentre, float radius, Vector2 outward) => baseCentre + outward * radius * ParleyFactor;

    /// <summary>How far past the gathering spot the no-death area reaches (150 m: the gathering ring and its slot rows).</summary>
    public const float ProtectBeyondMuster = 1500;

    /// <summary>
    /// The no-death area's radius round a base: 1.2 x the base, and past the gathering spot (<paramref name="musterDistance"/> from the centre, 0 when not
    /// set yet), because a raid woken while it gathers fights there, outside the base.
    /// </summary>
    public static float ProtectedRadius(float baseRadius, float musterDistance) => MathF.Max(baseRadius * 1.2f, musterDistance + ProtectBeyondMuster);

    /// <summary>Slot <paramref name="index"/> of a hold point: 0 the point itself, then rows of five across <paramref name="outward"/>, each row 150 further out.</summary>
    public static Vector2 Slot(Vector2 point, Vector2 outward, int index)
    {
        if (index <= 0) return point;
        int row = (index - 1) / 5, col = (index - 1) % 5 - 2;
        var side = new Vector2(-outward.Y, outward.X);
        return point + side * (col * SlotSpacing) + outward * ((row + 1) * SlotSpacing);
    }

    /// <summary>Where to wait out bad weather: from <paramref name="from"/> out along <paramref name="outward"/> in steps of 1000 up to 10 000, the first safe, walkable spot; null when none.</summary>
    public static Vector2? Shelter(Vector2 from, Vector2 outward, Func<Vector2, bool> safe, Func<Vector2, bool> walkable)
    {
        for (int k = 0; k <= 10; k++)
        {
            var spot = from + outward * (k * 1000f);
            if (safe(spot) && walkable(spot)) return spot;
        }
        return null;
    }

    public static Vector2 Rotate(Vector2 v, float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }
}
