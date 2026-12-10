using System.Numerics;
using RaidCommander.Brain;

namespace RaidCommander.Tests;

public class GeometryTests
{
    static readonly Vector2 Centre = new(1000, 2000);

    [Fact]
    public void Outward_points_from_the_base_to_the_raid()
    {
        var d = Geometry.Outward(Centre, Centre + new Vector2(0, 500));
        Assert.Equal(0, d.X, 3);
        Assert.Equal(1, d.Y, 3);
    }

    [Fact]
    public void Outward_on_the_centre_is_east() => Assert.Equal(Vector2.UnitX, Geometry.Outward(Centre, Centre));

    [Fact]
    public void Muster_point_is_factor_times_radius_out_when_walkable()
    {
        var p = Geometry.MusterPoint(Centre, 2500, Vector2.UnitX, 1.3f, _ => true);
        Assert.Equal(Centre.X + 3250, p.X, 1);
        Assert.Equal(Centre.Y, p.Y, 1);
    }

    [Fact]
    public void Muster_point_turns_off_unwalkable_ground()
    {
        // Only spots south of the base line are walkable: the first try (straight out) fails, the turned one is taken.
        var p = Geometry.MusterPoint(Centre, 2500, Vector2.UnitX, 1.3f, q => q.Y > Centre.Y + 1);
        Assert.True(p.Y > Centre.Y);
        Assert.Equal(3250, Vector2.Distance(p, Centre), 1);
    }

    [Fact]
    public void Muster_point_falls_back_to_straight_out_when_nothing_is_walkable()
    {
        var p = Geometry.MusterPoint(Centre, 2500, Vector2.UnitX, 1.3f, _ => false);
        Assert.True(Vector2.Distance(Centre + Vector2.UnitX * 3250, p) < 0.5f);
    }

    [Fact]
    public void Parley_is_just_outside_the_games_arrival_line() =>
        Assert.True(Vector2.Distance(Centre + Vector2.UnitY * 2250, Geometry.Parley(Centre, 2500, Vector2.UnitY)) < 0.5f);

    [Fact]
    public void Slots_are_rows_of_five_behind_the_point()
    {
        var p = new Vector2(0, 0);
        Assert.Equal(p, Geometry.Slot(p, Vector2.UnitX, 0));
        Assert.Equal(new Vector2(150, -300), Geometry.Slot(p, Vector2.UnitX, 1));   // first row, far left
        Assert.Equal(new Vector2(150, 0), Geometry.Slot(p, Vector2.UnitX, 3));      // first row, middle
        Assert.Equal(new Vector2(300, -300), Geometry.Slot(p, Vector2.UnitX, 6));   // second row
    }

    [Fact]
    public void Shelter_is_the_first_safe_spot_out()
    {
        var from = new Vector2(0, 0);
        var s = Geometry.Shelter(from, Vector2.UnitX, q => q.X >= 3000, _ => true);
        Assert.Equal(new Vector2(3000, 0), s);
    }

    [Fact]
    public void Shelter_is_here_when_here_is_safe() =>
        Assert.Equal(Vector2.Zero, Geometry.Shelter(Vector2.Zero, Vector2.UnitX, _ => true, _ => true));

    [Fact]
    public void No_shelter_within_ten_thousand() =>
        Assert.Null(Geometry.Shelter(Vector2.Zero, Vector2.UnitX, _ => false, _ => true));

    [Fact]
    public void Protected_area_reaches_past_the_gathering_spot()
    {
        // Default gathering at 1.3 x a 2500 base: 3250 out. A fight woken there must be inside the area.
        Assert.Equal(3250 + Geometry.ProtectBeyondMuster, Geometry.ProtectedRadius(2500, 3250), 1);
    }

    [Fact]
    public void Protected_area_is_at_least_the_base_and_a_fifth()
    {
        Assert.Equal(3000, Geometry.ProtectedRadius(2500, 0), 1);
        Assert.Equal(3000, Geometry.ProtectedRadius(2500, 1000), 1);
    }
}
