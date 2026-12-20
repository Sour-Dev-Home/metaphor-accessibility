namespace Metaphor.Features.Field.Tests;

/// <summary>Row 84 on map 229 (<c>f_0006_006</c>, #2347): the talk that ends it is
/// <c>npc_0006_006_FOREST_001_01</c>'s <c>talk01</c> (<c>data/objectives/row-setters.json</c>), which only
/// <c>npc_0006_006_FOREST_06_01</c> runs, at (498.2, -33.9, 1842.9) (<c>data/fields/maps/f_0006_006.json</c>). The
/// game's #84 stands about 160 units from that person, nearer two bystanders with no script, so the shipped
/// <c>data/objectives/waypoints.json</c> drafts the person and turns the marker off (game build 548ddc95,
/// docs/findings/chapter9-story-steps-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class ForestTalkDraftTests
{
    private const int Forest = 229;
    private const int Row = 84;

    // Field objective row 84 is current: its flag is the highest set of the made-up rows.
    private static readonly List<MainMissionRow> Rows =
        [.. Enumerable.Range(0, Row + 1).Select(row => new MainMissionRow(MainMissionFlags.First + row, $"A{row}"))];

    private static string Json() => File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data",
        "objectives", ObjectiveData.WaypointsFile));

    [Fact]
    public void WithRow84OnMap229OLeadsToThePersonWhoseTalkEndsIt()
    {
        var json = Json();
        var guide = new ObjectiveGuide(
            flag => flag == MainMissionFlags.First + Row, () => Rows,
            map => map == Forest ? (6, 6) : null,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));

        var target = guide.Find(Forest, new(0, 0, -800, 0)).Target;

        Assert.Equal((498.2f, 1842.9f), target is { } at ? (at.Unit.X, at.Unit.Z) : default);
    }

    // A draft gives way to the game's marker (#1097), so the draft leads only with #84 off on that field.
    [Fact]
    public void TheGamesMarkerForRow84IsOffOnMap229()
    {
        Assert.Contains(ObjectiveData.ParseMarkerGates(Json()),
            gate => gate is { Field: "f_0006_006", Row: Row, Gate.Shut: true });
    }
}
