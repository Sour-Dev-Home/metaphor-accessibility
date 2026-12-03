namespace Metaphor.Features.Field.Tests;

/// <summary>An opened chest (#1306): said as a plain object, never "in reach", still sounded by the sonar as an object
/// since it keeps its hitbox, and only while <c>field.openedChests</c> is on. Made-up positions.</summary>
[Trait("Category", "Unit")]
public sealed class OpenedChestsTests
{
    private const double Step = Nearby.UnitsPerStep;

    // Facing +Z, the chest one step ahead: well within the game's chest reach.
    private static readonly FieldUnit Opened = new(FieldKind.Chest, 0, 0, (float)Step, Opened: true);
    private static readonly FieldUnit Closed = new(FieldKind.Chest, 0, 0, (float)Step);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units);

    [Fact]
    public void AnOpenedChestIsListedAsAnObject() =>
        Assert.Equal(["Object, 1 step ahead"], Nearby.List(View(Opened)).Select(thing => thing.Text()));

    [Fact]
    public void AnOpenedChestIsNeverInReach()
    {
        Assert.Empty(Nearby.CalloutReach(View(Opened)));
        Assert.Single(Nearby.CalloutReach(View(Closed)));
    }

    [Fact]
    public void AnOpenedChestIsListedUnderExamineNotChests()
    {
        Assert.Empty(Nearby.List(View(Opened), NearbyCategory.ChestsAndItems));
        Assert.Single(Nearby.List(View(Opened), NearbyCategory.Examine));
    }

    [Fact]
    public void TheSonarStillSoundsAnOpenedChestAsAnObject() =>
        Assert.Equal(SonarKind.Objects, Sonar.KindOf(Opened.Says));

    [Fact]
    public void AnOpenedChestOutranksANamesTableKind() =>
        Assert.Equal(NearbyKind.Obstacle, (Opened with { Called = NearbyKind.Chest }).Says);

    [Fact]
    public void ANamesTableRowDoesNotNameAnOpenedChest()
    {
        const string json = """{ "map": 7, "objects": { "chest-28": { "name": "Gold chest", "kind": "chest" } } }""";
        var table = NamesTable.From([NamesTable.Parse(json, "7.json")]);
        var view = new FieldView(0, 0, 0, 0, [Opened with { Id = "chest-28" }], MapId: 7);

        Assert.Equal(["Object, 1 step ahead"], Nearby.List(table.Apply(view)).Select(thing => thing.Text()));
    }

    [Fact]
    public void OffEveryChestReadsAsNotOpened()
    {
        var view = new OpenedChestsGate(new ViewField(View(Opened)), () => false).Read();

        Assert.Equal(["Chest, 1 step ahead, in reach"], Nearby.List(view!).Select(thing => thing.Text()));
    }

    [Fact]
    public void OnAnOpenedChestStaysOpened() =>
        Assert.True(new OpenedChestsGate(new ViewField(View(Opened)), () => true).Read()!.Units.Single().Opened);

    private sealed class ViewField(FieldView? view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view?.MapId;

        public FieldPose? ReadPose() => null;
    }
}
