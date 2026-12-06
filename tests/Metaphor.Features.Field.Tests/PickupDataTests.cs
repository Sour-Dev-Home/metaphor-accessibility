namespace Metaphor.Features.Field.Tests;

/// <summary>Our data's pickups (#1584, docs/findings/field-items-chapter1-static.md) matched to the live ones: a pickup
/// stays "Item" until taken (#1710, the maintainer's decision of 2026-12-05), and an item-less access point is something
/// to examine (#1664). Made-up positions and ids, except the tests that read the shipped data file.</summary>
[Trait("Category", "Unit")]
public sealed class PickupDataTests
{
    private const int Map = 138;

    private const string Json = """
        {"build": "test", "fields": [
          {"field": "f_0150_002", "pickups": [
            {"point": 0, "at": [1000.0, 5.0, 2000.0], "bit": 3, "item": "0x4001"},
            {"point": 1, "at": [1030.0, 5.0, 2000.0], "bit": 4, "item": "0x412e"},
            {"point": 2, "at": [5000.0, 5.0, 5000.0], "bit": 5, "item": null}
          ]},
          {"field": "f_0001_001", "pickups": []}
        ]}
        """;

    private static readonly PickupTable Table = PickupTable.From(Json);

    private static PickupDataGate Gate(FieldView view, Func<int, bool?>? taken = null) => new(
        new ViewField(view), map => map == Map ? (150, 2) : null, Table, taken ?? (_ => null), _ => null);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: Map);

    private static FieldUnit Pickup(float x, float z) => new(FieldKind.Pickup, x, 0, z);

    // #1710: sighted players don't see what a pickup gives before taking it, so it isn't said; the game's item-get
    // notice names it on taking.
    [Fact]
    public void APickupAtADataPointThatGivesAnItemIsNotNamedBeforeItIsTaken()
    {
        var view = View(Pickup(1002, 2001), Pickup(1028, 2000));

        var units = Gate(view).Read()!.Units;

        Assert.All(units, unit => Assert.Null(unit.Name));
        Assert.Equal(["Item", "Item"], units.Select(unit => unit.Spoken));
    }

    [Fact]
    public void APickupInReachIsCalledItemInReach()
    {
        var unit = Assert.Single(Gate(View(Pickup(1002, 2001))).Read()!.Units);

        var said = new NearbyThing(unit, 40, 0, InReach: true).Text();

        Assert.StartsWith("Item, ", said, StringComparison.Ordinal);
        Assert.EndsWith(", in reach", said, StringComparison.Ordinal);
    }

    [Fact]
    public void PickupsThatGiveItemsOrAreOffTheDataPassUnchanged()
    {
        var view = View(Pickup(1000, 2000), Pickup(5000, 5000), Pickup(1000 + PickupDataGate.Reach + 40, 2100),
            new FieldUnit(FieldKind.Examinable, 1000, 0, 2000));

        Assert.Same(view, Gate(view).Read());
        var elsewhere = view with { MapId = 1 };
        Assert.Same(elsewhere, Gate(elsewhere).Read());
    }

    [Fact]
    public void TheShippedDataHoldsTheFortsPickupsEachFarFromTheNext()
    {
        var table = PickupTable.Load(Path.Combine(RepositoryRoot(), "data", "fields"),
            problem => Assert.Fail(problem));

        var fort = table.In("f_0150_002");
        Assert.Equal(8, fort.Count);
        Assert.All(fort, pickup => Assert.NotNull(pickup.Item));
        foreach (var field in new[] { "f_0150_002", "f_0150_004", "f_0001_002", "f_0001_003", "f_0011_007",
            "f_0016_001" })
        {
            var pickups = table.In(field);
            for (var i = 0; i < pickups.Count; i++)
            {
                for (var j = i + 1; j < pickups.Count; j++)
                {
                    // The study's bookshelves stand close, but give no item, so each is "Item" whichever matches.
                    if (pickups[i].Item is null && pickups[j].Item is null)
                    {
                        continue;
                    }
                    var dx = pickups[i].X - pickups[j].X;
                    var dz = pickups[i].Z - pickups[j].Z;
                    Assert.True(MathF.Sqrt((dx * dx) + (dz * dz)) > 2 * PickupDataGate.Reach,
                        $"{field} pickups {i} and {j} sit within twice the reach");
                }
            }
        }
    }

    // #1664: f_0016_001's bookshelves are gather points of kind "access" with no item, as the shipped data gives them
    // (gather_pos_007, bit 350; gather_pos_026, bit 347). The 2026-12-05 session's sonar rang both as Pickup, beside
    // the live object Examinable@682,220.
    private const int Study = 58;

    private const string StudyJson = """
        {"build": "test", "fields": [
          {"field": "f_0016_001", "pickups": [
            {"point": 7, "at": [692.0, 120.0, 223.0], "bit": 350, "kind": "access", "item": null, "label": "92134F6E28B9159FD1977142D53F9E73"},
            {"point": 26, "at": [328.0, 102.0, 280.0], "bit": 347, "kind": "access", "item": null, "label": "BA0D9E312EDF6C42FD9E61A33C00DAF1"}
          ]}
        ]}
        """;

    private static PickupDataGate StudyGate(
        FieldView view, Func<string, string?>? words = null, Func<int, bool?>? taken = null) => new(
        new ViewField(view), map => map == Study ? (16, 1) : null, PickupTable.From(StudyJson), taken ?? (_ => null),
        words ?? (_ => null));

    [Fact]
    public void AnAccessPointWithNoItemIsSomethingToExamineNotAPickup()
    {
        var view = new FieldView(0, 0, 0, 0,
            [Pickup(692, 223), new FieldUnit(FieldKind.Examinable, 681.7f, 15, 220), Pickup(328, 280)], MapId: Study);

        var units = StudyGate(view).Read()!.Units;

        Assert.DoesNotContain(units, unit => unit.Kind == FieldKind.Pickup);
        Assert.Equal(2, units.Count);
        Assert.Equal(["Examinable@682,220", "Examinable@328,280"],
            units.Select(unit => $"{unit.Kind}@{Math.Round(unit.X)},{Math.Round(unit.Z)}"));
        Assert.All(units, unit => Assert.Equal("Something to examine", unit.Spoken));
    }

    [Fact]
    public void AnAccessPointThatGivesAnItemStaysAPickup()
    {
        var table = PickupTable.From("""
            {"fields": [{"field": "f_0011_007", "pickups": [
              {"at": [10.0, 0.0, 20.0], "bit": 329, "kind": "access", "item": "0x4001", "label": "AB"}]}]}
            """);
        var view = new FieldView(0, 0, 0, 0, [Pickup(10, 20)], MapId: 26);
        var gate = new PickupDataGate(new ViewField(view), map => map == 26 ? (11, 7) : null, table, _ => null,
            _ => "Words");

        var unit = Assert.Single(gate.Read()!.Units);

        Assert.Equal(FieldKind.Pickup, unit.Kind);
        Assert.Equal("Item", unit.Spoken);
    }

    [Fact]
    public void ATakenDataPointIsNotMatched()
    {
        var view = new FieldView(0, 0, 0, 0, [Pickup(328, 280)], MapId: Study);

        var unit = Assert.Single(StudyGate(view, taken: bit => bit == 347).Read()!.Units);

        Assert.Equal(FieldKind.Pickup, unit.Kind);
    }

    [Fact]
    public void AnAccessPointTakesItsLabelsWords()
    {
        var view = new FieldView(0, 0, 0, 0, [Pickup(328, 280)], MapId: Study);

        var unit = Assert.Single(StudyGate(view,
            words: hash => hash == "BA0D9E312EDF6C42FD9E61A33C00DAF1" ? "A Book" : null).Read()!.Units);

        Assert.Equal(FieldKind.Examinable, unit.Kind);
        Assert.Equal("A Book", unit.Spoken);
    }

    [Fact]
    public void TheShippedStudyBookshelvesAreAccessPointsWithNoItem()
    {
        var table = PickupTable.Load(Path.Combine(RepositoryRoot(), "data", "fields"),
            problem => Assert.Fail(problem));

        var study = table.In("f_0016_001");
        Assert.Equal(22, study.Count);
        Assert.All(study, pickup => Assert.True(pickup is { Access: true, Item: null }));
        Assert.Contains(study, pickup => pickup is { X: 692, Z: 223, Bit: 350 });
        Assert.Contains(study, pickup => pickup is { X: 328, Z: 280, Bit: 347 });
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("No Metaphor.slnx above the test folder");
        }
        return folder.FullName;
    }

    private sealed class ViewField(FieldView view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view.MapId;

        public FieldPose? ReadPose() => view.Pose;
    }
}
