using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Metaphor.Core;
using Metaphor.Core.Logging;

namespace Metaphor.Features.Field;

/// <summary>One point of a field map's icon-point file (#652): its 2D position on the map, its kind and its index.
/// </summary>
/// <param name="X">Its 2D position across, in the file's own units (not world units).</param>
/// <param name="Y">Its 2D position down.</param>
/// <param name="Kind">Its kind; <see cref="MapIconPoints.MissionKind"/> for a field objective's marker.</param>
/// <param name="Index">For a marker, the row of <c>Mission_Field_Data.bin</c> it belongs to.</param>
/// <param name="Variant">The number of the file it is in, <c>mip_&lt;a&gt;_&lt;b&gt;_&lt;variant&gt;.dat</c>: the slot of its floor on the
/// map's minimap (<see cref="MarkerFloors"/>, #2048).</param>
public readonly record struct MapIconPoint(int X, int Y, int Kind, int Index, int Variant = 0);

/// <summary>A field map's icon-point file (#652), read offline from the player's own <c>base.cpk</c> on game build
/// 548ddc95… (Steam build 18330018) (docs/findings/objective-map-icon-points-static.md): a <c>0x14</c>-byte header
/// whose <c>u32</c> at <c>+0xc</c> is the entry count and at <c>+0x10</c> the first entry's offset, then
/// <c>0x34</c>-byte entries, each with a <c>u16</c> 2D position at <c>+0x4</c> and <c>+0x6</c>, its kind at
/// <c>+0xc</c> and its index at <c>+0x10</c>. A kind-4 point is a field objective's marker, and its index is the
/// objective table's row, the row the mission line already finds; that the game picks the marker so is
/// [NEEDS VERIFICATION]. The name at <c>+0x14</c> isn't read: only numbers are kept.</summary>
public static class MapIconPoints
{
    /// <summary>The header's size.</summary>
    public const int HeaderSize = 0x14;

    /// <summary>One entry's size.</summary>
    public const int EntrySize = 0x34;

    /// <summary>A field objective's marker.</summary>
    public const int MissionKind = 4;

    /// <summary>The largest file read: the game's biggest is a few kilobytes.</summary>
    public const int MaxFileSize = 256 * 1024;

    private const int CountAt = 0xc;
    private const int FirstAt = 0x10;
    private const int XAt = 0x4;
    private const int YAt = 0x6;
    private const int KindAt = 0xc;
    private const int IndexAt = 0x10;
    private const int ExistingHeaderSize = 0xc;
    private const int ExistingEntrySize = 6;

    /// <summary>Where the file of field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s variant <paramref name="variant"/> is in the
    /// archive, as the exe's <c>mip_%04d_%03d_%03d.dat</c> string names it.</summary>
    public static string ArchivePath(int a, int b, int variant) => string.Create(CultureInfo.InvariantCulture,
        $"COMMON/field/source/layout/map_icon_point/mip_{a:0000}_{b:000}_{variant:000}.dat");

    /// <summary>Where the list of every field's variants is in the archive, as the exe's string names it.</summary>
    public const string ExistingPath = "COMMON/field/source/layout/map_icon_point/exist_mipoint.dat";

    /// <summary>The variants <c>exist_mipoint.dat</c> lists (#652; docs/findings/map-icon-point-variants-static.md): a
    /// <c>0xc</c>-byte header whose <c>u32</c> at <c>+0x4</c> is the count and at <c>+0x8</c> the first entry's offset,
    /// then <c>u16</c> triples <c>a, b, c</c>, one per <c>mip_&lt;a&gt;_&lt;b&gt;_&lt;c&gt;.dat</c>. Each field's
    /// variants are in file order; null when the bytes aren't the list.</summary>
    public static IReadOnlyDictionary<(int A, int B), IReadOnlyList<int>>? ParseExisting(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < ExistingHeaderSize)
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[0x4..]);
        var first = BinaryPrimitives.ReadUInt32LittleEndian(bytes[0x8..]);
        if (first < ExistingHeaderSize || first > (uint)bytes.Length || count > (uint)(bytes.Length - (int)first) / ExistingEntrySize)
        {
            return null;
        }
        var fields = new Dictionary<(int A, int B), List<int>>();
        for (var i = 0; i < (int)count; i++)
        {
            var entry = bytes[((int)first + (i * ExistingEntrySize))..];
            var key = ((int)BinaryPrimitives.ReadUInt16LittleEndian(entry), (int)BinaryPrimitives.ReadUInt16LittleEndian(entry[2..]));
            if (!fields.TryGetValue(key, out var variants))
            {
                fields[key] = variants = [];
            }
            variants.Add(BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]));
        }
        return fields.ToDictionary(field => field.Key, field => (IReadOnlyList<int>)field.Value);
    }

    /// <summary>The field's name, <c>f_0001_001</c>, as <c>MapData.bin</c>'s file numbers give it.</summary>
    public static string FieldName(int a, int b) =>
        string.Create(CultureInfo.InvariantCulture, $"f_{a:0000}_{b:000}");

    /// <summary>The file numbers of a field's name as <see cref="FieldName"/> writes it; null for any other name.
    /// </summary>
    public static (int A, int B)? FileOf(string name) =>
        name is { Length: 10 } && name.StartsWith("f_", StringComparison.Ordinal) && name[6] == '_' &&
        int.TryParse(name.AsSpan(2, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var a) &&
        int.TryParse(name.AsSpan(7, 3), NumberStyles.None, CultureInfo.InvariantCulture, out var b)
            ? (a, b) : null;

    /// <summary>The points in <paramref name="bytes"/>, in file order, or null when they aren't an icon-point file: too
    /// short for the header, a first entry inside it, or fewer bytes than the count needs.</summary>
    public static IReadOnlyList<MapIconPoint>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize)
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[CountAt..]);
        var first = BinaryPrimitives.ReadUInt32LittleEndian(bytes[FirstAt..]);
        if (first < HeaderSize || first > (uint)bytes.Length || count > (uint)(bytes.Length - (int)first) / EntrySize)
        {
            return null;
        }
        var points = new MapIconPoint[count];
        for (var i = 0; i < points.Length; i++)
        {
            var entry = bytes.Slice((int)first + (i * EntrySize), EntrySize);
            points[i] = new(
                BinaryPrimitives.ReadUInt16LittleEndian(entry[XAt..]), BinaryPrimitives.ReadUInt16LittleEndian(entry[YAt..]),
                BinaryPrimitives.ReadInt32LittleEndian(entry[KindAt..]), BinaryPrimitives.ReadInt32LittleEndian(entry[IndexAt..]));
        }
        return points;
    }

    /// <summary>The points as the dev-mode log writes them: <c>(x,y k=4 i=9)</c>, space-separated, or <c>none</c>.</summary>
    public static string Describe(IEnumerable<MapIconPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var text = new StringBuilder();
        foreach (var point in points)
        {
            text.Append(text.Length == 0 ? "" : " ").Append(CultureInfo.InvariantCulture,
                $"({point.X},{point.Y} k={point.Kind} i={point.Index})");
        }
        return text.Length == 0 ? "none" : text.ToString();
    }
}

/// <summary>One field's icon points as loaded (#652).</summary>
/// <param name="Points">Every variant file's points, variant by variant, or empty when the field has none.</param>
/// <param name="Variants">The variants read, as <c>exist_mipoint.dat</c> lists them: the game loads each one listed for
/// the field (docs/findings/map-icon-point-variants-static.md). Just variant 0 when the list can't be read.</param>
public sealed record FieldIconPoints(IReadOnlyList<MapIconPoint> Points, IReadOnlyList<int> Variants);

/// <summary>Each field's icon points, read from the archive on the thread pool the first time a field is asked for
/// (#652), and kept: no press waits on the archive. Thread-safe.</summary>
public sealed class MapIconPointSource
{
    private readonly Func<string, byte[]?> read;
    private readonly Action<string> log;
    private readonly Func<Func<FieldIconPoints?>, Task<FieldIconPoints?>> run;
    private readonly ConcurrentDictionary<(int A, int B), Task<FieldIconPoints?>> fields = new();
    private readonly Lazy<IReadOnlyDictionary<(int A, int B), IReadOnlyList<int>>?> existing;

    /// <summary>A source that reads each file through <paramref name="read"/> (the archive path to its bytes, or null
    /// when it has none), writes a line per field read to <paramref name="log"/>, and runs each read with
    /// <paramref name="run"/> (on the thread pool unless given). It reads every variant <c>exist_mipoint.dat</c> lists
    /// for the field, as the game's loader does by a static read of the exe (that the list it loops over is this file's
    /// is [NEEDS VERIFICATION]), or variant 0 alone when the list can't be read.</summary>
    public MapIconPointSource(
        Func<string, byte[]?> read, Action<string> log, Func<Func<FieldIconPoints?>, Task<FieldIconPoints?>>? run = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(log);
        this.read = read;
        this.log = log;
        this.run = run ?? Task.Run;
        existing = new(ReadExisting, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>A source over the archive <paramref name="open"/> opens read-only, once per file, each read on
    /// <paramref name="background"/> (the thread pool unless given, #1871).</summary>
    public static MapIconPointSource FromArchive(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        return new(path =>
        {
            using var archive = open();
            return CpkArchive.ReadFile(archive, path, MapIconPoints.MaxFileSize);
        }, log, BackgroundRun.On<FieldIconPoints?>(background ?? TaskScheduler.Default));
    }

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s points once read, starting the read on the first ask; null while it
    /// runs, and when it failed (said once in the log).</summary>
    public FieldIconPoints? For(int a, int b)
    {
        var task = fields.GetOrAdd((a, b), field => run(() => Load(field.A, field.B)));
        return task.IsCompletedSuccessfully ? task.Result : null;
    }

    /// <summary>Each field read so far with its points, for the look-ahead rule (#1593); none waits.</summary>
    public IEnumerable<(int A, int B, FieldIconPoints Points)> Loaded() =>
        fields.Where(field => field.Value.IsCompletedSuccessfully && field.Value.Result is not null)
            .Select(field => (field.Key.A, field.Key.B, field.Value.Result!));

    /// <summary>Whether field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s read has been asked for and is still running.</summary>
    public bool Loading(int a, int b) => fields.TryGetValue((a, b), out var task) && !task.IsCompleted;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the field without points; it must not reach the game.")]
    private FieldIconPoints? Load(int a, int b)
    {
        var name = MapIconPoints.FieldName(a, b);
        var started = StepTimer.Start();
        try
        {
            // The game loads each variant listed for the field, not one picked by story (the variants finding).
            var listed = existing.Value is { } list ? list.GetValueOrDefault((a, b)) ?? [] : [0];
            var points = new List<MapIconPoint>();
            var variants = new List<int>();
            var unreadable = false;
            foreach (var variant in listed)
            {
                if (read(MapIconPoints.ArchivePath(a, b, variant)) is not { } bytes)
                {
                    continue;
                }
                if (MapIconPoints.Parse(bytes) is not { } parsed)
                {
                    // One bad file loses its own points, not the other variants'.
                    log(string.Create(CultureInfo.InvariantCulture, $"objective: {name}: variant {variant} unreadable"));
                    unreadable = true;
                    continue;
                }
                points.AddRange(parsed.Select(point => point with { Variant = variant }));
                variants.Add(variant);
            }
            if (unreadable && variants.Count == 0)
            {
                log($"objective: {name}: icon points unreadable");
                return null;
            }
            log(string.Create(CultureInfo.InvariantCulture,
                $"objective: {name}: {points.Count} icon points{(variants.Count == 0 ? " (no file)" : $" (variants {string.Join(',', variants)})")} {StepTimer.Took(started)}"));
            return new(points, variants);
        }
        catch (Exception e)
        {
            log($"objective: {name}: can't read the archive: {e.GetType().Name}");
            return null;
        }
    }

    // exist_mipoint.dat's list, or null (variant 0 alone) when it's missing or unreadable, said once.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read falls back to variant 0; it must not reach the game.")]
    private IReadOnlyDictionary<(int A, int B), IReadOnlyList<int>>? ReadExisting()
    {
        try
        {
            if (read(MapIconPoints.ExistingPath) is { } bytes && MapIconPoints.ParseExisting(bytes) is { } list)
            {
                return list;
            }
            log("objective: no readable variant list, reading variant 0 only");
            return null;
        }
        catch (Exception e)
        {
            log($"objective: can't read the variant list: {e.GetType().Name}");
            return null;
        }
    }
}
