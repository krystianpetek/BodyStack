using System.Globalization;
using System.Xml;
using BodyStack.Server.Domain.Exceptions;
using BodyStack.Server.Domain.Races;

namespace BodyStack.Server.Application.Races;

/// <summary>
/// Reads the profile out of a GPX file. Positions are needed only to measure the way from one point to the next. They
/// are forgotten at once: never returned, stored or logged.
/// </summary>
/// <remarks>The file comes from a stranger, so it is read piece by piece with limits on everything that can grow.</remarks>
public static class GpxReader
{
    /// <summary>About twelve hours recorded every second, with heart rate.</summary>
    public const int MaxBytes = 10 * 1024 * 1024;

    public const int MaxPoints = 200_000;

    private const int MaxDepth = 32;
    private const double EarthRadiusMeters = 6_371_009;

    private static readonly XmlReaderSettings Settings = new()
    {
        Async = true,
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxBytes,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        IgnoreWhitespace = true,
    };

    /// <exception cref="GpxRefusedException">There is no usable route in the file.</exception>
    public static async Task<RaceRoute> ReadAsync(Stream file, CancellationToken cancellationToken)
    {
        List<(double Meters, double? Height)> track;
        try
        {
            using var reader = XmlReader.Create(new LimitedStream(file, MaxBytes), Settings);
            track = await ReadTrackAsync(reader, cancellationToken);
        }
        catch (XmlException)
        {
            // The message of the exception can quote the file, so it is dropped here.
            throw new GpxRefusedException(GpxRefusedException.Unreadable);
        }

        if (track.Count < 2)
        {
            throw new GpxRefusedException(GpxRefusedException.Unreadable);
        }

        var measured = track.Where(point => point.Height is not null).Select(point => (point.Meters, point.Height!.Value)).ToList();
        if (measured.Count < 2 || measured.Count < track.Count / 2)
        {
            throw new GpxRefusedException(GpxRefusedException.WithoutHeights);
        }

        var distance = track[^1].Meters;
        if (distance is < RaceRoute.MinMeters or > RaceRoute.MaxMeters)
        {
            throw new GpxRefusedException(GpxRefusedException.WrongLength);
        }

        // The ends of the route may be without a height of their own.
        measured.Insert(0, (0, measured[0].Value));
        measured.Add((distance, measured[^1].Value));
        return RaceRoute.FromHeights(distance, RouteSmoothing.Smooth(measured))
            ?? throw new GpxRefusedException(GpxRefusedException.Unreadable);
    }

    /// <summary>Reads the points of the tracks or, when there are none, those of the routes.</summary>
    private static async Task<List<(double Meters, double? Height)>> ReadTrackAsync(XmlReader reader, CancellationToken cancellationToken)
    {
        if (await reader.MoveToContentAsync() != XmlNodeType.Element || reader.LocalName != "gpx")
        {
            throw new GpxRefusedException(GpxRefusedException.Unreadable);
        }

        var tracks = new Path();
        var routes = new Path();
        while (await reader.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            Require(reader.Depth <= MaxDepth);
            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            switch (reader.LocalName)
            {
                case "trkseg":
                    // The way between two recordings was not recorded, so it does not count.
                    tracks.Interrupt();
                    break;
                case "trkpt":
                    await ReadPointAsync(reader, tracks);
                    break;
                case "rtept":
                    await ReadPointAsync(reader, routes);
                    break;
            }

            Require(tracks.Points.Count + routes.Points.Count <= MaxPoints);
        }

        return tracks.Points.Count > 0 ? tracks.Points : routes.Points;
    }

    private static async Task ReadPointAsync(XmlReader reader, Path path)
    {
        var latitude = ReadNumber(reader.GetAttribute("lat"));
        var longitude = ReadNumber(reader.GetAttribute("lon"));
        Require(latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180);

        double? height = null;
        if (!reader.IsEmptyElement)
        {
            var depth = reader.Depth;
            while (await reader.ReadAsync() && reader.Depth > depth)
            {
                Require(reader.Depth <= MaxDepth);
                if (reader.NodeType == XmlNodeType.Element && reader.Depth == depth + 1 && reader.LocalName == "ele" && !reader.IsEmptyElement)
                {
                    await reader.ReadAsync();
                    height = ReadNumber(reader.NodeType == XmlNodeType.Text ? await reader.GetValueAsync() : null);
                }
            }
        }

        path.Add(latitude!.Value, longitude!.Value, height is >= RaceRoute.MinHeight and <= RaceRoute.MaxHeight ? height : null);
    }

    private static double? ReadNumber(string? text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : null;

    private static void Require(bool condition)
    {
        if (!condition)
        {
            throw new GpxRefusedException(GpxRefusedException.Unreadable);
        }
    }

    /// <summary>Remembers only the last position, and only until the next one.</summary>
    private sealed class Path
    {
        private (double Latitude, double Longitude)? _last;
        private double _meters;

        public List<(double Meters, double? Height)> Points { get; } = [];

        public void Interrupt() => _last = null;

        public void Add(double latitude, double longitude, double? height)
        {
            if (_last is { } last)
            {
                _meters += Distance(last, (latitude, longitude));
            }

            _last = (latitude, longitude);
            Points.Add((_meters, height));
        }

        /// <summary>The haversine formula.</summary>
        private static double Distance((double Latitude, double Longitude) from, (double Latitude, double Longitude) to)
        {
            var north = Math.Sin(double.DegreesToRadians(to.Latitude - from.Latitude) / 2);
            var east = Math.Sin(double.DegreesToRadians(to.Longitude - from.Longitude) / 2);
            var a = (north * north)
                + (Math.Cos(double.DegreesToRadians(from.Latitude)) * Math.Cos(double.DegreesToRadians(to.Latitude)) * east * east);
            return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(a)));
        }
    }

    /// <summary>Stops at the limit even when the sender did not say how much is coming.</summary>
    private sealed class LimitedStream(Stream inner, long limit) : Stream
    {
        private long _read;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => Count(await inner.ReadAsync(buffer, cancellationToken));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        // A request can only be read asynchronously. Refused here too, so that the tests notice.
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int Count(int bytes)
            => (_read += bytes) <= limit ? bytes : throw new GpxRefusedException(GpxRefusedException.TooLarge);
    }
}
