using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The dev-mode live check of the world model (#1869 item 5): nothing made or read without the message log,
/// one comparison per map entered once the load has settled, and the lines it logs. Made-up maps and units only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class WorldModelCompareTests
{
    private static readonly WorldObjects Yard = WorldObjects.Parse(new MemoryStream(Encoding.UTF8.GetBytes("""
        {"format": 2, "fields": [{"field": "f_0150_002", "maps": [138], "objects": [
          {"kind": "npc", "name": "npc_000", "at": [100, 0, 100]},
          {"kind": "gather", "name": "gps_000", "at": [-500, 0, 0]},
          {"kind": "enemy", "name": "enemy_000", "at": [0, 0, 2000]}
        ]}]}
        """)))[0];

    private sealed class Field : IFieldReads
    {
        public int? Map { get; set; } = 138;

        public List<FieldUnit> Units { get; } = [];

        public int Reads { get; private set; }

        public bool InFreeRoam() => true;

        public FieldView? Read()
        {
            Reads++;
            return new(0, 0, 0, 0, [.. Units], MapId: Map);
        }

        public List<FieldUnit> OptIn { get; } = [];

        public bool Throws { get; set; }

        public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) =>
            Throws ? throw new InvalidOperationException() : lists == (OptInLists.Pickups | OptInLists.Objects) ? OptIn : [];

        public int? MapId()
        {
            Reads++;
            return Map;
        }

        public FieldPose? ReadPose() => null;
    }

    [Fact]
    public void WithoutTheMessageLogNothingIsMadeOrRead()
    {
        var field = new Field();

        Assert.Null(WorldModelCompare.For(null, field, _ => Yard, () => 0));
        Assert.Equal(0, field.Reads);
    }

    [Fact]
    public void AUnitWithNoModelObjectOfItsKindNearIsLoggedThenTheCount()
    {
        IReadOnlyList<FieldUnit> units =
        [
            new(FieldKind.Person, 150, 0, 120, Id: "a"),
            new(FieldKind.Person, 3000, 0, 0, Id: "b"),
            new(FieldKind.Pickup, -480, 0, 10, Id: "c"),
            new(FieldKind.Door, 9000, 0, 9000, Id: "d"),
        ];

        Assert.Equal(
        [
            "world model: map 138 f_0150_002: live Person b at (3000, 0, 0) not in the model; nearest npc npc_000 at 2901.7",
            "world model: map 138 f_0150_002: 3 live units, 2 in the model, 1 not; the model has 3 objects",
        ], WorldModelCompare.Compare(138, Yard, units));
    }

    [Fact]
    public void AMapNoReleasedFieldCoversSaysSo() =>
        Assert.Equal(["world model: map 7 has no released field in the model"], WorldModelCompare.Compare(7, null, []));

    [Fact]
    public void OnEnteringAMapItComparesOnceAfterTheLoadSettles()
    {
        var field = new Field();
        field.Units.Add(new(FieldKind.Enemy, 0, 0, 5000, Id: "e"));
        var lines = new List<string>();
        var now = 0L;
        var compare = WorldModelCompare.For(lines.Add, field, map => map == 138 ? Yard : null, () => now)!;

        foreach (var at in new long[] { 0, 1000, 2000, 3000, 4000, 5000, 6000 })
        {
            now = at;
            compare.Poll();
        }

        Assert.Equal(2, lines.Count);
        Assert.StartsWith("world model: map 138 f_0150_002: live Enemy e at (0, 0, 5000) not in the model", lines[0],
            StringComparison.Ordinal);

        field.Map = 7;
        foreach (var at in new long[] { 7000, 8000, 9000, 10000, 11000 })
        {
            now = at;
            compare.Poll();
        }

        Assert.Equal("world model: map 7 has no released field in the model", Assert.Single(lines.Skip(2)));
    }

    private static List<string> Run(Field field, params long[] times)
    {
        var lines = new List<string>();
        var now = 0L;
        var compare = WorldModelCompare.For(lines.Add, field, map => map == 138 ? Yard : null, () => now)!;
        foreach (var at in times)
        {
            now = at;
            compare.Poll();
        }
        return lines;
    }

    [Fact]
    public void ThePickupsAndObjectsListsAreComparedToo()
    {
        var field = new Field();
        field.OptIn.Add(new(FieldKind.Pickup, -510, 0, 5, Id: "p"));
        field.OptIn.Add(new(FieldKind.Examinable, 100, 0, 100, Id: "x"));

        var lines = Run(field, 0, 2000, 3000);

        Assert.Equal(
        [
            "world model: map 138 f_0150_002: live Examinable x at (100, 0, 100) not in the model",
            "world model: map 138 f_0150_002: 2 live units, 1 in the model, 1 not; the model has 3 objects",
        ], lines);
    }

    [Fact]
    public void AReadThatThrowsIsLoggedOnceAndTheMapLeftAlone()
    {
        var field = new Field { Throws = true };

        var lines = Run(field, 0, 2000, 3000, 4000);

        Assert.Equal(["world model: map 138 not checked: InvalidOperationException"], lines);
    }

    [Fact]
    public void ReadsCloserThanAPollApartAreSkipped()
    {
        var field = new Field();
        var now = 0L;
        var compare = WorldModelCompare.For(_ => { }, field, _ => Yard, () => now)!;

        compare.Poll();
        now = 999;
        compare.Poll();

        Assert.Equal(1, field.Reads);
    }

    [Fact]
    public void TheShippedModelHasTheReleasedFieldsObjects()
    {
        var camp = WorldObjects.ForMap(138);

        Assert.NotNull(camp);
        Assert.Equal("f_0150_002", camp.Field);
        Assert.Contains(camp.Objects, o => o.Kind == "gather");
    }
}
