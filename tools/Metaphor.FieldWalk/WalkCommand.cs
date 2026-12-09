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
        return new(WalkSummary.Of(name, player.Name, session), session.Transcript);
    }
}

/// <summary>The dev tool's command line (#1871):
/// <c>dotnet run --project tools/Metaphor.FieldWalk -- &lt;map&gt; [--player follow|route] [--transcript] [--json]</c>
/// walks a test map and prints its summary; <c>list</c> names the maps. Exit code 0 when the walk reached its target,
/// 1 when it didn't, 2 for a bad command line.</summary>
public static class WalkCommand
{
    private const string Usage =
        "usage: Metaphor.FieldWalk <map> [--player follow|route] [--transcript] [--json]\n" +
        "       Metaphor.FieldWalk list\n" +
        SweepCommand.Usage;

    /// <summary>Runs the command <paramref name="args"/>, writing to <paramref name="output"/> and
    /// <paramref name="error"/>.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args is ["sweep", ..] or ["row", ..] or ["similarity", ..])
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

    /// <summary>The command's reply as text, for tests.</summary>
    public static (int Code, string Output) Capture(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        var code = Run(args, output, error);
        return (code, output.ToString() + error);
    }
}
