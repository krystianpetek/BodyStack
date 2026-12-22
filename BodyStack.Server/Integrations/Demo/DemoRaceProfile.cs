using BodyStack.Server.Domain.Races;

namespace BodyStack.Server.Integrations.Demo;

/// <summary>The made-up route of the demo's race: two big climbs, small bumps, and a finish a little above the start.</summary>
internal static class DemoRaceProfile
{
    private const double Kilometers = 21.1;
    private const double AscentMeters = 890;

    /// <summary>A height every 53 metres or so.</summary>
    private const int Pieces = 400;

    /// <inheritdoc cref="RaceRoute.Heights"/>
    public static IReadOnlyList<double> Heights { get; } = Draw();

    private static IReadOnlyList<double> Draw()
    {
        // The hills are drawn first and then made just high enough for the ascent of the story.
        var (low, high) = (0.5, 2.0);
        for (var i = 0; i < 40; i++)
        {
            var middle = (low + high) / 2;
            var ascent = RaceRoute.FromHeights(Kilometers * 1000, Hills(middle))!.AscentMeters;
            (low, high) = ascent < AscentMeters ? (middle, high) : (low, middle);
        }

        return Hills(high);
    }

    private static List<double> Hills(double size)
        => Enumerable.Range(0, Pieces + 1).Select(i =>
        {
            var kilometer = Kilometers * i / Pieces;
            var hills = Hill(6.4, 2.5, 430) + Hill(14.6, 1.9, 330) + Hill(10.6, 0.5, 26) + Hill(18.6, 0.45, 30)
                + (7 * Math.Sin(kilometer * 2.9)) + (4 * Math.Sin((kilometer * 6.7) + 1));
            return Math.Round(620 + (3 * kilometer) + (size * hills), 1);

            double Hill(double top, double width, double height) => height * Math.Exp(-Math.Pow((kilometer - top) / width, 2));
        }).ToList();
}
