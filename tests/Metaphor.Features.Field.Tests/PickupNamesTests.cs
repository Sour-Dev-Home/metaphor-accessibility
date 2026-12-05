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
        new ViewField(view), map => map == Map ? (150, 2) : null, Table, ItemName, taken ?? (_ => null), () => on);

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
            _ => null, () => true);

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
