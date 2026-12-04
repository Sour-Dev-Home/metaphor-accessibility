using System.Buffers.Binary;

namespace Metaphor.Core.Cues;

/// <summary>The head-related filters the mixer renders spatial voices through (#834, ADR 0032): the MIT KEMAR
/// diffuse-field set, made minimum phase with a separate interaural delay by <c>tools/Metaphor.HrtfData</c> and shipped
/// inside this assembly. Data: Bill Gardner and Keith Martin, MIT Media Lab, 1994 (CREDITS.md,
/// <c>licenses/mit-kemar/NOTICE.md</c>, docs/raw-sources/mit-kemar-diffuse-field-2026-12-04.md). Immutable once
/// loaded, so any thread may read it.</summary>
public sealed class HrtfSet
{
    /// <summary>Taps in each ear's filter.</summary>
    public const int Taps = 128;

    /// <summary>The data file's name: <c>data/hrtf/</c> in the repository, and this assembly's resource.</summary>
    public const string FileName = "mit-kemar-diffuse.hrtf";

    /// <summary>The first eight bytes of the data file.</summary>
    public static ReadOnlySpan<byte> Magic => "MHRTF001"u8;

    private const int EntryFloats = 3 + (2 * Taps);
    private readonly Ring[] rings;

    private HrtfSet(Ring[] rings)
    {
        this.rings = rings;
        Count = rings.Sum(ring => ring.Directions.Length);
    }

    /// <summary>How many measured directions the set holds, both halves of each ring included.</summary>
    public int Count { get; }

    /// <summary>The lowest elevation measured, in degrees; anything lower uses it.</summary>
    public double LowestElevation => rings[0].Elevation;

    /// <summary>The set shipped in this assembly.</summary>
    public static HrtfSet LoadShipped()
    {
        using var stream = typeof(HrtfSet).Assembly.GetManifestResourceStream(FileName)
            ?? throw new InvalidDataException($"{FileName} is missing from the assembly");
        return Load(stream);
    }

    /// <summary>Reads a data file: the magic, then sample rate, taps and entry count as 32-bit little-endian integers,
    /// then per entry elevation and azimuth in degrees (azimuth clockwise from ahead, 0 to 180), the interaural delay in
    /// samples, and the left and right filters, all 32-bit little-endian floats. Each entry off the centre line is
    /// mirrored to the other side here, its ears swapped and its delay negated, as the KEMAR set itself is symmetric.
    /// </summary>
    public static HrtfSet Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.GetBuffer().AsSpan(0, (int)memory.Length);
        if (bytes.Length < Magic.Length + 12 || !bytes[..Magic.Length].SequenceEqual(Magic))
        {
            throw new InvalidDataException("not an HRTF data file");
        }
        var header = bytes[Magic.Length..];
        var rate = BinaryPrimitives.ReadInt32LittleEndian(header);
        var taps = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        var count = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
        var body = header[12..];
        if (rate != CueWave.SampleRate || taps != Taps || count <= 0 || body.Length != count * EntryFloats * 4)
        {
            throw new InvalidDataException($"unexpected HRTF data: {rate} Hz, {taps} taps, {count} entries");
        }
        var byElevation = new SortedDictionary<double, List<Direction>>();
        for (var i = 0; i < count; i++)
        {
            var entry = body.Slice(i * EntryFloats * 4, EntryFloats * 4);
            var elevation = Read(entry, 0);
            var azimuth = Read(entry, 1);
            var itd = Read(entry, 2);
            var left = new float[Taps];
            var right = new float[Taps];
            for (var k = 0; k < Taps; k++)
            {
                left[k] = Read(entry, 3 + k);
                right[k] = Read(entry, 3 + Taps + k);
            }
            if (!byElevation.TryGetValue(elevation, out var ring))
            {
                ring = [];
                byElevation[elevation] = ring;
            }
            ring.Add(new Direction(azimuth, left, right, itd));
            if (azimuth is > 0 and < 180)
            {
                ring.Add(new Direction(360 - azimuth, right, left, -itd));
            }
        }
        return new HrtfSet([.. byElevation.Select(pair => new Ring(pair.Key, [.. pair.Value.OrderBy(d => d.Azimuth)]))]);
    }

    /// <summary>Writes into <paramref name="left"/> and <paramref name="right"/> the filters for a source at
    /// <paramref name="bearing"/> (radians, left positive, as the field's camera frame gives it) and
    /// <paramref name="elevation"/> (radians, up positive), blended from the four nearest measured directions: the
    /// two nearest azimuths on each of the two nearest elevation rings, weighted bilinearly. Returns the interaural
    /// delay blended the same way, in samples: how much later the right ear hears it than the left, so a source on the
    /// left gives a positive delay.</summary>
    public double Filter(double bearing, double elevation, Span<float> left, Span<float> right)
    {
        if (left.Length < Taps || right.Length < Taps)
        {
            throw new ArgumentException($"the filters need {Taps} taps");
        }
        left[..Taps].Clear();
        right[..Taps].Clear();
        var azimuth = double.IsFinite(bearing) ? -bearing * 180 / Math.PI % 360 : 0;
        if (azimuth < 0)
        {
            azimuth += 360;
        }
        var degrees = double.IsFinite(elevation) ? elevation * 180 / Math.PI : 0;
        degrees = Math.Clamp(degrees, rings[0].Elevation, rings[^1].Elevation);
        var lower = 0;
        while (lower + 1 < rings.Length && rings[lower + 1].Elevation <= degrees)
        {
            lower++;
        }
        var upper = Math.Min(lower + 1, rings.Length - 1);
        var span = rings[upper].Elevation - rings[lower].Elevation;
        var up = span > 0 ? (degrees - rings[lower].Elevation) / span : 0;
        var itd = Add(rings[lower], azimuth, 1 - up, left, right);
        if (up > 0)
        {
            itd += Add(rings[upper], azimuth, up, left, right);
        }
        return itd;
    }

    // Adds the ring's two azimuths nearest azimuth at weight, and returns their weighted delay.
    private static double Add(Ring ring, double azimuth, double weight, Span<float> left, Span<float> right)
    {
        var directions = ring.Directions;
        var at = 0;
        while (at + 1 < directions.Length && directions[at + 1].Azimuth <= azimuth)
        {
            at++;
        }
        var next = (at + 1) % directions.Length;
        var gap = (next == 0 ? 360 : directions[next].Azimuth) - directions[at].Azimuth;
        var along = next == at || gap <= 0 ? 0 : (azimuth - directions[at].Azimuth) / gap;
        var itd = Mix(directions[at], weight * (1 - along), left, right);
        if (along > 0)
        {
            itd += Mix(directions[next], weight * along, left, right);
        }
        return itd;
    }

    private static double Mix(Direction direction, double weight, Span<float> left, Span<float> right)
    {
        var w = (float)weight;
        for (var k = 0; k < Taps; k++)
        {
            left[k] += w * direction.Left[k];
            right[k] += w * direction.Right[k];
        }
        return weight * direction.Itd;
    }

    private static float Read(ReadOnlySpan<byte> entry, int index) =>
        BinaryPrimitives.ReadSingleLittleEndian(entry[(index * 4)..]);

    private sealed record Direction(double Azimuth, float[] Left, float[] Right, double Itd);

    private sealed record Ring(double Elevation, Direction[] Directions);
}
