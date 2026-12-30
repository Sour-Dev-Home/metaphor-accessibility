using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Metaphor.Core;
using Metaphor.Core.Logging;

namespace Metaphor.Features.Field;

/// <summary>A field's script-hit exit (#1215): the volume's name and world centre, and the map and arrival point its
/// script loads.</summary>
/// <param name="Volume">The volume's name in the collision layout, such as <c>collision_002</c>.</param>
/// <param name="X">The centre's world x.</param>
/// <param name="Y">The centre's world height.</param>
/// <param name="Z">The centre's world z.</param>
/// <param name="To">Where its script leads.</param>
/// <param name="Requires">The story flag that must be on for it to fire, or null for none (<see cref="HitRow"/>).</param>
/// <param name="Done">The story flag its firing sets, which shuts it, or null for none.</param>
/// <param name="Shared">Whether its function loads the map through another function of its script (#2023), as most
/// everyday ways between two maps do, back as well as on (docs/findings/world-model-exits-through-helpers-static.md).
/// </param>
/// <param name="Box">The volume's sides and turn on the ground, a point when not read.</param>
public readonly record struct FieldExit(
    string Volume, float X, float Y, float Z, MapCall To, int? Requires = null, int? Done = null, bool Shared = false,
    ExitBox Box = default);

/// <summary>A volume on the ground (docs/findings/field-hit-volume-scale.md, game build 548ddc95): its sides before the
/// turn, and the turn in degrees, positive from +x toward -z.</summary>
public readonly record struct ExitBox(float Across, float Depth, float Turn)
{
    /// <summary>How far a point is from the box, given its place from the box's middle; 0 inside.</summary>
    public double DistanceTo(double dx, double dz)
    {
        var (sin, cos) = Math.SinCos(Turn * Math.PI / 180);
        return double.Hypot(
            Math.Max(Math.Abs((dx * cos) - (dz * sin)) - (Across / 2), 0),
            Math.Max(Math.Abs((dx * sin) + (dz * cos)) - (Depth / 2), 0));
    }
}

/// <summary>A <c>.hittbl</c> row: the volume's script function, the flag at <c>+0x30</c> that must be on and the flag at
/// <c>+0x32</c> that must be off, <c>0xffff</c> meaning none. The scripts that test flags test these two, in this sense,
/// and set the second as they fire, as <c>Col_e02_002_001</c> does with <c>0x1168</c> and <c>0x1929</c>
/// (docs/findings/field-script-exits-open-by-story-flags-static.md). The first is firm, the second medium; whether the
/// engine checks them for rows whose script doesn't is [NEEDS VERIFICATION]. <paramref name="Kind"/> is the <c>u16</c> at
/// <c>+0x2c</c>, null for <c>0xffff</c>: 2 for a volume the game prompts at, 1 for one walked into [NEEDS VERIFICATION]
/// (docs/findings/field-prompt-volumes-are-kind-2-rows.md).</summary>
public readonly record struct HitRow(string Function, int? Requires, int? Done, int? Kind = null);

/// <summary>A field's script-hit exits from three of its files in the archive: the collision layout's volumes
/// (<c>.hit</c>), the table naming each volume's script function (<c>.hittbl</c>), and the collision script, whose
/// function names the map it loads, itself or through the script's own functions (<see cref="HelperMapCalls"/>). On game
/// build 548ddc95… (Steam build 18330018)
/// (docs/findings/field-script-hit-exits-name-their-destination-static.md). Doors are not here: they leave through
/// link rows.</summary>
public static class FieldExits
{
    /// <summary>The largest layout file read: the game's are a few kilobytes.</summary>
    public const int MaxLayoutSize = 1024 * 1024;

    /// <summary>A <c>.hit</c> record's size.</summary>
    public const int HitSize = 0xa0;

    /// <summary>A <c>.hittbl</c> row's size.</summary>
    public const int RowSize = 0x80;

    /// <summary>What the beacon calls the exit: "Guiding to the exit that leads on".</summary>
    public const string TargetName = "the exit that leads on";

    /// <summary>Whether <paramref name="target"/> is that exit, or a lift (#2224) or ferry (#2440) that leads on, so
    /// reaching it isn't reaching the objective.</summary>
    internal static bool LeadsOn(BeaconTarget target) =>
        target.Unit.Name is TargetName or FieldLifts.TargetName or FerryRides.TargetName;

    private const int First = 0x10;
    private const int HitCountAt = 0xc;
    private const int HitNameAt = 0x4;
    private const int HitNameSize = 0x40;
    private const int HitPositionAt = 0x44;
    private const int HitTurnAt = 0x54;
    private const int HitScaleAt = 0x5c;
    private const int HitExtentAt = 0x68;
    private const int RowCountAt = 0x8;
    private const int RowVolumeAt = 0x40;
    private const int RowFunctionAt = 0x60;
    private const int RowNameSize = 0x20;
    private const int RowKindAt = 0x2c;
    private const int RowRequiresAt = 0x30;
    private const int RowDoneAt = 0x32;
    private const ushort NoFlag = 0xffff;
    private const int LabelSize = 16;
    // The MD5 of the empty string, which a row with no label holds.
    private const string NoLabel = "D41D8CD98F00B204E9800998ECF8427E";

    private static ReadOnlySpan<byte> HitMagic => "COL\0"u8;
    private static ReadOnlySpan<byte> TableMagic => "HITTBL"u8;

    /// <summary>Where field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s volumes are in the archive.</summary>
    public static string HitPath(int a, int b) => Layout(a, b, "hit");

    /// <summary>Where field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s volume-to-function table is in the archive.</summary>
    public static string TablePath(int a, int b) => Layout(a, b, "hittbl");

    /// <summary>Where field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s collision script is in the archive.</summary>
    public static string ScriptPath(int a, int b) => string.Create(CultureInfo.InvariantCulture,
        $"COMMON/field/source/script/collision/{MapIconPoints.FieldName(a, b)}.cnut");

    /// <summary>Each volume's name and centre in a <c>.hit</c> file, or null when the bytes aren't one: <c>COL\0</c>,
    /// the count at <c>+0xc</c>, then <see cref="HitSize"/>-byte records from <c>+0x10</c>.</summary>
    public static IReadOnlyList<(string Name, float X, float Y, float Z)>? ParseHits(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes[..HitMagic.Length].SequenceEqual(HitMagic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[HitCountAt..]);
        if (count > (uint)(bytes.Length - First) / HitSize)
        {
            return null;
        }
        var hits = new (string, float, float, float)[count];
        for (var i = 0; i < hits.Length; i++)
        {
            var record = bytes.Slice(First + (i * HitSize), HitSize);
            hits[i] = (Name(record.Slice(HitNameAt, HitNameSize)),
                BinaryPrimitives.ReadSingleLittleEndian(record[HitPositionAt..]),
                BinaryPrimitives.ReadSingleLittleEndian(record[(HitPositionAt + 4)..]),
                BinaryPrimitives.ReadSingleLittleEndian(record[(HitPositionAt + 8)..]));
        }
        return hits;
    }

    /// <summary>Each volume's box on the ground by its name in a <c>.hit</c> file, none when the bytes aren't one: its
    /// size at <c>+0x68</c> times its scale at <c>+0x5c</c>, and its turn, the y of its rotation at <c>+0x50</c>
    /// (docs/findings/field-hit-volume-scale.md, game build 548ddc95). A value that isn't a number leaves a point.
    /// </summary>
    public static IReadOnlyDictionary<string, ExitBox> ParseBoxes(ReadOnlySpan<byte> bytes)
    {
        var boxes = new Dictionary<string, ExitBox>(StringComparer.Ordinal);
        var hits = ParseHits(bytes) ?? [];
        for (var i = 0; i < hits.Count; i++)
        {
            var record = bytes.Slice(First + (i * HitSize), HitSize);
            var across = Single(record, HitExtentAt) * Single(record, HitScaleAt);
            var depth = Single(record, HitExtentAt + 4) * Single(record, HitScaleAt + 4);
            var turn = Single(record, HitTurnAt);
            boxes.TryAdd(hits[i].Name, float.IsFinite(across) && float.IsFinite(depth) && float.IsFinite(turn)
                ? new(Math.Abs(across), Math.Abs(depth), turn)
                : default);
        }
        return boxes;

        static float Single(ReadOnlySpan<byte> record, int at) => BinaryPrimitives.ReadSingleLittleEndian(record[at..]);
    }

    /// <summary>Each volume's row (its script function and flags) by volume name in a <c>.hittbl</c> file, or null when
    /// the bytes aren't one: <c>HITTBL</c>, the count at <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from
    /// <c>+0x10</c>; rows with no volume name are unused.</summary>
    public static IReadOnlyDictionary<string, HitRow>? ParseTable(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes[..TableMagic.Length].SequenceEqual(TableMagic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[RowCountAt..]);
        if (count > (uint)(bytes.Length - First) / RowSize)
        {
            return null;
        }
        var rows = new Dictionary<string, HitRow>(StringComparer.Ordinal);
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var volume = Name(row.Slice(RowVolumeAt, RowNameSize));
            var function = Name(row.Slice(RowFunctionAt, RowNameSize));
            if (volume.Length > 0 && function.Length > 0)
            {
                rows.TryAdd(volume, new(function, FlagAt(row, RowRequiresAt), FlagAt(row, RowDoneAt),
                    FlagAt(row, RowKindAt)));
            }
        }
        return rows;
    }

    /// <summary>Each named volume's prompt label in a <c>.hittbl</c> file (#687), as the label's MD5 in 32 upper-case hex
    /// digits at row <c>+0x0</c>, or null when the bytes aren't one. Rows whose hash is all zeros or the empty string's
    /// have no label. On game build 548ddc95… (Steam build 18330018) the labels are <c>AccessPointName.msg</c>'s and
    /// <c>MapName.msg</c>'s (docs/findings/field-examine-points-name-things-to-examine.md).</summary>
    public static IReadOnlyDictionary<string, string>? ParseLabels(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes[..TableMagic.Length].SequenceEqual(TableMagic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[RowCountAt..]);
        if (count > (uint)(bytes.Length - First) / RowSize)
        {
            return null;
        }
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var volume = Name(row.Slice(RowVolumeAt, RowNameSize));
            var hash = Convert.ToHexString(row[..LabelSize]);
            if (volume.Length > 0 && hash != NoLabel && row[..LabelSize].ContainsAnyExcept((byte)0))
            {
                labels.TryAdd(volume, hash);
            }
        }
        return labels;
    }

    /// <summary>The volumes whose function loads a map, in the <paramref name="hits"/>' order; with
    /// <paramref name="direct"/>, the calls functions make themselves, the others are <see cref="FieldExit.Shared"/>.
    /// </summary>
    public static IReadOnlyList<FieldExit> Join(
        IEnumerable<(string Name, float X, float Y, float Z)> hits, IReadOnlyDictionary<string, HitRow> rows,
        IReadOnlyDictionary<string, MapCall> calls, IReadOnlyDictionary<string, MapCall>? direct = null)
    {
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(calls);
        return [.. hits.Where(hit => rows.TryGetValue(hit.Name, out var row) && calls.ContainsKey(row.Function))
            .Select(hit => (Hit: hit, Row: rows[hit.Name]))
            .Select(pair => new FieldExit(pair.Hit.Name, pair.Hit.X, pair.Hit.Y, pair.Hit.Z, calls[pair.Row.Function],
                pair.Row.Requires, pair.Row.Done, direct is not null && !direct.ContainsKey(pair.Row.Function)))];
    }

    /// <summary>Whether <paramref name="exit"/> can fire now by the story flags <paramref name="flag"/> reads: its
    /// needed flag on and its done flag off. A flag that can't be read (null) doesn't shut it.</summary>
    public static bool IsOpen(FieldExit exit, Func<int, bool?> flag) => IsOpen(exit.Requires, exit.Done, flag);

    /// <summary>Whether a volume needing <paramref name="requires"/> on and <paramref name="done"/> off (null for none)
    /// can fire now, as <see cref="IsOpen(FieldExit, Func{int, bool?})"/>.</summary>
    public static bool IsOpen(int? requires, int? done, Func<int, bool?> flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return (requires is not { } needed || flag(needed) != false) && (done is not { } set || flag(set) != true);
    }

    /// <summary>The exit that leads on from map <paramref name="map"/>, for a player at <paramref name="x"/>,
    /// <paramref name="z"/>, among the open exits to another map
    /// (<see cref="IsOpen(FieldExit, Func{int, bool?})"/>, all of them without <paramref name="flag"/>): the nearest
    /// whose map <paramref name="toward"/> says holds the objective, else, when they all go to one map, the nearest;
    /// otherwise none. A <see cref="FieldExit.Shared"/> exit counts only with <paramref name="toward"/> (#2023): a
    /// dungeon map's only one is often the way back, as f_0151_008's is. A travel graph across fields isn't possible from these files: most fields leave by doors, whose
    /// destinations aren't here.</summary>
    public static FieldExit? LeadingOn(
        IEnumerable<FieldExit> exits, int map, float x, float z, Func<int, bool?>? flag = null, Func<int, bool>? toward = null)
    {
        ArgumentNullException.ThrowIfNull(exits);
        var away = exits.Where(exit => exit.To.Map != map && (flag is null || IsOpen(exit, flag))).ToList();
        List<FieldExit> leading = toward is null ? [] : [.. away.Where(exit => toward(exit.To.Map))];
        if (leading.Count == 0)
        {
            away.RemoveAll(exit => exit.Shared);
            if (away.Count == 0 || away.Any(exit => exit.To.Map != away[0].To.Map))
            {
                return null;
            }
            leading = away;
        }
        return leading.MinBy(exit => ((exit.X - x) * (exit.X - x)) + ((exit.Z - z) * (exit.Z - z)));
    }

    /// <summary>The exits as the log writes them: <c>collision_002->151/0@(9409,2300,-19199)</c>, with each flag
    /// and its state and whether the exit is open when <paramref name="flag"/> is given, as
    /// <c>[need 0x1168=1 done 0x1929=0 open]</c>; space-separated, or <c>none</c>.</summary>
    public static string Describe(IEnumerable<FieldExit> exits, Func<int, bool?>? flag = null)
    {
        ArgumentNullException.ThrowIfNull(exits);
        var text = string.Join(' ', exits.Select(exit => string.Create(CultureInfo.InvariantCulture,
            $"{exit.Volume}->{exit.To.Map}/{exit.To.Position}@({exit.X:0},{exit.Y:0},{exit.Z:0}){Flags(exit, flag)}")));
        return text.Length == 0 ? "none" : text;
    }

    private static string Flags(FieldExit exit, Func<int, bool?>? flag)
    {
        if (flag is null || (exit.Requires is null && exit.Done is null))
        {
            return "";
        }
        string State(string what, int at) => string.Create(CultureInfo.InvariantCulture,
            $"{what} 0x{at:x}={flag(at) switch { true => "1", false => "0", null => "?" }} ");
        var needs = exit.Requires is { } needed ? State("need", needed) : "";
        var done = exit.Done is { } set ? State("done", set) : "";
        return $"[{needs}{done}{(IsOpen(exit, flag) ? "open" : "shut")}]";
    }

    private static int? FlagAt(ReadOnlySpan<byte> row, int at) =>
        BinaryPrimitives.ReadUInt16LittleEndian(row[at..]) is var value and not NoFlag ? value : null;

    private static string Layout(int a, int b, string extension) => string.Create(CultureInfo.InvariantCulture,
        $"COMMON/field/source/layout/collision/{MapIconPoints.FieldName(a, b)}.{extension}");

    private static string Name(ReadOnlySpan<byte> field)
    {
        var end = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
    }
}

/// <summary>What the objective key takes from a field's collision files: its exits (#1215) and the volumes that set a
/// dungeon mission flag (#2022).</summary>
public sealed record FieldScripts(IReadOnlyList<FieldExit> Exits, IReadOnlyList<DungeonStage> Stages)
{
    /// <summary>A field without the files.</summary>
    public static FieldScripts None { get; } = new([], []);
}

/// <summary>Each field's script-hit exits (#1215) and dungeon stages (#2022), read from the archive on the thread pool the first time a field is
/// asked for, and kept, as <see cref="MapIconPointSource"/> does. A field with none of the three files has no exits.
/// Thread-safe.</summary>
public sealed class FieldExitSource
{
    private readonly Func<string, int, byte[]?> read;
    private readonly Action<string> log;
    private readonly Func<Func<FieldScripts?>, Task<FieldScripts?>> run;
    private readonly ConcurrentDictionary<(int A, int B), Task<FieldScripts?>> fields = new();

    /// <summary>A source that reads each file through <paramref name="read"/> (the archive path and the largest size to
    /// its bytes, or null when it has none), writes a line per field read to <paramref name="log"/>, and runs each read
    /// with <paramref name="run"/> (on the thread pool unless given).</summary>
    public FieldExitSource(
        Func<string, int, byte[]?> read, Action<string> log,
        Func<Func<FieldScripts?>, Task<FieldScripts?>>? run = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(log);
        this.read = read;
        this.log = log;
        this.run = run ?? Task.Run;
    }

    /// <summary>A source over the archive <paramref name="open"/> opens read-only, once per file, each read on
    /// <paramref name="background"/> (the thread pool unless given, #1871).</summary>
    public static FieldExitSource FromArchive(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        return new((path, max) =>
        {
            using var archive = open();
            return CpkArchive.ReadFile(archive, path, max);
        }, log, BackgroundRun.On<FieldScripts?>(background ?? TaskScheduler.Default));
    }

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s exits once read, starting the read on the first ask; null while it
    /// runs, and when it failed (said once in the log).</summary>
    public IReadOnlyList<FieldExit>? For(int a, int b) => Read(a, b)?.Exits;

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s volumes that set a dungeon mission flag (#2022), as
    /// <see cref="For"/> gives its exits.</summary>
    public IReadOnlyList<DungeonStage>? Stages(int a, int b) => Read(a, b)?.Stages;

    private FieldScripts? Read(int a, int b)
    {
        var task = fields.GetOrAdd((a, b), field => run(() => Load(field.A, field.B)));
        return task.IsCompletedSuccessfully ? task.Result : null;
    }

    /// <summary>Whether field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s read has been asked for and is still running.</summary>
    public bool Loading(int a, int b) => fields.TryGetValue((a, b), out var task) && !task.IsCompleted;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the field without exits; it must not reach the game.")]
    private FieldScripts? Load(int a, int b)
    {
        var name = MapIconPoints.FieldName(a, b);
        var started = StepTimer.Start();
        try
        {
            var hitBytes = read(FieldExits.HitPath(a, b), FieldExits.MaxLayoutSize);
            var tableBytes = read(FieldExits.TablePath(a, b), FieldExits.MaxLayoutSize);
            var scriptBytes = read(FieldExits.ScriptPath(a, b), SquirrelMapCalls.MaxFileSize);
            if (hitBytes is null || tableBytes is null || scriptBytes is null)
            {
                log($"objective: {name}: 0 exits (no file)");
                return FieldScripts.None;
            }
            var hits = FieldExits.ParseHits(hitBytes);
            var table = FieldExits.ParseTable(tableBytes);
            var functions = SquirrelScript.Read(scriptBytes);
            if (hits is null || table is null || functions is null)
            {
                log($"objective: {name}: exits unreadable ({(hits is null ? "hit " : "")}{(table is null ? "table " : "")}{(functions is null ? "script" : "")})");
                return null;
            }
            // Through the script's own functions too (#2023): f_0153_002's w_2 loads map 158 by one.
            var boxes = FieldExits.ParseBoxes(hitBytes);
            IReadOnlyList<FieldExit> exits =
            [
                .. FieldExits.Join(hits, table, HelperMapCalls.From(functions), SquirrelMapCalls.Direct(functions))
                    .Select(exit => exit with { Box = boxes.GetValueOrDefault(exit.Volume) }),
            ];
            log(string.Create(CultureInfo.InvariantCulture,
                $"objective: {name}: {exits.Count} exits {FieldExits.Describe(exits)} {StepTimer.Took(started)}"));
            return new(exits, DungeonStages.Join(hits, table, DungeonStages.Setters(functions)));
        }
        catch (Exception e)
        {
            log($"objective: {name}: can't read the exits: {e.GetType().Name}");
            return null;
        }
    }
}
