using System.Reflection;
using Microsoft.JSInterop;

namespace Metaphor.GuidanceDemo.Web.Tests;

/// <summary>The page's calls (#2408): <see cref="GuidanceInterop"/>'s [JSInvokable] methods give the JSON that
/// <see cref="GuidanceApi"/> gives, byte for byte, so the browser runs the guidance the .NET tests check.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceInteropTests
{
    private static readonly string Folder = Path.Combine(Repository.Root(), "tools", "Metaphor.GuidanceDemo", "levels");

    [Fact]
    public void TheScriptedWalkAnswersAsTheApiDoes()
    {
        var level = File.ReadAllText(Path.Combine(Folder, "courtyard.json"));
        var walk = File.ReadAllText(Path.Combine(Folder, "courtyard-walk.json"));

        Assert.Equal(GuidanceTranscript.Run(level, walk), Transcript(level, walk));
    }

    [Fact]
    public void StoppingAndBadInputAnswerAsTheApiDoes()
    {
        var level = File.ReadAllText(Path.Combine(Folder, "courtyard.json"));
        var api = new GuidanceApi();

        Assert.Equal(api.Load("{not json"), GuidanceInterop.Load("{not json"));
        Assert.Equal(api.Load(level), GuidanceInterop.Load(level));
        Assert.Equal(api.Plan(125, 0, 125, "nowhere"), GuidanceInterop.Plan(125, 0, 125, "nowhere"));
        Assert.Equal(api.Tick(0, double.NaN, 0, 0, 0), GuidanceInterop.Tick(0, double.NaN, 0, 0, 0));
        Assert.Equal(api.Guide("chest", 0), GuidanceInterop.Guide("chest", 0));
        Assert.Equal(api.Stop(50), GuidanceInterop.Stop(50));
        Assert.Contains("\"error\"", GuidanceInterop.Load("{not json"), StringComparison.Ordinal);
    }

    [Fact]
    public void EveryLevelIsItsFileAndTheListNamesThemAll()
    {
        foreach (var (name, _) in GuidanceInterop.Levels)
        {
            Assert.Equal(File.ReadAllText(Path.Combine(Folder, name + ".json")), GuidanceInterop.Level(name));
        }
        using var list = System.Text.Json.JsonDocument.Parse(GuidanceInterop.LevelList());

        Assert.Equal(["courtyard", "cistern", "ships-deck", "jump-path"],
            list.RootElement.EnumerateArray().Select(level => level.GetProperty("name").GetString()));
        Assert.Equal(["Courtyard", "Cistern", "Ship's deck", "Jump path"],
            list.RootElement.EnumerateArray().Select(level => level.GetProperty("title").GetString()));
    }

    [Theory]
    [InlineData("nowhere")]
    [InlineData("../courtyard")]
    [InlineData("courtyard-walk")]
    public void ANameNotInTheListIsAnError(string name) =>
        Assert.Equal("{\"error\": \"no level of that name\"}", GuidanceInterop.Level(name));

    [Fact]
    public void EveryApiCallIsInvokableFromThePage()
    {
        // The page calls these by name and argument count; one missing or misnamed fails only in the browser.
        static string Shape(MethodInfo method) =>
            $"{method.Name}({string.Join(",", method.GetParameters().Select(p => p.ParameterType.Name))})"
            + $":{method.ReturnType.Name}";
        var api = typeof(GuidanceApi)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(Shape).Order();
        var invokable = typeof(GuidanceInterop).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.GetCustomAttribute<JSInvokableAttribute>() is not null)
            .Where(method => method.Name is not nameof(GuidanceInterop.Level) and not nameof(GuidanceInterop.LevelList))
            .Select(Shape).Order();

        Assert.Equal(api, invokable);
    }

    [Fact]
    public void ThePageCallsOnlyInvokableMethods()
    {
        // demo.js calls by name (call('Tick', ...) or invokeMethodAsync(Assembly, 'Level', ...)); a misspelt one
        // fails only in the browser.
        var script = File.ReadAllText(
            Path.Combine(Repository.Root(), "tools", "Metaphor.GuidanceDemo.Web", "wwwroot", "demo.js"));
        var called = System.Text.RegularExpressions.Regex
            .Matches(script, @"(?:\bcall\(|invokeMethodAsync\(Assembly, )'(\w+)'")
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        var invokable = typeof(GuidanceInterop).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.GetCustomAttribute<JSInvokableAttribute>() is not null)
            .Select(method => method.Name);

        Assert.Superset(new HashSet<string>(["Level", "LevelList", "Load", "Tick"], StringComparer.Ordinal), called);
        Assert.Subset(invokable.ToHashSet(StringComparer.Ordinal), called);
    }

    // GuidanceTranscript.Run's calls, made through the interop layer instead.
    private static string Transcript(string level, string walk)
    {
        using var script = System.Text.Json.JsonDocument.Parse(walk);
        var target = script.RootElement.GetProperty("target").GetString()!;
        var poses = script.RootElement.GetProperty("poses").EnumerateArray()
            .Select(p => p.EnumerateArray().Select(v => v.GetDouble()).ToArray())
            .ToList();
        var lines = new List<string> { GuidanceInterop.Load(level) };
        lines.Add(GuidanceInterop.Plan(poses[0][1], poses[0][2], poses[0][3], target));
        lines.Add(GuidanceInterop.Guide(target, poses[0][0]));
        lines.AddRange(poses.Select(p => GuidanceInterop.Tick(p[0], p[1], p[2], p[3], p[4])));
        return string.Concat(lines.Select(line => line + "\n"));
    }
}
