using System.Text.Json;
using System.Text.RegularExpressions;
using Metaphor.WalkView;

namespace Metaphor.Settings.Tests.WalkView;

/// <summary>The walk viewer (#2401): from a trace, each map's SVG has the floor, what is placed on it, the path and its
/// numbered stops; the page lists the same stops as text; a trace with no steps still draws the map. Made-up maps and
/// traces; no game data.</summary>
[Trait("Category", "Unit")]
public sealed partial class WalkViewTests : IDisposable
{
    private const string MapFile = """{"map":7,"name":"Test Hall","square":100,"floor":[{"i":0,"j":0,"y":0},{"i":1,"j":0,"y":0},{"i":1,"j":1,"y":300}],"rects":[],"things":[{"id":"door-0","kind":"door","x":150,"y":0,"z":150,"name":"North Door","radius":40}]}""";

    private static readonly string[] Walk =
    [
        """{"event":"walk","n":0,"ms":0,"map":7,"x":50,"y":0,"z":50,"text":"flag 0x9","player":"follow-the-mod","reached":false,"why":"stuck by the vent"}""",
        """{"event":"start","n":1,"ms":0,"map":7,"x":50,"y":0,"z":50}""",
        """{"event":"move","n":2,"ms":900,"map":7,"x":120,"y":0,"z":60}""",
        """{"event":"bump","n":3,"ms":1500,"map":7,"x":180,"y":0,"z":70,"text":"bumped into a wall"}""",
        """{"event":"replan","n":4,"ms":1600,"map":7,"x":180,"y":0,"z":70,"text":"bumped: sidesteps left"}""",
        """{"event":"give-up","n":5,"ms":4000,"map":7,"x":170,"y":0,"z":140,"text":"gives up: no way on"}""",
        """{"event":"end","n":6,"ms":4000,"map":7,"x":170,"y":0,"z":140}""",
    ];

    private readonly string root = Path.Combine(Path.GetTempPath(), "walk-view-" + Guid.NewGuid().ToString("N"));

    private string Trace => Path.Combine(root, "trace");

    private string Out => Path.Combine(root, "out");

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private (int Code, string Output, string Error) Render(string? data = null)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = WalkViewCommand.Run([Trace, "--out", Out, "--data", data ?? Path.Combine(root, "no-data")], output, error);
        return (code, output.ToString(), error.ToString());
    }

    private void Write(string name, params string[] lines)
    {
        Directory.CreateDirectory(Trace);
        File.WriteAllLines(Path.Combine(Trace, name), lines);
    }

    [Fact]
    public void TheSvgHasTheFloorThePathAndEachStopNumbered()
    {
        Write("map-7.json", MapFile);
        Write("flag-0x9.jsonl", Walk);

        var (code, _, _) = Render();

        Assert.Equal(0, code);
        var svg = File.ReadAllText(Path.Combine(Out, "flag-0x9-map-7.svg"));
        Assert.Equal(2, Regex.Matches(svg, "<path d=\"M-?\\d+ -?\\d+h[^\"]+\" fill=\"#").Count);
        Assert.Contains("<polyline", svg, StringComparison.Ordinal);
        Assert.Contains("role=\"img\"", svg, StringComparison.Ordinal);
        Assert.Contains("North Door", svg, StringComparison.Ordinal);
        for (var number = 1; number <= 5; number++)
        {
            Assert.Contains($">{number}</text>", svg, StringComparison.Ordinal);
        }
        Assert.DoesNotContain(">6</text>", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePageListsTheStopsAsTheTraceHasThem()
    {
        Write("map-7.json", MapFile);
        Write("flag-0x9.jsonl", Walk);

        Render();

        var html = File.ReadAllText(Path.Combine(Out, "flag-0x9-map-7.html"));
        var rows = RowPattern().Matches(html).Select(row => row.Groups[1].Value).ToList();
        Assert.Equal(5, rows.Count);
        var steps = Walk.Select(line => JsonDocument.Parse(line).RootElement).Where(step => step.GetProperty("event").GetString() is not ("walk" or "move")).ToList();
        for (var i = 0; i < steps.Count; i++)
        {
            Assert.Contains($"<td>{steps[i].GetProperty("n").GetInt32()}</td>", rows[i], StringComparison.Ordinal);
            Assert.Contains($">{steps[i].GetProperty("event").GetString()}", rows[i], StringComparison.Ordinal);
            Assert.Contains($"({steps[i].GetProperty("x").GetSingle():0}, {steps[i].GetProperty("z").GetSingle():0})", rows[i], StringComparison.Ordinal);
        }
        Assert.Contains("North Door (door)", rows[4], StringComparison.Ordinal);
        Assert.Contains("<title>Walk flag 0x9 on map 7 Test Hall: not reached: stuck by the vent</title>", html, StringComparison.Ordinal);
        Assert.Contains("<caption>", html, StringComparison.Ordinal);
        Assert.Contains("lang=\"en\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEmptyTraceStillRendersTheMap()
    {
        Write("map-7.json", MapFile);
        Write("flag-0x9.jsonl");

        var (code, _, _) = Render();

        Assert.Equal(0, code);
        var svg = File.ReadAllText(Path.Combine(Out, "map-7.svg"));
        Assert.Contains("<path d=", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<polyline", svg, StringComparison.Ordinal);
        Assert.Contains("No walk visited this map", File.ReadAllText(Path.Combine(Out, "map-7.html")), StringComparison.Ordinal);
        Assert.Contains("empty trace", File.ReadAllText(Path.Combine(Out, "index.html")), StringComparison.Ordinal);
    }

    [Fact]
    public void AWalkWithNoStepsButItsHeaderDrawsTheMapAndSaysNoStops()
    {
        Write("map-7.json", MapFile);
        Write("flag-0x9.jsonl", Walk[0]);

        Render();

        Assert.True(File.Exists(Path.Combine(Out, "map-7.html")));
        Assert.Contains("not reached: stuck by the vent", File.ReadAllText(Path.Combine(Out, "index.html")), StringComparison.Ordinal);
    }

    [Fact]
    public void TheFieldDataAddsMechanismsAndNamesTheNearestThing()
    {
        Write("map-7.json", MapFile);
        Write("flag-0x9.jsonl", Walk);
        var data = Path.Combine(root, "data");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "mechanisms.json"), """
            {"fields":[{"field":"f_9999_001","maps":[7],"mechanisms":[
              {"kind":"lift","name":"gimmick_000","at":[160.0,0.0,120.0],"land":[160.0,300.0,180.0]}]}]}
            """);

        Render(data);

        var svg = File.ReadAllText(Path.Combine(Out, "flag-0x9-map-7.svg"));
        Assert.Contains("stroke-dasharray", svg, StringComparison.Ordinal);
        Assert.Contains("gimmick_000", svg, StringComparison.Ordinal);
        Assert.Contains("gimmick_000 (lift)", File.ReadAllText(Path.Combine(Out, "flag-0x9-map-7.html")), StringComparison.Ordinal);
    }

    [Fact]
    public void TheIndexListsFailedWalksFirstWithLinksToTheirMaps()
    {
        Write("map-7.json", MapFile);
        Write("a-reached.jsonl", Walk[0].Replace("\"reached\":false,\"why\":\"stuck by the vent\"", "\"reached\":true"), Walk[1]);
        Write("b-failed.jsonl", Walk);

        Render();

        var index = File.ReadAllText(Path.Combine(Out, "index.html"));
        Assert.True(index.IndexOf("b-failed-map-7.html", StringComparison.Ordinal) < index.IndexOf("a-reached-map-7.html", StringComparison.Ordinal));
        Assert.Contains("<title>Virtual walks: a page for each map</title>", index, StringComparison.Ordinal);
    }

    [Fact]
    public void ALineThatIsNotATraceIsRefusedNamingTheFileAndLine()
    {
        Write("map-7.json", MapFile);
        Write("bad.jsonl", Walk[0], "{not json");

        var (code, _, error) = Render();

        Assert.Equal(2, code);
        Assert.Contains("bad.jsonl:2", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ABadCommandLineOrAMissingFolderIsAUsageError()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(2, WalkViewCommand.Run([], output, error));
        Assert.Equal(2, WalkViewCommand.Run([Path.Combine(root, "nothing")], output, error));
        Assert.Equal(2, WalkViewCommand.Run(["a", "b"], output, error));
        Assert.Equal(2, WalkViewCommand.Run(["--bogus"], output, error));
    }

    [Fact]
    public void MarkupInANameOrAFileNameIsEscapedOnThePage()
    {
        Write("map-7.json", MapFile.Replace("North Door", "<b>Door & co"));
        Write("a&b.jsonl", Walk[0].Replace("flag 0x9", "flag <9>"), Walk[1].Replace("\"start\"", "\"act\",\"text\":\"<i>\""));

        var (code, _, _) = Render();

        Assert.Equal(0, code);
        var html = File.ReadAllText(Path.Combine(Out, "a&b-map-7.html"));
        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;", html, StringComparison.Ordinal);
        Assert.Contains("flag &lt;9&gt;", html, StringComparison.Ordinal);
        Assert.Contains("a&amp;b-map-7.html", File.ReadAllText(Path.Combine(Out, "index.html")), StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;", File.ReadAllText(Path.Combine(Out, "a&b-map-7.svg")), StringComparison.Ordinal);
    }

    [GeneratedRegex("<tr id=\"stop-\\d+\">(.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex RowPattern();
}
