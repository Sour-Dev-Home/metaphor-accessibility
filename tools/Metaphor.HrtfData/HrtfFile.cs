using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Metaphor.Core.Cues;

namespace Metaphor.HrtfData;

/// <summary>One measured direction from the KEMAR set: its stereo pair of 128-point responses.</summary>
/// <param name="Elevation">Degrees, up positive.</param>
/// <param name="Azimuth">Degrees clockwise from ahead, 0 to 180: the set holds one half and mirrors the other.</param>
/// <param name="Left">The left ear's response, scaled to ±1.</param>
/// <param name="Right">The right ear's response, scaled to ±1.</param>
public sealed record Measured(double Elevation, double Azimuth, double[] Left, double[] Right);

/// <summary>Turns the MIT KEMAR diffuse-field archive into the mod's HRTF data file (#834, ADR 0032).</summary>
public static partial class HrtfFile
{
    /// <summary>Where the archive is fetched from, pinned by <see cref="ArchiveSha256"/>.</summary>
    public const string ArchiveUrl = "https://sound.media.mit.edu/resources/KEMAR/diffuse.zip";

    /// <summary>The SHA-256 of the archive this data was made from, fetched 2026-12-04.</summary>
    public const string ArchiveSha256 = "a48e73137390626ef1e45d1de6a4d98530c6aa570e71b40f7c4442241ed5fa22";

    /// <summary>The data file, from the repository root.</summary>
    public static readonly string RelativePath = Path.Combine("data", "hrtf", HrtfSet.FileName);

    // Interaural delays at 44.1 kHz stay under a millisecond; an onset past this many samples is not a delay.
    private const int MaxOnset = 64;

    /// <summary>Every response in the archive, checked against <see cref="ArchiveSha256"/>.</summary>
    public static IReadOnlyList<Measured> Read(byte[] archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var hash = Convert.ToHexStringLower(SHA256.HashData(archive));
        if (hash != ArchiveSha256)
        {
            throw new InvalidDataException($"diffuse.zip has SHA-256 {hash}, not the pinned {ArchiveSha256}");
        }
        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
        var measured = new List<Measured>();
        foreach (var entry in zip.Entries.Where(e => e.Name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)))
        {
            var name = FileName().Match(entry.Name);
            if (!name.Success)
            {
                throw new InvalidDataException($"unexpected file {entry.FullName}");
            }
            using var stream = entry.Open();
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            var (left, right) = Responses(copy.ToArray());
            measured.Add(new Measured(
                double.Parse(name.Groups[1].Value, CultureInfo.InvariantCulture),
                double.Parse(name.Groups[2].Value, CultureInfo.InvariantCulture), left, right));
        }
        return [.. measured.OrderBy(m => m.Elevation).ThenBy(m => m.Azimuth)];
    }

    /// <summary>The data file for <paramref name="measured"/>: each response made minimum phase, the interaural delay
    /// the difference of the two ears' onsets, and every filter scaled by one factor so the straight-ahead filter
    /// (elevation 0, azimuth 0) has unit energy. A white sound straight ahead then reaches each ear at the level the
    /// stereo pan gives it, so switching between the two compares direction, not loudness (2026-12-04 decision).
    /// </summary>
    public static byte[] Write(IReadOnlyList<Measured> measured)
    {
        ArgumentNullException.ThrowIfNull(measured);
        var shaped = measured.Select(m =>
        {
            var left = MinimumPhase.Of(m.Left);
            var right = MinimumPhase.Of(m.Right);
            var itd = MinimumPhase.Onset(m.Right, right, MaxOnset) - MinimumPhase.Onset(m.Left, left, MaxOnset);
            return (m.Elevation, m.Azimuth, Itd: itd, Left: left, Right: right);
        }).ToList();
        var ahead = shaped.Single(s => s.Elevation == 0 && s.Azimuth == 0);
        var scale = 1 / Math.Sqrt(ahead.Left.Sum(x => x * x));
        var output = new byte[HrtfSet.Magic.Length + 12 + (shaped.Count * (3 + (2 * HrtfSet.Taps)) * 4)];
        HrtfSet.Magic.CopyTo(output);
        var at = HrtfSet.Magic.Length;
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(at), CueWave.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(at + 4), HrtfSet.Taps);
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(at + 8), shaped.Count);
        at += 12;
        void Put(double value)
        {
            BinaryPrimitives.WriteSingleLittleEndian(output.AsSpan(at), (float)value);
            at += 4;
        }
        foreach (var s in shaped)
        {
            Put(s.Elevation);
            Put(s.Azimuth);
            Put(s.Itd);
            foreach (var x in s.Left)
            {
                Put(x * scale);
            }
            foreach (var x in s.Right)
            {
                Put(x * scale);
            }
        }
        return output;
    }

    // A 16-bit stereo WAV of HrtfSet.Taps frames, left then right, scaled to ±1.
    private static (double[] Left, double[] Right) Responses(byte[] wav)
    {
        var span = wav.AsSpan();
        if (span.Length < 44 || !span[..4].SequenceEqual("RIFF"u8) || !span[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("not a WAV file");
        }
        var at = 12;
        (int Channels, int Rate, int Bits)? format = null;
        while (at + 8 <= span.Length)
        {
            var id = span.Slice(at, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(span[(at + 4)..]);
            var chunk = span.Slice(at + 8, size);
            if (id.SequenceEqual("fmt "u8))
            {
                format = (BinaryPrimitives.ReadInt16LittleEndian(chunk[2..]),
                    BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]), BinaryPrimitives.ReadInt16LittleEndian(chunk[14..]));
            }
            else if (id.SequenceEqual("data"u8))
            {
                if (format != (2, CueWave.SampleRate, 16) || size != HrtfSet.Taps * 4)
                {
                    throw new InvalidDataException($"unexpected format {format}, {size} data bytes");
                }
                var left = new double[HrtfSet.Taps];
                var right = new double[HrtfSet.Taps];
                for (var i = 0; i < HrtfSet.Taps; i++)
                {
                    left[i] = BinaryPrimitives.ReadInt16LittleEndian(chunk[(i * 4)..]) / 32768.0;
                    right[i] = BinaryPrimitives.ReadInt16LittleEndian(chunk[((i * 4) + 2)..]) / 32768.0;
                }
                return (left, right);
            }
            at += 8 + size + (size & 1);
        }
        throw new InvalidDataException("no data chunk");
    }

    [GeneratedRegex(@"^H(-?\d+)e(\d{3})a\.wav$", RegexOptions.IgnoreCase)]
    private static partial Regex FileName();
}
