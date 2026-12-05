namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.pickupNames</c> (#1584, docs/findings/field-items-chapter1-static.md): a pickup takes
/// the name of the item the nearest not-taken pickup of our data gives. Made-up positions, ids and names, except the
/// last test, which reads the shipped data file.</summary>
[Trait("Category", "Unit")]
public sealed class PickupNamesTests
{
    private const int Map = 138;
    private const int Herb = 0x4001;
    private const int Coin = 0x412e;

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

    private static string? ItemName(int id) => id switch { Herb => "Medicinal Herb", Coin => "Old Coin", _ => null };

    private static PickupNamesGate Gate(FieldView view, bool on = true, Func<int, bool?>? taken = null) => new(
        new ViewField(view), map => map == Map ? (150, 2) : null, Table, ItemName, taken ?? (_ => null), () => on,
        _ => null);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: Map);

    private static FieldUnit Pickup(float x, float z) => new(FieldKind.Pickup, x, 0, z);

    [Fact]
    public void APickupAtADataPointSaysItsItem()
    {
        var unit = Assert.Single(Gate(View(Pickup(1002, 2001))).Read()!.Units);

        Assert.Equal("Medicinal Herb", unit.Spoken);
    }

    [Fact]
    public void NoDataPointInReachStaysItem()
    {
        var unit = Assert.Single(Gate(View(Pickup(1000 + PickupNamesGate.Reach + 40, 2100))).Read()!.Units);

        Assert.Null(unit.Name);
        Assert.Equal("Item", unit.Spoken);
    }

    [Fact]
    public void ADataPointWithNoItemStaysItem()
    {
        Assert.Equal("Item", Assert.Single(Gate(View(Pickup(5000, 5000))).Read()!.Units).Spoken);
    }

    [Fact]
    public void OfTwoDataPointsInReachTheNearerNamesIt()
    {
        var units = Gate(View(Pickup(1010, 2000), Pickup(1022, 2000))).Read()!.Units;

        Assert.Equal(["Medicinal Herb", "Old Coin"], units.Select(unit => unit.Spoken));
    }

    [Fact]
    public void ATakenDataPointIsSkipped()
    {
        var unit = Assert.Single(Gate(View(Pickup(1010, 2000)), taken: bit => bit == 3).Read()!.Units);

        Assert.Equal("Old Coin", unit.Spoken);
    }

    [Fact]
    public void OffAnotherFieldOrAnotherKindNothingChanges()
    {
        var view = View(Pickup(1000, 2000), new FieldUnit(FieldKind.Examinable, 1000, 0, 2000));

        Assert.Same(view, Gate(view, on: false).Read());
        var elsewhere = view with { MapId = 1 };
        Assert.Same(elsewhere, Gate(elsewhere).Read());
        Assert.Null(Gate(view).Read()!.Units[1].Name);
    }

    [Fact]
    public void ANameAlreadyGivenIsKept()
    {
        var unit = Assert.Single(Gate(View(Pickup(1000, 2000) with { Name = "Mine" })).Read()!.Units);

        Assert.Equal("Mine", unit.Name);
    }

    [Fact]
    public void AnUnknownItemNameStaysItem()
    {
        var gate = new PickupNamesGate(new ViewField(View(Pickup(1000, 2000))), _ => (150, 2), Table, _ => null,
            _ => null, () => true, _ => null);

        Assert.Equal("Item", Assert.Single(gate.Read()!.Units).Spoken);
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
                    Assert.True(MathF.Sqrt((dx * dx) + (dz * dz)) > 2 * PickupNamesGate.Reach,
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

    private static PickupNamesGate StudyGate(FieldView view, bool on, Func<string, string?>? words = null) => new(
        new ViewField(view), map => map == Study ? (16, 1) : null, PickupTable.From(StudyJson), ItemName, _ => null,
        () => on, words ?? (_ => null));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAccessPointWithNoItemIsSomethingToExamineNotAPickup(bool on)
    {
        var view = new FieldView(0, 0, 0, 0,
            [Pickup(692, 223), new FieldUnit(FieldKind.Examinable, 681.7f, 15, 220), Pickup(328, 280)], MapId: Study);

        var units = StudyGate(view, on).Read()!.Units;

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
        var gate = new PickupNamesGate(new ViewField(view), map => map == 26 ? (11, 7) : null, table, ItemName,
            _ => null, () => true, _ => "Words");

        var unit = Assert.Single(gate.Read()!.Units);

        Assert.Equal(FieldKind.Pickup, unit.Kind);
        Assert.Equal("Medicinal Herb", unit.Spoken);
    }

    [Fact]
    public void AnAccessPointTakesItsLabelsWords()
    {
        var view = new FieldView(0, 0, 0, 0, [Pickup(328, 280)], MapId: Study);

        var unit = Assert.Single(StudyGate(view, on: false,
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
