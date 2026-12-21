using System.Globalization;
using System.Text.RegularExpressions;
using Metaphor.Core;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldGeometry;

/// <summary>The field geometry tool's command line: the archive, the fields, and where to write.</summary>
public static partial class FieldGeometryCommand
{
    public const string Usage =
        "usage: field-geometry <cpk> <f_aaaa_bbb>... [--out <file.json>] [--interactables <file.json>]\n" +
        "         [--trail <message-log.txt>]\n" +
        "       field-geometry <cpk> --all [--out-dir <folder>]\n" +
        "  --all writes every field MapData.bin names and an index of every map (#1869), to data/fields/maps by default,\n" +
        "  then the guidance report;\n" +
        "       field-geometry --guidance-report [--check] [--waypoints <file>]\n" +
        "  --guidance-report writes data/fields/guidance-report.json from the repo's files, likely guidance problems (#1869)\n" +
        "  and each quest's giver and target on the walk data (#2241);\n" +
        "       field-geometry --collision <cpk> [--spot <field> <x> <y> <z>]...\n" +
        "  --collision counts the released fields' .COL meshes against their walk cells (#2461);\n" +
        "       field-geometry <cpk> --objective-routes <first>-<last> [<f_aaaa_bbb>...] [--no-waypoints] [--out <file.md>]\n" +
        "  --objective-routes checks the objective key's target and its route for those rows (#652), from the repo root;\n" +
        "  with fields named, it checks those fields at every row, a line per run of rows with the same answer (#1097);\n" +
        "  --no-waypoints checks the same fields as if waypoints.json had none;\n" +
        "  the archive is named by file name only, such as base.cpk, and found beside METAPHOR_GAME_EXE;\n" +
        "  --trail prints how a dev session's pickup, sonar and mark lines match the interactables\n" +
        "       field-geometry --check-world [--released]\n" +
        "  --check-world lists where the world model's files disagree, then its objects by kind (#1869), from the repo root\n" +
        "       field-geometry --chapter-score <chapter>\n" +
        "  --chapter-score scores the world model against every waypoint and the chapter's area descriptions (#1869), from the repo root\n" +
        "       field-geometry <cpk> --check-icons [--released]\n" +
        "  --check-icons puts each field's minimap icons in the world and names the nearest model feature (#1869), from the repo root\n" +
        "       field-geometry --field-enemies <cpk> [--check]\n" +
        "  --field-enemies writes (or checks) data/fields/field-enemies.json: the released fields' enemy spawns, sight,\n" +
        "  encounters, levels and weaknesses (#2193), from the repo root\n" +
        "       field-geometry --ambient <cpk> [--check]\n" +
        "  --ambient writes (or checks) data/fields/ambient/ambient.json: the released fields' fixed sound sources, placed\n" +
        "  models' sounds and crowd volumes (#2196), from the repo root\n" +
        "       field-geometry --mechanisms <cpk> [--check]\n" +
        "  --mechanisms writes (or checks) data/fields/mechanisms.json: the released fields' lifts, locks, switches,\n" +
        "  triggers, jumps and drops, and where their flags are set (#2192), from the repo root\n" +
        "       field-geometry --stealth <cpk> [--check]\n" +
        "  --stealth writes (or checks) data/fields/stealth-sections.json: the released fields' stealth sections and the\n" +
        "  story flags that bound them (#2144), from the repo root\n" +
        "       field-geometry --quests <cpk> [--check]\n" +
        "  --quests writes (or checks) data/quests/quests.json: every quest and bounty's giver, opening flags, deadline,\n" +
        "  target, rewards and the script calls that start and end it (#2194, #2241), from the repo root\n" +
        "       field-geometry --failed-maps <cpk> [--check]\n" +
        "  --failed-maps writes (or checks) data/fields/failed-maps.json: every map with no field file, what loads it and\n" +
        "  what that makes it (#2202), from the repo root\n" +
        "       field-geometry --script-dump <cpk> <script> <function>...\n" +
        "       field-geometry --script-calls <cpk> <name>[,<name>...] [<value>[,<value>...]]\n" +
        "  print a field script's functions by instruction, or every call by name (* for any) with one of those\n" +
        "  constant arguments, to the console only (#2186)";

    /// <summary>The largest file read from the archive (the desert's navmesh is about 31 MB).</summary>
    public const int MaxFileSize = 64 * 1024 * 1024;

    /// <summary>Runs the tool; returns 0 done, 1 a file couldn't be read, 2 a usage error.</summary>
    public static int Run(IReadOnlyList<string> args, Func<string, string?> environment, TextWriter output,
        TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args.Count > 0 && args[0] == "--check-world")
        {
            return WorldCheckRun.Run([.. args.Skip(1)], Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--guidance-report")
        {
            return GuidanceReportRun.Run([.. args.Skip(1)], Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--chapter-score")
        {
            return ChapterScore.RunFiles([.. args.Skip(1)], Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--bump-spots")
        {
            // The confirmed blocked-bump spots (#2198), from a player's log, for review.
            if (args is not ([_, _] or [_, _, "--out-dir", _]))
            {
                error.WriteLine(BumpSpotsRun.Usage);
                return 2;
            }
            return BumpSpotsRun.Run(args[1], Directory.GetCurrentDirectory(), args.Count == 4 ? args[3] : BumpSpotsRun.Folder, output, error);
        }
        if (args.Count > 1 && args[0] == "--field-enemies")
        {
            if (ArchivePath(args[1], environment) is not { } enemyArchive)
            {
                error.WriteLine(Usage);
                return 2;
            }
            using var enemyStream = new FileStream(enemyArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return FieldEnemiesRun.Run([.. args.Skip(2)], p => CpkArchive.ReadFile(enemyStream, p, MaxFileSize),
                Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--ambient")
        {
            if (args.Count < 2 || ArchivePath(args[1], environment) is not { } ambientArchive)
            {
                error.WriteLine(FieldAmbienceRun.Usage);
                return 2;
            }
            using var ambientStream = new FileStream(ambientArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return FieldAmbienceRun.Run([.. args.Skip(2)], p => CpkArchive.ReadFile(ambientStream, p, MaxFileSize),
                Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--mechanisms")
        {
            // The dungeon mechanisms (#2192), over the world model's files and the fields' scripts.
            if (args.Count < 2 || ArchivePath(args[1], environment) is not { } mechanismArchive)
            {
                error.WriteLine(DungeonMechanismsRun.Usage);
                return 2;
            }
            using var mechanismStream = new FileStream(mechanismArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var scripts = (CpkArchive.List(mechanismStream) ?? []).Select(e => e.Path)
                .Where(p => p.EndsWith(".cnut", StringComparison.Ordinal)).ToList();
            return DungeonMechanismsRun.Run([.. args.Skip(2)], p => CpkArchive.ReadFile(mechanismStream, p, MaxFileSize),
                scripts, Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--stealth")
        {
            // The stealth sections (#2144), over the world model's files and the fields' collision scripts.
            if (args.Count < 2 || ArchivePath(args[1], environment) is not { } stealthArchive)
            {
                error.WriteLine(StealthSectionsRun.Usage);
                return 2;
            }
            using var stealthStream = new FileStream(stealthArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return StealthSectionsRun.Run([.. args.Skip(2)], p => CpkArchive.ReadFile(stealthStream, p, MaxFileSize),
                Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] is "--script-dump" or "--script-calls")
        {
            // A script's functions, or every call by name, printed for a finding to quote (#2186).
            if (args.Count < 2 || ArchivePath(args[1], environment) is not { } dumpArchive)
            {
                error.WriteLine(ScriptDumpRun.Usage);
                return 2;
            }
            using var dumpStream = new FileStream(dumpArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var dumpScripts = args[0] == "--script-calls" ? (CpkArchive.List(dumpStream) ?? []).Select(e => e.Path)
                .Where(p => p.EndsWith(".cnut", StringComparison.Ordinal)).ToList() : [];
            return ScriptDumpRun.Run(args[0], [.. args.Skip(2)], p => CpkArchive.ReadFile(dumpStream, p, MaxFileSize),
                dumpScripts, output, error);
        }
        if (args.Count > 0 && args[0] == "--quests")
        {
            // Quests and bounties (#2194), over the archive's tables and scripts and the world model's files.
            if (args.Count < 2 || ArchivePath(args[1], environment) is not { } questArchive)
            {
                error.WriteLine(QuestsRun.Usage);
                return 2;
            }
            using var questStream = new FileStream(questArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var questScripts = (CpkArchive.List(questStream) ?? []).Select(e => e.Path)
                .Where(p => p.EndsWith(".cnut", StringComparison.Ordinal)).ToList();
            return QuestsRun.Run([.. args.Skip(2)], p => CpkArchive.ReadFile(questStream, p, MaxFileSize),
                questScripts, Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--failed-maps")
        {
            // The maps with no field file (#2202), over every script and event timeline in the archive.
            if (args.Count < 2 || ArchivePath(args[1], environment) is not { } failedArchive)
            {
                error.WriteLine(FailedMapsRun.Usage);
                return 2;
            }
            using var failedStream = new FileStream(failedArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var failedPaths = (CpkArchive.List(failedStream) ?? []).Select(e => e.Path).ToList();
            return FailedMapsRun.Run([.. args.Skip(2)], p => CpkArchive.ReadFile(failedStream, p, MaxFileSize),
                failedPaths, Directory.GetCurrentDirectory(), output, error);
        }
        if (args.Count > 0 && args[0] == "--footprints")
        {
            // The props' footprints (#2189), a stage of its own over the world model's files.
            if (args is not ([_, _] or [_, _, "--out-dir", _]) || ArchivePath(args[1], environment) is not { } footprintArchive)
            {
                error.WriteLine(PropFootprintsRun.Usage);
                return 2;
            }
            using var footprintStream = new FileStream(footprintArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return PropFootprintsRun.Run(ArchiveCache.Of(footprintStream, MaxFileSize).Read, Directory.GetCurrentDirectory(),
                args.Count == 4 ? args[3] : PropFootprintsRun.Folder, output, error);
        }
        if (args.Count > 0 && args[0] == "--collision")
        {
            // The released fields' .COL meshes against their walk cells (#2461), counts only.
            if (args.Count < 2 || ArchivePath(args[1], environment) is not { } collisionArchive ||
                CollisionRun.Spots([.. args.Skip(2)]) is not { } spots)
            {
                error.WriteLine(CollisionRun.Usage);
                return 2;
            }
            using var collisionStream = new FileStream(collisionArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return CollisionRun.Run(ArchiveCache.Of(collisionStream, MaxFileSize).Read, Directory.GetCurrentDirectory(),
                spots, output, error);
        }
        if (args.Count > 0 && args[0] == "--edges")
        {
            // The released fields' ledges, stairs and water (#2197), a stage of its own over the archive.
            if (args is not ([_, _] or [_, _, "--out-dir", _]) || ArchivePath(args[1], environment) is not { } edgeArchive)
            {
                error.WriteLine(FieldEdgesRun.Usage);
                return 2;
            }
            using var edgeStream = new FileStream(edgeArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return FieldEdgesRun.Run(ArchiveCache.Of(edgeStream, MaxFileSize).Read, Directory.GetCurrentDirectory(),
                args.Count == 4 ? args[3] : FieldEdgesRun.Folder, output, error);
        }
        if (args.Count > 0 && args[0] == "--demo-levels")
        {
            // The "try it blind" demo's levels, traced from the hero maps (#2408).
            if (args is not ([_, _] or [_, _, "--out-dir", _]) || ArchivePath(args[1], environment) is not { } demoArchive)
            {
                error.WriteLine(DemoLevelsRun.Usage);
                return 2;
            }
            using var demoStream = new FileStream(demoArchive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return DemoLevelsRun.Run(ArchiveCache.Of(demoStream, MaxFileSize).Read, Directory.GetCurrentDirectory(),
                args.Count == 4 ? args[3] : DemoLevelsRun.Folder, output, error);
        }
        string? archiveName = null;
        string? outPath = null;
        string? interactablesPath = null;
        string? trailPath = null;
        (int First, int Last)? routeRows = null;
        var withWaypoints = true;
        var all = false;
        var icons = false;
        var released = false;
        string? outDir = null;
        var fields = new List<(int A, int B)>();
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "--out" && i + 1 < args.Count)
            {
                outPath = args[++i];
            }
            else if (args[i] == "--interactables" && i + 1 < args.Count)
            {
                interactablesPath = args[++i];
            }
            else if (args[i] == "--trail" && i + 1 < args.Count)
            {
                trailPath = args[++i];
            }
            else if (args[i] == "--objective-routes" && i + 1 < args.Count && ParseRows(args[++i]) is { } rows)
            {
                routeRows = rows;
            }
            else if (args[i] == "--no-waypoints")
            {
                withWaypoints = false;
            }
            else if (args[i] == "--all")
            {
                all = true;
            }
            else if (args[i] == "--check-icons")
            {
                icons = true;
            }
            else if (args[i] == "--released")
            {
                released = true;
            }
            else if (args[i] == "--out-dir" && i + 1 < args.Count)
            {
                outDir = args[++i];
            }
            else if (archiveName is null && !args[i].StartsWith("--", StringComparison.Ordinal))
            {
                archiveName = args[i];
            }
            else if (ParseField(args[i]) is { } field)
            {
                fields.Add(field);
            }
            else
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        if (archiveName is null || (fields.Count == 0 && routeRows is null && !all && !icons) ||
            (icons && (all || fields.Count > 0 || routeRows is not null ||
                (outPath ?? interactablesPath ?? trailPath ?? outDir) is not null)) ||
            (released && !icons) ||
            (!withWaypoints && routeRows is null) ||
            (all && (fields.Count > 0 || routeRows is not null || (outPath ?? interactablesPath ?? trailPath) is not null)) ||
            (outDir is not null && !all) || ArchivePath(archiveName, environment) is not { } archive)
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            using var stream = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (all)
            {
                return WorldModelRun.Run(ArchiveCache.Of(stream, MaxFileSize), outDir ?? WorldModel.Folder, output, error);
            }
            byte[]? Read(string path) => CpkArchive.ReadFile(stream, path, MaxFileSize);
            if (icons)
            {
                return IconCheck.Run(Read, Directory.GetCurrentDirectory(), released, output, error);
            }
            if (routeRows is { } range)
            {
                // The route check (#652) reads the shipped objective data from the repository root it runs in.
                var only = fields.Count == 0 ? null : fields.Select(f => Metaphor.Features.Field.MapIconPoints.FieldName(f.A, f.B)).ToList();
                var lines = ObjectiveRouteCheck.Run(Read,
                    () => new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite),
                    Path.Combine("data", "objectives"), range.First, range.Last, error.WriteLine, withWaypoints, only);
                var report = only is null ? ObjectiveRouteCheck.Render(lines) : ObjectiveRouteCheck.RenderByField(lines);
                if (outPath is null)
                {
                    output.Write(report);
                }
                else
                {
                    File.WriteAllText(outPath, report, new System.Text.UTF8Encoding(false));
                    output.WriteLine($"wrote {Path.GetFileName(outPath)}");
                }
                return 0;
            }
            var maps = Read(NavMapFiles.ArchivePath) is { } table ? NavMapFiles.Parse(table) : null;
            var built = fields.Select(f => FieldGeometryBuilder.Build(f.A, f.B, Read, maps)).ToList();
            var json = GeometryJson.Write(built);
            if (outPath is null)
            {
                output.Write(json);
            }
            else
            {
                File.WriteAllText(outPath, json, new System.Text.UTF8Encoding(false));
                output.WriteLine($"wrote {Path.GetFileName(outPath)}");
            }
            foreach (var f in built)
            {
                error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{f.Field}: {f.Areas.Count} areas, {f.Gaps.Count} gaps, {f.Volumes.Count} volumes, " +
                    $"{f.Arrivals.Count} arrivals, {f.Doors.Count} doors"));
            }
            if (interactablesPath is not null || trailPath is not null)
            {
                var things = Interactables(fields, Read);
                if (interactablesPath is not null)
                {
                    File.WriteAllText(interactablesPath, InteractablesJson.Write(things), new System.Text.UTF8Encoding(false));
                    output.WriteLine($"wrote {Path.GetFileName(interactablesPath)}");
                }
                foreach (var f in things)
                {
                    error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"{f.Field}: {f.Pickups.Count} pickups, {f.Chests.Count} chests, {f.Objects.Count} objects, " +
                        $"{f.Gimmicks.Count} gimmicks, {f.Examines.Count} labelled volumes"));
                }
                if (trailPath is not null)
                {
                    output.Write(InteractableTrail.Describe(InteractableTrail.Check(File.ReadLines(trailPath), things)));
                }
            }
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Only the exception's kind: its message can hold a local path.
            error.WriteLine($"could not read or write a file ({e.GetType().Name})");
            return 1;
        }
    }

    /// <summary>The <paramref name="fields"/>' interactables, with the gather table, the item tables and the examine
    /// prompts' labels read through <paramref name="read"/>; a table it can't read leaves its part null.</summary>
    public static IReadOnlyList<FieldInteractables> Interactables(IEnumerable<(int A, int B)> fields,
        Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(read);
        var gathers = read(GatherTable.Path) is { } table ? GatherTable.Parse(table) : null;
        var equipment = EquipmentTables.Paths.Select(read).ToList();
        var items = equipment.All(b => b is not null) &&
            EquipmentTables.Parse(equipment[0], equipment[1], equipment[2], equipment[3]) is { } gear &&
            read(ItemTables.ConsumablePath) is { } consumables && read(ItemTables.EventPath) is { } events
            ? ItemTables.Parse(gear, consumables, events)
            : null;
        var points = read(InteractablesBuilder.PointNamesPath) is { } names
            ? InteractablesBuilder.PointLabels(new System.Text.UTF8Encoding(false).GetString(names))
            : null;
        return [.. fields.Select(f => InteractablesBuilder.Build(f.A, f.B, read, gathers,
            items is null ? null : items.LabelHashOf, points))];
    }

    /// <summary>A row range such as <c>1-7</c>, or null when it isn't one (first above last, or not two numbers).</summary>
    public static (int First, int Last)? ParseRows(string text)
    {
        var parts = (text ?? "").Split('-');
        return parts.Length == 2 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var first) &&
            int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var last) && first >= 1 && first <= last
            ? (first, last)
            : null;
    }

    /// <summary>The numbers in a field name such as <c>f_0150_002</c>, or null when it isn't one.</summary>
    public static (int A, int B)? ParseField(string name)
    {
        var match = FieldName().Match(name ?? "");
        return match.Success
            ? (int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture))
            : null;
    }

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

    // [0-9], not \d: \d takes any Unicode digit, which int.Parse would then refuse.
    [GeneratedRegex(@"^f_([0-9]{4})_([0-9]{3})$")]
    private static partial Regex FieldName();
}
