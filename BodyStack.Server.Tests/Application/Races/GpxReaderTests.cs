using System.Globalization;
using System.Text;
using BodyStack.Server.Application.Races;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Races;
using Xunit;

namespace BodyStack.Server.Tests.Application.Races;

public class GpxReaderTests
{
    [Fact]
    public async Task A_track_gives_its_length_and_heights()
    {
        // One degree of latitude is 111.2 km, so this is 11.1 km, up 200 m and down again.
        var route = await ReadAsync(Gpx(Points(201, height: i => 500 + (200 - Math.Abs(200 - (2 * i))))));

        Assert.Equal(11_119.5, route.DistanceMeters, 0.5);
        Assert.InRange(route.AscentMeters, 195, 201);
        Assert.InRange(route.DescentMeters, 195, 201);
        Assert.Equal((500, 500), (route.Heights![0], route.Heights[^1]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(4096)]
    public async Task A_file_that_arrives_in_pieces_reads_the_same(int pieceBytes)
    {
        var file = Gpx(Points(2_001, height: i => 500 + (i % 400)));

        var route = await GpxReader.ReadAsync(new SlowStream(Encoding.UTF8.GetBytes(file), pieceBytes), CancellationToken.None);

        Assert.Equal((await ReadAsync(file)).Heights, route.Heights);
    }

    /// <summary>Gives a few bytes at a time, like a slow connection.</summary>
    private sealed class SlowStream(byte[] content, int pieceBytes) : MemoryStream(content)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => base.ReadAsync(buffer[..Math.Min(buffer.Length, pieceBytes)], cancellationToken);
    }

    [Fact]
    public async Task The_way_between_two_recordings_does_not_count()
    {
        var points = Points(201, height: _ => 100);
        var apart = Points(201, height: _ => 100, startLatitude: 55);

        var route = await ReadAsync($"<gpx><trk><trkseg>{points}</trkseg><trkseg>{apart}</trkseg></trk></gpx>");

        Assert.Equal(2 * 11_119.5, route.DistanceMeters, 1.0);
    }

    [Fact]
    public async Task A_planned_route_works_and_waypoints_do_not_matter()
    {
        var route = await ReadAsync(
            $"<gpx><wpt lat=\"10\" lon=\"10\"><ele>5</ele></wpt><rte>{Points(201, _ => 100).Replace("trkpt", "rtept")}</rte></gpx>");

        Assert.Equal(11_119.5, route.DistanceMeters, 0.5);
    }

    [Fact]
    public async Task A_few_missing_heights_are_bridged()
    {
        var route = await ReadAsync(Gpx(Points(201, height: i => i % 3 == 0 ? null : 100 + i)));

        Assert.InRange(route.AscentMeters, 190, 201);
    }

    [Theory]
    [InlineData("", GpxRefusedException.Unreadable)]
    [InlineData("to nie jest plik GPX", GpxRefusedException.Unreadable)]
    [InlineData("<kml></kml>", GpxRefusedException.Unreadable)]
    [InlineData("<gpx></gpx>", GpxRefusedException.Unreadable)]
    [InlineData("<gpx><trk><trkseg><trkpt lat=\"50\" lon=\"20\"><ele>1</ele></trkpt>", GpxRefusedException.Unreadable)]
    [InlineData("<gpx><trk><trkseg><trkpt lat=\"95\" lon=\"20\"/></trkseg></trk></gpx>", GpxRefusedException.Unreadable)]
    [InlineData("<gpx><trk><trkseg><trkpt lat=\"NaN\" lon=\"20\"/></trkseg></trk></gpx>", GpxRefusedException.Unreadable)]
    [InlineData("<gpx><trk><trkseg><trkpt lon=\"20\"/></trkseg></trk></gpx>", GpxRefusedException.Unreadable)]
    public async Task Broken_files_are_refused(string file, string code) => Assert.Equal(code, await RefuseAsync(file));

    [Fact]
    public async Task Files_without_heights_or_with_a_senseless_length_are_refused()
    {
        Assert.Equal(GpxRefusedException.WithoutHeights, await RefuseAsync(Gpx(Points(201, _ => null))));
        Assert.Equal(GpxRefusedException.WithoutHeights, await RefuseAsync(Gpx(Points(201, _ => 99_999))));
        Assert.Equal(GpxRefusedException.WrongLength, await RefuseAsync(Gpx(Points(3, _ => 100))));
        Assert.Equal(GpxRefusedException.WrongLength, await RefuseAsync(Gpx(Points(5000, _ => 100))));
    }

    [Theory]
    [InlineData("<!DOCTYPE gpx [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><gpx><name>&x;</name></gpx>")]
    [InlineData("<!DOCTYPE gpx [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;\">]><gpx><name>&b;</name></gpx>")]
    [InlineData("<!DOCTYPE gpx SYSTEM \"http://example.com/evil.dtd\"><gpx></gpx>")]
    public async Task Entities_and_outside_definitions_are_refused(string file)
        => Assert.Equal(GpxRefusedException.Unreadable, await RefuseAsync(file));

    [Fact]
    public async Task Files_that_are_too_deep_too_long_or_too_large_are_refused()
    {
        var deep = string.Concat(Enumerable.Repeat("<a>", 40)) + string.Concat(Enumerable.Repeat("</a>", 40));
        Assert.Equal(GpxRefusedException.Unreadable, await RefuseAsync($"<gpx>{deep}</gpx>"));
        Assert.Equal(GpxRefusedException.Unreadable, await RefuseAsync(Gpx($"<trkpt lat=\"1\" lon=\"1\">{deep}</trkpt>")));

        var many = new StringBuilder().Insert(0, "<trkpt lat=\"1\" lon=\"1\"/>", GpxReader.MaxPoints + 1).ToString();
        Assert.Equal(GpxRefusedException.Unreadable, await RefuseAsync(Gpx(many)));

        Assert.Equal(GpxRefusedException.TooLarge, await RefuseAsync("<gpx>" + new string(' ', GpxReader.MaxBytes)));
    }

    [Fact]
    public async Task Neither_the_answer_nor_the_refusal_tells_where_the_route_is()
    {
        var exception = await Assert.ThrowsAsync<GpxRefusedException>(() => ReadAsync("<gpx><trk><trkseg><trkpt lat=\"50.123456\" lon=\"20.654321\"><ele>1</trkpt>"));

        Assert.DoesNotContain("50.12", exception.ToString());
        Assert.DoesNotContain("20.65", exception.ToString());
        Assert.Null(exception.InnerException);
    }

    internal static string Gpx(string points)
        => $"<?xml version=\"1.0\"?><gpx xmlns=\"http://www.topografix.com/GPX/1/1\"><trk><name>Bieg</name><trkseg>{points}</trkseg></trk></gpx>";

    /// <summary>Points straight to the north, about 56 m apart.</summary>
    internal static string Points(int count, Func<int, double?> height, double startLatitude = 50)
        => string.Concat(Enumerable.Range(0, count).Select(i => string.Create(
            CultureInfo.InvariantCulture,
            $"<trkpt lat=\"{startLatitude + (i * 0.0005)}\" lon=\"20\">{(height(i) is { } h ? $"<ele>{h.ToString(CultureInfo.InvariantCulture)}</ele>" : "")}<time>2026-05-01T08:00:00Z</time></trkpt>")));

    private static Task<RaceRoute> ReadAsync(string file)
        => GpxReader.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(file)), default);

    private static async Task<string> RefuseAsync(string file)
        => (await Assert.ThrowsAsync<GpxRefusedException>(() => ReadAsync(file))).ErrorCode;
}
