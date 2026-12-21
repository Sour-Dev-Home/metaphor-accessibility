using System.Globalization;

namespace Metaphor.FieldWalk;

/// <summary>Runs one virtual walk (#1871): the whole mod over a test map, walked by a player, with its transcript and
/// summary.</summary>
public static class FieldWalks
{
    /// <summary>The time a walk may take unless given: long enough for every test map by several times.</summary>
    public const long DefaultBudgetMilliseconds = 40_000;

    /// <summary>Walks test map <paramref name="name"/> with <paramref name="player"/> for at most
    /// <paramref name="budgetMilliseconds"/>.</summary>
    public static WalkReport Run(string name, IWalkPlayer player, long budgetMilliseconds = DefaultBudgetMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(player);
        var fixture = TestMaps.All.TryGetValue(name, out var found)
            ? found
            : throw new ArgumentException($"no test map named {name}", nameof(name));
        using var field = VirtualField.Start(fixture);
        var session = new WalkSession(field, budgetMilliseconds);
        player.Play(session);
        return new(WalkSummary.Of(name, player.Name, session), session.Transcript, session.Path);
    }
}

/// <summary>The dev tool's command line (#1871):
/// <c>dotnet run --project tools/Metaphor.FieldWalk -- &lt;map&gt; [--player follow|route] [--transcript] [--json]</c>
/// walks a test map and prints its summary; <c>list</c> names the maps; <c>export &lt;map&gt; &lt;file&gt;
/// [--player follow|route]</c> writes the walk with its map's layout to one JSON file (<see cref="WalkExport"/>), for
/// a hand-made test map only. Exit code 0 when the walk reached its target, 1 when it didn't, 2 for a bad command line
/// or a map export refuses.</summary>
public static class WalkCommand
{
    private const string Usage =
        "usage: Metaphor.FieldWalk <map> [--player follow|route] [--transcript] [--json]\n" +
        "       Metaphor.FieldWalk export <map> <file> [--player follow|route]\n" +
        "       Metaphor.FieldWalk list\n" +
        SweepCommand.Usage;

    /// <summary>Runs the command <paramref name="args"/>, writing to <paramref name="output"/> and
    /// <paramref name="error"/>.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args is ["sweep", ..] or ["row", ..] or ["flag", ..] or ["quest", ..] or ["similarity", ..] or ["needs", ..])
        {
            return SweepCommand.Run(args, output, error, Environment.GetEnvironmentVariable);
        }
        if (args is ["list"])
        {
            foreach (var name in TestMaps.All.Keys)
            {
                output.WriteLine(name);
            }
            return 0;
        }
        if (args is ["export", ..])
        {
            return Export(args, output, error);
        }
        if (args.Length == 0 || !TestMaps.All.ContainsKey(args[0]))
        {
            error.WriteLine(args.Length == 0 ? Usage : $"no test map named {args[0]}; see: Metaphor.FieldWalk list");
            return 2;
        }
        IWalkPlayer player = new FollowTheModPlayer();
        var (transcript, json) = (false, false);
        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--player" when i + 1 < args.Length && args[i + 1] is "follow" or "route":
                    player = args[++i] == "route" ? new ScriptedRoutePlayer() : new FollowTheModPlayer();
                    break;
                case "--transcript":
                    transcript = true;
                    break;
                case "--json":
                    json = true;
                    break;
                default:
                    error.WriteLine(Usage);
                    return 2;
            }
        }
        var report = FieldWalks.Run(args[0], player);
        if (json)
        {
            output.WriteLine(report.ToJson());
        }
        else
        {
            if (transcript)
            {
                foreach (var entry in report.Transcript)
                {
                    output.WriteLine(entry.ToString());
                }
            }
            output.Write(report.Summary.ToText());
        }
        return report.Summary.Reached ? 0 : 1;
    }

    // export <map> <file> [--player follow|route]: refuses any map but a hand-made one before it writes anything.
    private static int Export(string[] args, TextWriter output, TextWriter error)
    {
        IWalkPlayer player = new FollowTheModPlayer();
        if (args is ["export", _, _, "--player", "follow" or "route"])
        {
            player = args[4] == "route" ? new ScriptedRoutePlayer() : new FollowTheModPlayer();
        }
        else if (args.Length != 3)
        {
            error.WriteLine(Usage);
            return 2;
        }
        if (!WalkExport.IsHandMade(args[1]))
        {
            error.WriteLine($"refused: {args[1]} is not a hand-made test map; export takes only those (see: Metaphor.FieldWalk list)");
            return 2;
        }
        var export = WalkExport.Of(args[1], player);
        try
        {
            File.WriteAllText(args[2], export.ToJson());
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"cannot write {args[2]}: {problem.Message}");
            return 2;
        }
        output.Write(export.Summary.ToText());
        output.WriteLine($"wrote {args[2]}");
        return export.Summary.Reached ? 0 : 1;
    }

    /// <summary>The command's reply as text, for tests.</summary>
    public static (int Code, string Output) Capture(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        var code = Run(args, output, error);
        return (code, output.ToString() + error);
    }
}
