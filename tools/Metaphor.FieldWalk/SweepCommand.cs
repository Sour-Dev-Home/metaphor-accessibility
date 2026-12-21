using System.Globalization;

namespace Metaphor.FieldWalk;

/// <summary>The dev tool's walks over real maps (#1871), from the repository's <c>data</c> folder and the game's archive
/// beside <c>METAPHOR_GAME_EXE</c>: <c>row &lt;n&gt;</c> walks one chapter 1 row and prints its summary;
/// <c>flag &lt;0x3c1b&gt;</c> walks one dungeon flag's stage (<see cref="StageWalks"/>);
/// <c>quest &lt;n&gt;</c> walks one quest dungeon's loop (<see cref="QuestDungeonWalks"/>);
/// <c>sweep</c> walks every row, dungeon flag and quest dungeon and routes every map, and writes the coverage table. Exit code 0 when the row was reached
/// or the sweep ran, 1 when the row wasn't, 2 for a bad command line or no game archive.</summary>
public static class SweepCommand
{
    /// <summary>The commands' usage.</summary>
    public const string Usage =
        "       Metaphor.FieldWalk row <n> [--player follow|route] [--transcript] [--events <story-events.json>] [--field <settings>] [--trace <dir>]\n" +
        "       Metaphor.FieldWalk flag <a walked dungeon flag, 0x3c0c on> --events <story-events.json> [--player follow|route] [--transcript] [--field <settings>] [--trace <dir>]\n" +
        "       Metaphor.FieldWalk quest <a side dungeon's quest or bounty> --events <story-events.json> [--player follow|route] [--transcript] [--field <settings>] [--trace <dir>]\n" +
        "       Metaphor.FieldWalk sweep [--player follow|route] [--rows-only] [--out <file.md>] [--events <story-events.json>] [--field <settings>] [--trace <dir>]\n" +
        "       Metaphor.FieldWalk similarity <sessions folder>\n" +
        "       Metaphor.FieldWalk needs --events <story-events.json> --out <data/fields/stage-needs.json>\n" +
        "       --trace: write each walk's steps and maps to <dir>, for tools/Metaphor.WalkView\n" +
        "       --field: the field settings a walk has on, such as routeCrossings,shutDoors; \"\" for the defaults";

    /// <summary>The settings file the walks of <paramref name="args"/> have: <c>--field</c>'s, or the sweep's.</summary>
    public static string SettingsOf(string[] args)
    {
        var at = Array.IndexOf(args, "--field");
        return at >= 0 && at + 1 < args.Length ? Sweep.SettingsWith(args[at + 1]) : Sweep.Settings;
    }

    /// <summary>Runs <paramref name="args"/>, reading the environment through <paramref name="environment"/>.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args is ["needs", ..] && (!args.Contains("--events") || !args.Contains("--out")))
        {
            return Fail(error);
        }
        if (args.Length > 0 && args[0] == "sweep" && !args.Contains("--events"))
        {
            // Without the story events, rows whose guidance rests on them read as unreachable: a quietly lower count.
            error.WriteLine("sweep needs --events <story-events.json> (make it with tools/Metaphor.StoryFlags --events); " +
                "without it rows 11-13 fail and the count reads 8 of 28, not 11 of 28");
            return 2;
        }
        if (DataFolder() is not { } data)
        {
            error.WriteLine("no data/objectives/row-setters.json here or above: run from the repository");
            return 2;
        }
        if (GameArchive.Find(environment) is not { } game)
        {
            error.WriteLine($"no {GameArchive.FileName} beside METAPHOR_GAME_EXE: a walk over real maps needs the game's archive");
            return 2;
        }
        if (args[0] == "similarity")
        {
            if (args.Length != 2 || !Directory.Exists(args[1]))
            {
                return Fail(error);
            }
            var real = RealWalks.Load(data, game);
            var stretches = Similarity.Stretches(args[1], real.Rows.Where(row => real.Plan(row).Goal is not null).Select(row => row.Row).ToHashSet());
            output.Write(Similarity.Table(Similarity.Score(real, stretches, error.WriteLine)));
            return 0;
        }
        Func<IWalkPlayer> player = () => new FollowTheModPlayer();
        Func<IWalkPlayer> stagePlayer = () => new FollowTheModPlayer(maxPresses: Sweep.StagePresses);
        var (playerName, transcript, rowsOnly, outFile, row) = ("follow-the-mod", false, false, (string?)null, (int?)null);
        string? events = null;
        WalkTrace? trace = null;
        var settings = SettingsOf(args);
        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--player" when i + 1 < args.Length && args[i + 1] is "follow" or "route":
                    var route = args[++i] == "route";
                    player = route ? () => new ScriptedRoutePlayer() : () => new FollowTheModPlayer();
                    stagePlayer = route ? player : stagePlayer;
                    playerName = route ? "route" : "follow-the-mod";
                    break;
                case "--field" when i + 1 < args.Length:
                    i++;
                    break;
                case "--trace" when i + 1 < args.Length:
                    trace = new WalkTrace(args[++i]);
                    break;
                case "--transcript":
                    transcript = true;
                    break;
                case "--rows-only":
                    rowsOnly = true;
                    break;
                case "--out" when i + 1 < args.Length:
                    outFile = args[++i];
                    break;
                case "--events" when i + 1 < args.Length:
                    events = args[++i];
                    if (!File.Exists(events))
                    {
                        error.WriteLine($"no story events file {events}: make it with tools/Metaphor.StoryFlags --events");
                        return 2;
                    }
                    break;
                case var number when args[0] is "row" or "quest" && i == 1 &&
                    int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n):
                    row = n;
                    break;
                case ['0', 'x', .. var hex] when args[0] == "flag" && i == 1 &&
                    int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var f):
                    row = f;
                    break;
                default:
                    error.WriteLine(Usage);
                    return 2;
            }
        }
        var walks = RealWalks.Load(data, game, events);
        if (args[0] == "needs")
        {
            File.WriteAllText(outFile!, StageNeedsTable.Json(StageNeedsTable.Of(walks, Path.Combine(data, "fields")), Build(data, 64)));
            return 0;
        }
        if (args[0] != "sweep")
        {
            output.WriteLine($"settings: {settings}");
        }
        if (args[0] == "row")
        {
            return row is { } wanted ? Row(walks, wanted, player(), settings, transcript, trace, output, error) : Fail(error);
        }
        if (args[0] == "flag")
        {
            return row is { } flag && events is not null
                ? Flag(new StageWalks(walks, Dungeon.Walked.FirstOrDefault(dungeon => dungeon.Holds(flag))), flag, stagePlayer, settings, transcript, trace, output, error)
                : Fail(error);
        }
        var chapters = ChapterRows.Of(File.ReadAllText(Path.Combine(data, "objectives", "chapters.json")));
        if (args[0] == "quest")
        {
            return row is { } number && events is not null
                ? Quest(new QuestDungeonWalks(walks, chapters), QuestDungeon.Load(data), number, stagePlayer, settings, transcript, trace, output, error)
                : Fail(error);
        }
        var stages = Sweep.Stages(walks, Dungeon.Walked, stagePlayer, error.WriteLine, settings, trace);
        var rows = Sweep.Simulate(Sweep.Rows(walks, player, error.WriteLine, settings, trace), walks, TimeWalks.Load(data, walks), stages);
        var quests = new QuestDungeonWalks(walks, chapters).Walk(
            QuestDungeon.Load(data), stagePlayer, settings, error.WriteLine, trace is null ? null : trace.Write);
        var maps = rowsOnly ? [] : Sweep.Maps(walks, error.WriteLine);
        var table = CoverageTable.Of(rows, maps, Build(data), playerName, storyEvents: events is not null, stages, settings, chapters, quests);
        if (outFile is not null)
        {
            File.WriteAllText(outFile, table);
        }
        output.Write(table);
        return 0;
    }

    private static int Row(RealWalks walks, int wanted, IWalkPlayer player, string settings, bool transcript, WalkTrace? trace, TextWriter output, TextWriter error)
    {
        if (walks.Rows.FirstOrDefault(row => row.Row == wanted) is not { } row)
        {
            error.WriteLine($"no chapter 1 row {wanted}");
            return 2;
        }
        var plan = walks.Plan(row);
        if (plan.Goal is null)
        {
            output.WriteLine($"row {wanted}: no walk: {plan.Problem}");
            return 1;
        }
        var (start, goal) = (plan.Start!, plan.Goal);
        var map = walks.World.Map(goal.Map)!;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"row {wanted}: {plan.Setter!.Trigger} on map {goal.Map} at ({goal.X:0}, {goal.Y:0}, {goal.Z:0}), ground {Height(map.GroundAt(goal.X, goal.Z, goal.Y ?? 0, 200))}; " +
            $"start ({start.X:0}, {start.Y:0}, {start.Z:0}), ground {Height(map.GroundAt(start.X, start.Z, start.Y, 200))}"));
        using var field = VirtualField.Start(walks.Fixture(plan), settings);
        var session = new WalkSession(field, Sweep.RowBudgetMilliseconds);
        return Play(session, $"row {wanted}", player, transcript, trace, output);
    }

    private static int Flag(StageWalks stages, int wanted, Func<IWalkPlayer> player, string settings, bool transcript, WalkTrace? trace, TextWriter output, TextWriter error)
    {
        if (stages.Plans.FirstOrDefault(plan => plan.Flag == wanted) is not { } plan)
        {
            error.WriteLine($"no walked dungeon flag 0x{wanted:x}");
            return 2;
        }
        if (plan is not { Goal: { } goal, Start: { } start })
        {
            output.WriteLine($"flag 0x{wanted:x}: no walk: {plan.Problem}");
            return 1;
        }
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"flag 0x{wanted:x}: {plan.Trigger} on map {goal.Map} at ({goal.X:0}, {goal.Y:0}, {goal.Z:0}); " +
            $"start on map {start.Map} ({start.X:0}, {start.Y:0}, {start.Z:0})"));
        foreach (var leg in plan.Legs ?? [])
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  first {leg.Thing} on map {leg.Goal.Map} at ({leg.Goal.X:0}, {leg.Goal.Y:0}, {leg.Goal.Z:0}), for 0x{leg.Goal.Flag:x}"));
        }
        // Each leg with a new player, as the sweep walks it (#2397).
        var walk = StageRun.Walk(stages, plan, player, settings, (summary, session) =>
        {
            if (transcript)
            {
                foreach (var entry in session.Transcript)
                {
                    output.WriteLine(entry.ToString());
                }
            }
            trace?.Write(summary, session);
            output.Write(summary.ToText());
        });
        return walk.Reached ? 0 : 1;
    }

    private static int Quest(
        QuestDungeonWalks loops, IReadOnlyList<QuestDungeon> quests, int wanted, Func<IWalkPlayer> player, string settings, bool transcript,
        WalkTrace? trace, TextWriter output, TextWriter error)
    {
        if (quests.FirstOrDefault(quest => quest.Quest == wanted) is not { } quest)
        {
            error.WriteLine($"no side dungeon's quest or bounty {wanted}");
            return 2;
        }
        foreach (var plan in loops.Plan(quest))
        {
            output.WriteLine(plan is { Goal: { } goal, Start: { } start }
                ? string.Create(CultureInfo.InvariantCulture,
                    $"{QuestDungeonWalks.Name(plan.Leg)}: {plan.Thing} on map {goal.Map} at ({goal.X:0}, {goal.Y:0}, {goal.Z:0}); start on map {start.Map} ({start.X:0}, {start.Y:0}, {start.Z:0})")
                : $"{QuestDungeonWalks.Name(plan.Leg)}: no walk: {plan.Why}");
        }
        var walk = loops.Walk([quest], player, settings, output.WriteLine, (summary, session) =>
        {
            if (transcript)
            {
                foreach (var entry in session.Transcript)
                {
                    output.WriteLine(entry.ToString());
                }
            }
            trace?.Write(summary, session);
            output.Write(summary.ToText());
        });
        return walk[0].Stop is null ? 0 : 1;
    }

    private static int Play(WalkSession session, string name, IWalkPlayer player, bool transcript, WalkTrace? trace, TextWriter output)
    {
        player.Play(session);
        if (transcript)
        {
            foreach (var entry in session.Transcript)
            {
                output.WriteLine(entry.ToString());
            }
        }
        var summary = WalkSummary.Of(name, player.Name, session);
        trace?.Write(summary, session);
        output.Write(summary.ToText());
        return session.Reached ? 0 : 1;
    }

    private static string Height(float? y) =>
        y is { } at ? at.ToString("0", CultureInfo.InvariantCulture) : "none";

    private static int Fail(TextWriter error)
    {
        error.WriteLine(Usage);
        return 2;
    }

    // The repository's data folder: the first above the working folder with the row setters.
    private static string? DataFolder()
    {
        for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder is not null; folder = folder.Parent)
        {
            var data = Path.Combine(folder.FullName, "data");
            if (File.Exists(Path.Combine(data, "objectives", "row-setters.json")))
            {
                return data;
            }
        }
        return null;
    }

    // The game build the row setters name, shortened.
    private static string Build(string data, int length = 8)
    {
        var rows = File.ReadAllText(Path.Combine(data, "objectives", "row-setters.json"));
        var at = rows.IndexOf("\"build\": \"", StringComparison.Ordinal);
        return at < 0 ? "?" : rows.Substring(at + 10, length);
    }
}
