using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The world model's checks (#1869 item 3, docs/findings/world-model-checks-static.md): made-up files for each
/// check, then the released fields' disagreements against the list in <c>data/fields/world-check-released.txt</c>.
/// </summary>
[Trait("Category", "Unit")]
public sealed class WorldCheckTests
{
    private static string Index(params (int Map, string? Field, string Status)[] maps) =>
        "{\"maps\": [" + string.Join(", ", maps.Select(m =>
            $"{{\"map\": {m.Map}, \"field\": {(m.Field is null ? "null" : $"\"{m.Field}\"")}, \"status\": \"{m.Status}\"}}")) +
        "]}";

    private static string To(int map, int position) => $"{{\"map\": {map}, \"position\": {position}}}";

    // A field file: its maps, cells, arrival count, exit volumes (name, to), doors (name, placed, to) and objects
    // (kind, name, on the ground).
    private static string Field(string name, int[] maps, int cells = 10, int arrivals = 1,
        (string Name, string? To)[]? volumes = null, (string Name, bool Placed, string? To)[]? doors = null,
        (string Kind, string Name, bool Ground)[]? objects = null) =>
        $"{{\"fields\": [{{\"field\": \"{name}\", \"maps\": [{string.Join(", ", maps)}], \"nav\": {{\"cells\": {cells}}}, " +
        $"\"volumes\": [{string.Join(", ", (volumes ?? []).Select(v => $"{{\"name\": \"{v.Name}\", \"to\": {v.To ?? "null"}}}"))}], " +
        $"\"arrivals\": [{string.Join(", ", Enumerable.Range(0, arrivals).Select(i => $"{{\"index\": {i}}}"))}], " +
        $"\"doors\": [{string.Join(", ", (doors ?? []).Select(d => $"{{\"name\": \"{d.Name}\", \"at\": {(d.Placed ? "[0, 0, 0]" : "null")}, \"to\": {d.To ?? "null"}}}"))}], " +
        $"\"objects\": [{string.Join(", ", (objects ?? []).Select(o => $"{{\"kind\": \"{o.Kind}\", \"source\": \".x\", \"name\": \"{o.Name}\", \"at\": [1, 2, 3], \"area\": {(o.Ground ? "0" : "null")}}}"))}]}}]}}";

    private static IReadOnlyList<string> Check(string index, Dictionary<string, string> files, params string[] only) =>
        [.. WorldCheck.Run(index, files.GetValueOrDefault, only.Length == 0 ? null : only).Select(d => d.ToString())];

    [Fact]
    public void ExitsToAMissingMapAFailedMapOrAMissingArrivalAreListed()
    {
        var index = Index((1, "f_0001_001", "parsed"), (2, "f_0002_001", "parsed"), (3, "f_0003_001", "failed"));
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = Field("f_0001_001", [1], volumes: [("e_1", To(2, 0)), ("e_2", To(9, 0)), ("e_3", To(3, 0)),
                ("e_4", To(2, 5))]),
            ["f_0002_001"] = Field("f_0002_001", [2], volumes: [("e_1", To(1, 0))]),
        };

        Assert.Equal(
        [
            "f_0001_001 exit-failed-map: e_3 to map 3 (f_0003_001)",
            "f_0001_001 exit-no-arrival: e_4 to map 2 arrival 5 of 1",
            "f_0001_001 exit-no-map: e_2 to map 9",
        ], Check(index, files));
    }

    [Fact]
    public void AnExitToAFieldWithNoWayBackIsOneWay()
    {
        var index = Index((1, "f_0001_001", "parsed"), (2, "f_0002_001", "parsed"));
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = Field("f_0001_001", [1], doors: [("door_0001", true, To(2, 0))]),
            ["f_0002_001"] = Field("f_0002_001", [2], volumes: [("w_1", null)]),
        };

        Assert.Equal(["f_0001_001 one-way: door_0001 to f_0002_001, which has no exit back"], Check(index, files));
    }

    [Fact]
    public void ADoorWithOnlyAPlaceOrOnlyAMapIsHalfAndOffGroundObjectsAreCountedByKind()
    {
        var index = Index((1, "f_0001_001", "parsed"));
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = Field("f_0001_001", [1], doors: [("door_0001", true, null), ("door_0002", false, To(1, 0)),
                ("door_0003", false, null)],
                objects: [("npc", "npc_000", false), ("npc", "npc_001", true), ("enemy", "enemy_000", false),
                    ("chest", "tbox_000", true)]),
        };

        Assert.Equal(
        [
            "f_0001_001 door-half: door_0001 placed, loads no map",
            "f_0001_001 door-half: door_0002 loads a map, not placed",
            "f_0001_001 off-ground: 1 of 2 npc",
        ], Check(index, files));
    }

    [Fact]
    public void AFieldWithNoNavmeshHasNoOffGroundCount()
    {
        var index = Index((1, "f_0001_001", "partial"));
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = Field("f_0001_001", [1], cells: 0, objects: [("npc", "npc_000", false)]),
        };

        Assert.Empty(Check(index, files));
    }

    [Fact]
    public void TheSameObjectTwiceAndAMapTwoFieldsClaimAreDuplicates()
    {
        var index = Index((1, "f_0001_001", "parsed"), (2, "f_0002_001", "parsed"));
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = Field("f_0001_001", [1], objects: [("npc", "npc_000", true), ("npc", "npc_000", true)]),
            ["f_0002_001"] = Field("f_0002_001", [2, 1]),
        };

        Assert.Equal(
        [
            "f_0001_001 duplicate: map 1 in f_0001_001, f_0002_001",
            "f_0001_001 duplicate: npc npc_000 at [1, 2, 3] x2",
        ], Check(index, files));
    }

    [Fact]
    public void TheSameExitTwiceAndTwoArrivalsAtOnePlaceAreDuplicates()
    {
        var index = Index((1, "f_0001_001", "parsed"));
        // e_1 twice at one place to one arrival; e_1 elsewhere and e_2 at the same place don't count, nor does the
        // door of e_1's name; arrivals with no place aren't compared.
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = """
                {"fields": [{"field": "f_0001_001", "maps": [1], "nav": {"cells": 0},
                  "volumes": [
                    {"name": "e_1", "at": [1, 0, 1], "to": {"map": 1, "position": 0}},
                    {"name": "e_1", "at": [1, 0, 1], "to": {"map": 1, "position": 0}},
                    {"name": "e_1", "at": [9, 0, 9], "to": {"map": 1, "position": 0}},
                    {"name": "e_2", "at": [1, 0, 1], "to": {"map": 1, "position": 0}}],
                  "arrivals": [{"index": 0, "at": [5, 0, 5]}, {"index": 1, "at": [6, 0, 6]}, {"index": 2, "at": [5, 0, 5]},
                    {"index": 3}, {"index": 4, "at": null}, {"index": 5}],
                  "doors": [{"name": "e_1", "at": [1, 0, 1], "to": {"map": 1, "position": 0}}],
                  "objects": []}]}
                """,
        };

        Assert.Equal(
        [
            "f_0001_001 duplicate: arrivals 0, 2 at [5, 0, 5]",
            "f_0001_001 duplicate: exit volume e_1 at [1, 0, 1] to map 1 arrival 0 x2",
        ], Check(index, files));
    }

    [Fact]
    public void OnlyTheNamedFieldsAreChecked()
    {
        var index = Index((1, "f_0001_001", "parsed"), (2, "f_0002_001", "parsed"));
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = Field("f_0001_001", [1], volumes: [("e_1", To(9, 0))]),
            ["f_0002_001"] = Field("f_0002_001", [2], volumes: [("e_1", To(9, 0))]),
        };

        Assert.Equal(["f_0002_001 exit-no-map: e_1 to map 9"], Check(index, files, "f_0002_001"));
    }

    [Fact]
    public void ASceneStageHasNoFileToCheckAndAnExitToItIsAnExitToAFailedMap()
    {
        // #2202: a scene stage is a status of its own, but like a failed map the model has no file for it.
        var index = Index((1, "f_0001_001", "parsed"), (2, "f_0017_001", "scene-stage"));
        var files = new Dictionary<string, string> { ["f_0001_001"] = Field("f_0001_001", [1], volumes: [("e_1", To(2, 0))]) };

        Assert.Equal(["f_0001_001 exit-failed-map: e_1 to map 2 (f_0017_001)"], Check(index, files));
    }

    [Fact]
    public void AnExitIntoItsOwnFieldIsNotOneWayAndAMapWithNoFieldIsFailed()
    {
        var index = Index((1, "f_0001_001", "parsed"), (2, "f_0001_001", "parsed"), (3, null, "failed"));
        var files = new Dictionary<string, string>
        {
            ["f_0001_001"] = Field("f_0001_001", [1, 2], volumes: [("e_1", To(2, 0)), ("e_2", To(3, 0))]),
        };

        Assert.Equal(["f_0001_001 exit-failed-map: e_2 to map 3 (no field)"], Check(index, files));
    }

    [Fact]
    public void ANamedFieldWithNoFileIsListed()
    {
        var index = Index((1, "f_0001_001", "parsed"));

        Assert.Equal(["f_0009_009 no-file: the model has no file for it"],
            Check(index, new Dictionary<string, string>(), "f_0009_009"));
    }

    [Fact]
    public void TheCommandRoutesCheckWorldToTheCheck()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["--check-world", "--bogus"], _ => null, TextWriter.Null, error));
        Assert.Equal(WorldCheckRun.Usage, error.ToString().Trim());
    }

    [Fact]
    public void CountsAreByKindAndSource()
    {
        var file = Field("f_0001_001", [1], objects: [("npc", "a", true), ("npc", "b", true), ("chest", "c", true)]);

        Assert.Equal([("chest", ".x", 1), ("npc", ".x", 2)], WorldCheck.Counts([file]));
    }

    [Fact]
    public void TheReleasedFieldsDisagreeOnlyWhereTheListSays()
    {
        var root = ObjectiveDataTests.RepositoryRoot();
        var output = new StringWriter();

        var code = WorldCheckRun.Run(["--released"], root, output, TextWriter.Null);

        Assert.Equal(0, code);
        var found = output.ToString().Split('\n').Select(l => l.TrimEnd('\r'))
            .Where(l => l.Length > 0 && !l.StartsWith("count ", StringComparison.Ordinal) &&
                !l.StartsWith("total ", StringComparison.Ordinal));
        var listed = File.ReadAllLines(Path.Combine(root, "data", "fields", "world-check-released.txt"))
            .Where(l => l.Length > 0 && !l.StartsWith('#'));
        Assert.Equal(listed, found);
    }

    [Fact]
    public void ARunWithAnUnknownOptionIsAUsageError()
    {
        var error = new StringWriter();

        Assert.Equal(2, WorldCheckRun.Run(["--all"], ".", TextWriter.Null, error));
        Assert.Contains("--check-world", error.ToString(), StringComparison.Ordinal);
    }
}
