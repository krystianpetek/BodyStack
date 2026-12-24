using System.IO.Compression;

namespace BodyStack.Server.Domain.Watch;

/// <summary>
/// Turns samples into a few bytes each and back into exactly the same samples, so that a day read from the database has
/// the same numbers as before.
/// </summary>
/// <remarks>
/// One byte with the version, then compressed columns: how many, the time since the sample before, the energy and the
/// steps. Neighbours in a column are alike, which is what makes it small.
/// </remarks>
public static class PackedSamples
{
    private const byte Version = 1;

    /// <summary>Suunto counts in whole joules, which take less room than kilocalories with their endless decimals.</summary>
    private const double JoulesPerKilocalorie = 4184;

    /// <param name="samples">In order of time.</param>
    public static byte[] Pack(IReadOnlyList<ActivitySample> samples)
    {
        using var packed = new MemoryStream();
        packed.WriteByte(Version);
        using (var compressed = new BrotliStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        using (var writer = new BinaryWriter(compressed))
        {
            writer.Write7BitEncodedInt(samples.Count);
            var last = 0L;
            foreach (var sample in samples)
            {
                writer.Write7BitEncodedInt64(sample.Start.UtcTicks - last);
                last = sample.Start.UtcTicks;
            }

            foreach (var sample in samples)
            {
                // 0 says that the energy is not in whole joules, and follows as it is.
                var joules = Math.Round(sample.Kilocalories * JoulesPerKilocalorie);
                var isWhole = joules is >= 0 and < int.MaxValue && joules / JoulesPerKilocalorie == sample.Kilocalories;
                writer.Write7BitEncodedInt64(isWhole ? (long)joules + 1 : 0);
                if (!isWhole)
                {
                    writer.Write(sample.Kilocalories);
                }
            }

            foreach (var sample in samples)
            {
                writer.Write7BitEncodedInt(sample.Steps);
            }
        }

        return packed.ToArray();
    }

    /// <exception cref="InvalidDataException">The bytes were not made by <see cref="Pack"/>.</exception>
    public static IReadOnlyList<ActivitySample> Unpack(byte[] packed)
    {
        if (packed is not [Version, ..])
        {
            throw new InvalidDataException("The samples are packed in a way that this version does not know.");
        }

        using var compressed = new BrotliStream(new MemoryStream(packed, 1, packed.Length - 1), CompressionMode.Decompress);
        using var reader = new BinaryReader(new BufferedStream(compressed));

        var starts = new long[reader.Read7BitEncodedInt()];
        var last = 0L;
        for (var i = 0; i < starts.Length; i++)
        {
            starts[i] = last += reader.Read7BitEncodedInt64();
        }

        var energy = new double[starts.Length];
        for (var i = 0; i < energy.Length; i++)
        {
            energy[i] = reader.Read7BitEncodedInt64() is > 0 and var joules ? (joules - 1) / JoulesPerKilocalorie : reader.ReadDouble();
        }

        var samples = new ActivitySample[starts.Length];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = new ActivitySample(new DateTimeOffset(starts[i], TimeSpan.Zero), energy[i], reader.Read7BitEncodedInt());
        }

        return samples;
    }
}
