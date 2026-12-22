using BodyStack.Server.Domain.Races;
using BodyStack.Server.Integrations.Demo;
using Xunit;

namespace BodyStack.Server.Tests.Domain.Races;

public class RaceRouteTests
{
    [Fact]
    public void Climbs_and_descents_are_added_up_and_noise_is_not()
    {
        var route = RaceRoute.FromHeights(8000, [100, 101, 100, 200, 199, 250, 150, 151, 150])!;

        Assert.Equal(150, route.AscentMeters);
        Assert.Equal(100, route.DescentMeters);
    }

    [Theory]
    [InlineData(new double[] { 100, 101, 100, 101, 100 }, 0, 0)]
    [InlineData(new double[] { 300, 200, 100 }, 0, 200)]
    [InlineData(new double[] { 100, 200, 300 }, 200, 0)]
    [InlineData(new double[] { 300, 200, 250, 240, 300 }, 110, 110)]
    public void Ascent_and_descent_of_simple_shapes(double[] heights, double ascent, double descent)
    {
        var route = RaceRoute.FromHeights(8000, heights)!;

        Assert.Equal((ascent, descent), (route.AscentMeters, route.DescentMeters));
    }

    [Fact]
    public void Routes_that_make_no_sense_are_refused()
    {
        Assert.Null(RaceRoute.FromHeights(999, [1, 2]));
        Assert.Null(RaceRoute.FromHeights(200_001, [1, 2]));
        Assert.Null(RaceRoute.FromHeights(10_000, [1]));
        Assert.Null(RaceRoute.FromHeights(10_000, [1, 9001]));
        Assert.Null(RaceRoute.FromHeights(10_000, [1, double.NaN]));
        Assert.Null(RaceRoute.FromHeights(10_000, new double[RaceRoute.MaxHeights + 1]));
        Assert.Null(RaceRoute.FromTotals(10_000, -1));
        Assert.Null(RaceRoute.FromTotals(double.NaN, 100));
        Assert.Null(RaceRoute.FromTotals(10_000, 5_000)); // steeper than anybody runs
    }

    [Fact]
    public void Pieces_cover_the_whole_route()
    {
        var withHeights = RaceRoute.FromHeights(10_000, [100, 400, 200])!;
        var withoutHeights = RaceRoute.FromTotals(10_000, 300)!;

        foreach (var route in new[] { withHeights, withoutHeights })
        {
            Assert.Equal(10_000, route.GetPieces().Sum(piece => piece.Meters), 6);
            Assert.Equal(300, route.GetPieces().Sum(piece => piece.AscentMeters), 6);
        }
    }

    [Fact]
    public void A_wrong_height_and_noise_do_not_become_hills()
    {
        var noise = new Random(1);
        var track = Enumerable.Range(0, 2001)
            .Select(i => (Meters: i * 5.0, Height: 300 + (100 * Math.Sin(i * Math.PI / 2000)) + (noise.NextDouble() * 4) - 2))
            .ToList();
        track[1000] = (5000, 900);

        var route = RaceRoute.FromHeights(10_000, RouteSmoothing.Smooth(track))!;

        Assert.InRange(route.AscentMeters, 95, 106);
        Assert.InRange(route.DescentMeters, 95, 106);
        Assert.InRange(route.Heights!.Max(), 398, 402);
        Assert.Equal(201, route.Heights!.Count);
    }

    [Fact]
    public void The_route_of_the_demo_is_as_hilly_as_its_story_says()
    {
        var route = RaceRoute.FromHeights(21_100, DemoRaceProfile.Heights)!;

        Assert.InRange(route.AscentMeters, 889.5, 890.5);
        Assert.All(route.GetPieces(), piece => Assert.InRange(piece.AscentMeters / piece.Meters, 0, 0.3));
    }
}
