using System.Text;
using Metaphor.Core;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>How much of a map the tool read: every file it found parsed, some didn't (or the field has no
/// <c>.NAV</c>), or nothing usable.</summary>
public enum MapStatus
{
    /// <summary>Every file found was read and parsed.</summary>
    Parsed,

    /// <summary>Some files were missing, packed or didn't parse; the rest is in the field's file.</summary>
    Partial,

    /// <summary>Nothing usable: no field, or no file of it could be read.</summary>
    Failed,

    /// <summary>Only a scene <c>.layout</c>, the stage an event plays on: no ground, so no field file, but not a field
    /// with nothing (#2202, docs/findings/world-model-failed-maps-static.md).</summary>
    SceneStage,
}

/// <summary>A map id's row in the world model's index: its field (null when <c>MapData.bin</c> names none), its
/// status and why it isn't <see cref="MapStatus.Parsed"/>.</summary>
public sealed record MapEntry(int Map, string? Field, MapStatus Status, IReadOnlyList<string> Reasons);

/// <summary>The world model (#1869): one geometry file per field under <see cref="Folder"/>, each with the format and
/// game build, and an index giving every map id of <c>MapData.bin</c> its field and status. Built in one pass over the
/// archive (docs/findings/world-model-static.md).</summary>
public static class WorldModel
{
    /// <summary>The format of the field files; a change a reader must know about bumps it.</summary>
    public const int Format = 2;

    /// <summary>The index's format: 3 since #2202 added the <c>scene-stage</c> status, which has no field file either.
    /// </summary>
    public const int IndexFormat = 3;

    /// <summary>Where the files go, from the repository root.</summary>
    public const string Folder = "data/fields/maps";

    /// <summary>The index's file name.</summary>
    public const string IndexName = "index.json";

    /// <summary>A scene stage's reason.</summary>
    public const string SceneOnly = "no .NAV or layout files, only a scene .layout";

    /// <summary>The source line the files carry.</summary>
    public const string Source = "tools/Metaphor.FieldGeometry --all, docs/findings/world-model-static.md";

    /// <summary>The distinct fields <paramref name="maps"/> names, in file order.</summary>
    public static IReadOnlyList<(int A, int B)> FieldsOf(NavMapFiles maps)
    {
        ArgumentNullException.ThrowIfNull(maps);
        return [.. Enumerable.Range(0, maps.Count).Select(maps.FileOf).OfType<(int A, int B)>().Distinct().Order()];
    }

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s status from how its files came out of the archive
    /// (<paramref name="lookup"/>) and whether they parse. A missing optional file is no reason; a missing <c>.NAV</c>
    /// is, since the field then has no ground.</summary>
    public static (MapStatus Status, IReadOnlyList<string> Reasons) Check(int a, int b, Func<string, CpkFile> lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        var reasons = new List<string>();
        var usable = 0;
        var nav = lookup(FieldGeometryBuilder.NavPath(a, b));
        if (nav.Status == CpkFileStatus.Read && nav.Bytes is { } navBytes)
        {
            if (NavMeshFile.Parse(navBytes) is null)
            {
                reasons.Add(".NAV cells unparsed");
            }
            else
            {
                usable++;
                if (NavSourceMesh.Parse(navBytes) is null)
                {
                    reasons.Add(".NAV triangle mesh unparsed");
                }
            }
        }
        else
        {
            reasons.Add(nav.Status == CpkFileStatus.NotFound ? "no .NAV" : $".NAV {Word(nav.Status)}");
        }
        foreach (var (label, path, parses) in Layouts(a, b))
        {
            var file = lookup(path);
            if (file.Status == CpkFileStatus.NotFound)
            {
                continue;
            }
            if (file.Status != CpkFileStatus.Read || file.Bytes is not { } bytes)
            {
                reasons.Add($"{label} {Word(file.Status)}");
            }
            else if (!parses(bytes))
            {
                reasons.Add($"{label} unparsed");
            }
            else if (path != DoorPlaces.ScenePath(a, b) && path != ActionTable.SpotsPath(a, b))
            {
                // A scene layout alone places props and doors on no ground, and action spots alone join none, so neither
                // makes the field usable.
                usable++;
            }
        }
        if (usable == 0 && reasons is ["no .NAV"])
        {
            // Nothing of the field's own: a scene layout (doors, props) alone is an event's stage, else it has nothing.
            return lookup(DoorPlaces.ScenePath(a, b)).Status == CpkFileStatus.NotFound
                ? (MapStatus.Failed, ["no files"])
                : (MapStatus.SceneStage, [SceneOnly]);
        }
        var status = usable == 0 ? MapStatus.Failed : reasons.Count > 0 ? MapStatus.Partial : MapStatus.Parsed;
        return (status, reasons);
    }

    /// <summary>Every map id of <paramref name="maps"/> with its field's status from <paramref name="fields"/>; a map
    /// whose row names no field, or a field missing from <paramref name="fields"/>, is failed with the reason.</summary>
    public static IReadOnlyList<MapEntry> Index(NavMapFiles maps,
        IReadOnlyDictionary<(int A, int B), (MapStatus Status, IReadOnlyList<string> Reasons)> fields)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(fields);
        return [.. Enumerable.Range(0, maps.Count).Select(m => maps.FileOf(m) is not { } f
            ? new MapEntry(m, null, MapStatus.Failed, ["MapData.bin names no field"])
            : fields.TryGetValue(f, out var s)
                ? new MapEntry(m, MapIconPoints.FieldName(f.A, f.B), s.Status, s.Reasons)
                : new MapEntry(m, MapIconPoints.FieldName(f.A, f.B), MapStatus.Failed, ["not built"]))];
    }

    /// <summary>Builds every field <c>MapData.bin</c> names, in one pass through <paramref name="archive"/>: each
    /// field's file goes to <paramref name="write"/> (file name, JSON), then the index, which it returns. A field that
    /// throws while building is failed with the exception's kind; <paramref name="log"/> gets a line per field.
    /// Null when the map table can't be read.</summary>
    public static IReadOnlyList<MapEntry>? Generate(ArchiveCache archive, Action<string, string> write,
        Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(log);
        if (archive.Read(NavMapFiles.ArchivePath) is not { } table || NavMapFiles.Parse(table) is not { } maps)
        {
            return null;
        }
        // The examine prompts' labels tell an examine point from a trigger; without them no volume is one.
        var points = archive.Read(InteractablesBuilder.PointNamesPath) is { } names
            ? InteractablesBuilder.PointLabels(new UTF8Encoding(false).GetString(names))
            : null;
        var markers = MarkerSource.Read(archive.Read);
        var statuses = new Dictionary<(int A, int B), (MapStatus Status, IReadOnlyList<string> Reasons)>();
        foreach (var (a, b) in FieldsOf(maps))
        {
            var name = MapIconPoints.FieldName(a, b);
            archive.Prefetch([.. FieldGeometryBuilder.PathsOf(a, b), .. PlacedObjects.PathsOf(a, b),
                .. markers?.PathsOf(a, b) ?? []]);
            var (status, reasons) = Check(a, b, archive.Lookup);
            if (HasFile(status))
            {
                try
                {
                    write(FileName(name), WriteField(FieldGeometryBuilder.Build(a, b, archive.Read, maps, points, markers)));
                }
                // Any fault of one field's bytes fails that field, not the pass; running out of memory still stops it.
                catch (Exception e) when (e is not (OutOfMemoryException or IOException))
                {
                    (status, reasons) = (MapStatus.Failed, [$"build threw {e.GetType().Name}"]);
                }
            }
            statuses[(a, b)] = (status, reasons);
            log($"{name}: {StatusName(status)}{(reasons.Count == 0 ? "" : " (" + string.Join("; ", reasons) + ")")}");
            archive.Forget();
        }
        var entries = Index(maps, statuses);
        write(IndexName, WriteIndex(entries));
        return entries;
    }

    /// <summary>The index's JSON: format, build, then a line per map.</summary>
    public static string WriteIndex(IReadOnlyList<MapEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(GeometryJson.Int(IndexFormat)).Append(",\n  \"build\": ")
            .Append(GeometryJson.Str(GeometryJson.Build)).Append(",\n  \"source\": ").Append(GeometryJson.Str(Source))
            .Append(",\n  \"maps\": [");
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\"map\": ").Append(GeometryJson.Int(e.Map))
                .Append(", \"field\": ").Append(GeometryJson.OptStr(e.Field)).Append(", \"status\": ")
                .Append(GeometryJson.Str(StatusName(e.Status))).Append(", \"reasons\": [")
                .Append(string.Join(", ", e.Reasons.Select(GeometryJson.Str))).Append("]}");
        }
        text.Append(entries.Count == 0 ? "]\n}\n" : "\n  ]\n}\n");
        return text.ToString();
    }

    /// <summary>One field's file: the format, build and source, and a <c>fields</c> list of that one field, so every
    /// reader of the older one-file-a-chapter shape reads it unchanged.</summary>
    public static string WriteField(FieldGeometryData field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return GeometryJson.Write([field], Format, Source);
    }

    /// <summary>A status as the index writes it: <c>parsed</c>, <c>partial</c>, <c>failed</c> or <c>scene-stage</c>.
    /// </summary>
    public static string StatusName(MapStatus status) =>
        status == MapStatus.SceneStage ? "scene-stage" : status.ToString().ToLowerInvariant();

    /// <summary>Whether a field of <paramref name="status"/> has a field file: parsed and partial ones do.</summary>
    public static bool HasFile(MapStatus status) => status is MapStatus.Parsed or MapStatus.Partial;

    /// <summary>Whether the index's status name <paramref name="status"/> is one with a field file.</summary>
    public static bool HasFile(string? status) => status is "parsed" or "partial";

    /// <summary>The file name of field <paramref name="name"/>'s data.</summary>
    public static string FileName(string name) => name + ".json";

    // The layout files the builder reads besides the .NAV, each with its parser's yes-or-no.
    private static IEnumerable<(string Label, string Path, Func<byte[], bool> Parses)> Layouts(int a, int b) =>
    [
        (".hit", FieldExits.HitPath(a, b), x => LayoutRecords.Parse(x, "COL") is not null),
        (".hittbl", FieldExits.TablePath(a, b), x => FieldExits.ParseTable(x) is not null),
        ("field script", FieldExits.ScriptPath(a, b), x => SquirrelMapCalls.ParseThroughWrappers(x) is not null),
        (".pos", FieldGeometryBuilder.PosPath(a, b), x => LayoutRecords.Parse(x, "POS") is not null),
        (".doortbl", FieldGeometryBuilder.DoorPath(a, b), x => DoorTable.Parse(x) is not null),
        ("door script", FieldGeometryBuilder.DoorScriptPath(a, b), x => SquirrelMapCalls.ParseThroughWrappers(x) is not null),
        // Where the doors stand (DoorPlaces); its prefabs are read only for the doors it names.
        ("scene .layout", DoorPlaces.ScenePath(a, b), x => LayoutScene.Parse(x) is not null),
        (".act", ActionTable.SpotsPath(a, b), x => LayoutRecords.Parse(x, "ACT") is not null),
        // The placed objects' files (PlacedObjects).
        .. PlacedObjects.Files.Select(f =>
            (f.Label, f.Path(a, b), (Func<byte[], bool>)(x => LayoutRecords.Parse(x, f.Magic) is not null))),
        (".npctbl", NpcTable.Path(a, b), x => NpcTable.Parse(x) is not null),
    ];

    private static string Word(CpkFileStatus status) => status switch
    {
        CpkFileStatus.Packed => "packed",
        CpkFileStatus.TooBig => "over the size limit",
        CpkFileStatus.NotFound => "missing",
        _ => "unreadable",
    };
}
