namespace BodyStack.Server.Domain.Races;

/// <summary>Turns the uneven, noisy heights of a recorded route into a profile that slopes can be read from.</summary>
public static class RouteSmoothing
{
    private const double GridMeters = 10;

    /// <summary>A single wrong height disappears, because most of its neighbours disagree with it.</summary>
    private const int MedianWindow = 7;

    /// <summary>Averaged twice over this length, which leaves real hills as they are and takes the noise off.</summary>
    private const int MeanWindow = 11;

    private const double ShortestPieceMeters = 50;

    /// <param name="track">Metres from the start and height, in order.</param>
    /// <returns>Heights at even distances, rounded to 10 cm, from the start to the finish.</returns>
    public static IReadOnlyList<double> Smooth(IReadOnlyList<(double Meters, double Height)> track)
    {
        var distance = track[^1].Meters;
        var fine = Sample(track, (int)Math.Ceiling(distance / GridMeters));
        fine = Window(fine, MedianWindow, values => values.Order().ElementAt(values.Count / 2));
        fine = Window(fine, MeanWindow, values => values.Average());
        fine = Window(fine, MeanWindow, values => values.Average());

        var pieces = Math.Clamp((int)(distance / ShortestPieceMeters), 1, RaceRoute.MaxHeights - 1);
        var profile = Sample(fine.Select((height, i) => (distance * i / (fine.Count - 1), height)).ToList(), pieces);
        return profile.Select(height => Math.Round(height, 1)).ToList();
    }

    private static List<double> Sample(IReadOnlyList<(double Meters, double Height)> track, int pieces)
    {
        var heights = new List<double>(pieces + 1);
        var next = 1;
        for (var i = 0; i <= pieces; i++)
        {
            var meters = track[^1].Meters * i / pieces;
            while (next < track.Count - 1 && track[next].Meters < meters)
            {
                next++;
            }

            var (from, to) = (track[next - 1], track[next]);
            var share = to.Meters > from.Meters ? Math.Clamp((meters - from.Meters) / (to.Meters - from.Meters), 0, 1) : 1;
            heights.Add(from.Height + ((to.Height - from.Height) * share));
        }

        return heights;
    }

    /// <summary>Near the ends the window gets shorter on both sides, so that the start and the finish stay where they are.</summary>
    private static List<double> Window(List<double> values, int length, Func<List<double>, double> combine)
        => values.Select((_, i) =>
        {
            var reach = Math.Min(length / 2, Math.Min(i, values.Count - 1 - i));
            return combine(values.GetRange(i - reach, (2 * reach) + 1));
        }).ToList();
}
