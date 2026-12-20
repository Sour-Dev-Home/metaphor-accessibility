using System.Globalization;
using System.Text;
using System.Text.Json;
using Metaphor.Core;

namespace Metaphor.TravelNetwork;

/// <summary>Builds every region's travel network (#2195) and writes one file per region and an index.</summary>
public static class TravelNetworkCommand
{
    /// <summary>Where the files go by default.</summary>
    public const string Folder = "data/travel";

    /// <summary>The world model's index (#1869), for each map id's field.</summary>
    public const string MapIndex = "data/fields/maps/index.json";

    /// <summary>The fields of released chapters.</summary>
    public const string ReleasedFields = "data/fields/released-fields.txt";

    /// <summary>The regions whose tables the exe names (<c>COMMON/ui/worldmap/TownmapPathData_&lt;region&gt;_</c>,
    /// docs/findings/travel-map-route-select-and-days-static.md).</summary>
    public static readonly IReadOnlyList<string> Regions = ["Grand", "Martyra", "Brilhaven", "Virga", "Altavely", "Intercity"];

    /// <summary>The rows of the fast travel list, which the exe loads by this name (<c>0x8994a0</c>,
    /// docs/findings/travel-network-static.md#fast-travel).</summary>
    public const string FastTravelPath = "COMMON/init/data/MapShortcut.bin";

    /// <summary>Regions with tables in the archive that the exe names no prefix for, so it never loads them.</summary>
    public static readonly IReadOnlyList<string> Unused = ["Amaurot", "Mount", "Paran"];

    private const string Usage =
        "usage: travel-network <cpk> [--out-dir <folder>]\n" +
        "  reads COMMON/ui/worldmap/TownmapPathData_<region>_point.bin and _path.bin and COMMON/init/data/MapShortcut.bin,\n" +
        "  and writes <region>.json, fast-travel.json and index.json to data/travel by default; map ids are resolved through data/fields/maps/index.json and\n" +
        "  data/fields/released-fields.txt; the archive is named by file name only, such as base.cpk, and found\n" +
        "  beside METAPHOR_GAME_EXE";

    private const int MaxFileSize = 1024 * 1024;

    /// <summary>Runs the command; 0 done, 1 a table or the map index couldn't be read, 2 a usage error.</summary>
    public static int Run(IReadOnlyList<string> args, Func<string, string?> environment, TextWriter output,
        TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string? outDir = null;
        string? cpk = null;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "--out-dir" && i + 1 < args.Count)
            {
                outDir = args[++i];
            }
            else if (cpk is null && !args[i].StartsWith("--", StringComparison.Ordinal))
            {
                cpk = args[i];
            }
            else
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        if (cpk is null || ArchivePath(cpk, environment) is not { } archivePath)
        {
            error.WriteLine(Usage);
            return 2;
        }
        if (!File.Exists(MapIndex) || !File.Exists(ReleasedFields))
        {
            error.WriteLine($"run from the repository root: {MapIndex} and {ReleasedFields} are needed");
            return 1;
        }
        var fields = FieldsByMap(File.ReadAllText(MapIndex));
        var released = File.ReadAllLines(ReleasedFields).Select(l => l.Trim()).Where(l => l.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        using var archive = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var paths = Regions.SelectMany(r => new[] { PointPath(r), PathPath(r) }).Append(FastTravelPath).ToList();
        var files = CpkArchive.LookupMany(archive, paths, MaxFileSize);
        var folder = outDir ?? Folder;
        Directory.CreateDirectory(folder);
        var index = Generate(p => files[p].Bytes, m => fields.GetValueOrDefault(m), released.Contains,
            (name, json) => File.WriteAllText(Path.Combine(folder, name), json, new UTF8Encoding(false)));
        foreach (var e in index.Regions)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{e.Region}: {e.Status}{(e.Reason is null ? "" : " (" + e.Reason + ")")}, {e.Destinations} destinations, {e.Routes} routes"));
        }
        var fast = index.FastTravel;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"fast travel: {fast.Status}{(fast.Reason is null ? "" : " (" + fast.Reason + ")")}, {fast.Points} points"));
        return index.Regions.Any(e => e.Status == "failed") || fast.Status == "failed" ? 1 : 0;
    }

    /// <summary>Builds each of <see cref="Regions"/> and the fast travel list from the tables <paramref name="read"/>
    /// gives, writes their files and then the index through <paramref name="write"/> (name, JSON), and returns the
    /// index.</summary>
    public static TravelIndex Generate(Func<string, byte[]?> read, Func<int, string?> fieldOf,
        Func<string, bool> released, Action<string, string> write)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        var entries = new List<TravelIndexEntry>();
        foreach (var name in Regions)
        {
            var points = read(PointPath(name)) is { } p ? CellTable.Parse(p) : null;
            var paths = read(PathPath(name)) is { } q ? CellTable.Parse(q) : null;
            if (points is null || paths is null)
            {
                entries.Add(new(name, "failed", "a table is missing or doesn't parse", 0, 0));
                continue;
            }
            if (TravelRegionBuilder.Build(name, points, paths, fieldOf, released) is not { } region)
            {
                entries.Add(new(name, "failed",
                    string.Create(CultureInfo.InvariantCulture, $"unexpected columns: {points.Columns} and {paths.Columns}"), 0, 0));
                continue;
            }
            write(TravelNetworkJson.FileName(name), TravelNetworkJson.Region(region));
            entries.Add(new(name, "parsed", null, region.Destinations.Count, region.Routes.Count));
        }
        entries.AddRange(Unused.Select(name => new TravelIndexEntry(name, "unused", "the exe names no table prefix for it", 0, 0)));
        FastTravelIndexEntry fast;
        if (read(FastTravelPath) is { } table && FastTravelTable.Parse(table, fieldOf, released) is { } shortcuts)
        {
            write(TravelNetworkJson.FastTravelFile, TravelNetworkJson.FastTravel(shortcuts));
            fast = new("parsed", null, shortcuts.Count);
        }
        else
        {
            fast = new("failed", "the table is missing or doesn't parse", 0);
        }
        var index = new TravelIndex(entries, fast);
        write("index.json", TravelNetworkJson.Index(index));
        return index;
    }

    /// <summary>Each map id's field from the world model's index JSON.</summary>
    public static IReadOnlyDictionary<int, string> FieldsByMap(string indexJson)
    {
        using var doc = JsonDocument.Parse(indexJson);
        var fields = new Dictionary<int, string>();
        foreach (var map in doc.RootElement.GetProperty("maps").EnumerateArray())
        {
            if (map.GetProperty("field").ValueKind == JsonValueKind.String)
            {
                fields[map.GetProperty("map").GetInt32()] = map.GetProperty("field").GetString()!;
            }
        }
        return fields;
    }

    /// <summary>The point table of <paramref name="region"/> in the archive.</summary>
    public static string PointPath(string region) => $"COMMON/ui/worldmap/TownmapPathData_{region}_point.bin";

    /// <summary>The path table of <paramref name="region"/> in the archive.</summary>
    public static string PathPath(string region) => $"COMMON/ui/worldmap/TownmapPathData_{region}_path.bin";

    // The archive beside the game exe, as Metaphor.CpkExtract finds it; null for a name with a folder in it.
    private static string? ArchivePath(string name, Func<string, string?> environment)
    {
        if (name != Path.GetFileName(name) || !name.EndsWith(".cpk", StringComparison.OrdinalIgnoreCase) ||
            environment("METAPHOR_GAME_EXE") is not { Length: > 0 } exe ||
            Path.GetDirectoryName(Path.GetFullPath(exe)) is not { } folder)
        {
            return null;
        }
        var file = Path.Combine(folder, name);
        return File.Exists(file) ? file : null;
    }
}
