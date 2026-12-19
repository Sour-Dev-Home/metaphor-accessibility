using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The settings <c>field.pickups</c> (#949, #950, #1127) and <c>field.examineObjects</c> (#949): a list whose
/// setting is off isn't read at all, so no memory of it is touched and nothing that reads the field lists or sounds it;
/// one that is on is read and added to the field as read.</summary>
[Trait("Category", "Unit")]
public sealed class OptInListsGateTests
{
    private static readonly FieldUnit Door = new(FieldKind.Door, 0, 0, 300);
    private static readonly FieldUnit Pickup = new(FieldKind.Pickup, 0, 0, 200);
    private static readonly FieldUnit Thing = new(FieldKind.Examinable, 0, 0, 100);

    private readonly ViewField inner = new(new FieldView(0, 0, 0, 0, [Door], MapId: 7));

    [Fact]
    public void OffItNeverReadsAnOptInList()
    {
        var view = new OptInListsGate(inner, () => OptInLists.None).Read();

        Assert.Equal([Door], view!.Units);
        Assert.Equal(7, view.MapId);
        Assert.Empty(inner.Reads);
    }

    [Fact]
    public void PickupsOnReadsPickupsAroundTheView()
    {
        var view = new OptInListsGate(inner, () => OptInLists.Pickups).Read();

        Assert.Equal([Door, Pickup], view!.Units);
        Assert.Equal([OptInLists.Pickups], inner.Reads);
        Assert.Equal(7, inner.Around!.MapId);
    }

    [Fact]
    public void ObjectsOnReadsObjectsAlone()
    {
        var view = new OptInListsGate(inner, () => OptInLists.Objects).Read();

        Assert.Equal([Door, Thing], view!.Units);
        Assert.Equal([OptInLists.Objects], inner.Reads);
    }

    [Fact]
    public void BothOnReadBothInOneCall()
    {
        var view = new OptInListsGate(inner, () => OptInLists.Pickups | OptInLists.Objects).Read();

        Assert.Equal([Door, Pickup, Thing], view!.Units);
        Assert.Equal([OptInLists.Pickups | OptInLists.Objects], inner.Reads);
    }

    [Fact]
    public void ADirectReadAsksOnlyForTheListsThatAreOn()
    {
        var gate = new OptInListsGate(inner, () => OptInLists.Objects);

        Assert.Equal([Thing], gate.ReadOptIn(new FieldView(0, 0, 0, 0, []), OptInLists.Pickups | OptInLists.Objects));
        Assert.Empty(gate.ReadOptIn(new FieldView(0, 0, 0, 0, []), OptInLists.Pickups));
        Assert.Equal([OptInLists.Objects], inner.Reads);
    }

    // Each setting turns on its own list, and only that one.
    [Theory]
    [InlineData("""{ "field": { "pickups": false, "examineObjects": false } }""", OptInLists.None)]
    [InlineData("""{ "field": { "pickups": true, "examineObjects": false } }""", OptInLists.Pickups)]
    [InlineData("""{ "field": { "pickups": false, "examineObjects": true } }""", OptInLists.Objects)]
    [InlineData("""{ "field": { "pickups": true, "examineObjects": true } }""", OptInLists.Pickups | OptInLists.Objects)]
    public void EachSettingTurnsOnItsList(string json, OptInLists expected)
    {
        var settings = ModSettings.Parse(json, SettingCatalogue.From(
            Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<ExamineFeature>().Cast<Enum>())
                .Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())),
            _ => { });

        Assert.Equal(expected, OptInListsGate.From(settings));
    }

    [Fact]
    public void NoViewReadsNoList()
    {
        var empty = new ViewField(null);

        Assert.Null(new OptInListsGate(empty, () => OptInLists.Pickups | OptInLists.Objects).Read());
        Assert.Empty(empty.Reads);
    }

    private sealed class ViewField(FieldView? view) : IFieldReads
    {
        public List<OptInLists> Reads { get; } = [];

        public FieldView? Around { get; private set; }

        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists)
        {
            Reads.Add(lists);
            Around = around;
            return
            [
                .. lists.HasFlag(OptInLists.Pickups) ? [Pickup] : Array.Empty<FieldUnit>(),
                .. lists.HasFlag(OptInLists.Objects) ? [Thing] : Array.Empty<FieldUnit>(),
            ];
        }

        public int? MapId() => view?.MapId;

        public FieldPose? ReadPose() => null;
    }
}
