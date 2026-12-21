using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The chests and items of a whole area (#2171) and their keys: nearest first however far, opened chests and
/// taken pickups left out, "Nothing left to find here" when none, and the guide key picking the nearest. Made-up maps
/// and positions.</summary>
[Trait("Category", "Unit")]
public sealed class CollectablesTests
{
    private const int Rb = 0x0800;
    private const int B = 0x2000;
    private const int L3 = 0x0002;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ViewField field = new();
    private readonly List<BeaconTarget> guided = [];
    private bool on = true;
    private bool guidanceOn = true;

    private static FieldUnit Chest(float z, bool opened = false) =>
        new(FieldKind.Chest, 0, 0, z, Opened: opened);

    private static FieldUnit Pickup(float z, bool taken = false) =>
        new(FieldKind.Pickup, 0, 0, z, Taken: taken);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: 7);

    [Fact]
    public void TheWholeAreaIsListedNearestFirstFarBeyondTheNearbyRadius()
    {
        var far = Chest(9000);
        var near = Pickup(500);

        var left = Collectables.Left(View(far, near, new FieldUnit(FieldKind.Door, 0, 0, 100)));

        Assert.Equal([near, far], left.Select(thing => thing.Unit));
        Assert.True(left[1].Distance > Nearby.Radius);
    }

    [Fact]
    public void OpenedChestsAndTakenPickupsAreLeftOut()
    {
        var chest = Chest(800);

        var left = Collectables.Left(View(Chest(300, opened: true), Pickup(400, taken: true), chest));

        Assert.Equal([chest], left.Select(thing => thing.Unit));
    }

    [Fact]
    public void TheListSaysEachWithItsDistance()
    {
        Assert.Equal(
            "Chests and items, 2: Item, 5 steps ahead. Chest, 90 steps ahead.",
            Collectables.List(View(Chest(9000), Pickup(500))));
    }

    [Fact]
    public void WithNoneLeftTheAreaSaysSo()
    {
        Assert.Equal("Nothing left to find here", Collectables.List(View(Chest(300, opened: true), Pickup(2, true))));
        Assert.Equal("Nothing left to find here", Collectables.List(View()));
    }

    [Fact]
    public void TheListKeySaysTheListAndTheGuideKeyStartsGuidanceToTheNearest()
    {
        var near = Chest(1000);
        field.View = View(Chest(9000), near, Chest(300, opened: true));
        var control = Control();

        Assert.Empty(control.Keys([CollectableBindings.Default.ListKey]));
        control.Keys([]);
        Assert.Empty(control.Keys([CollectableBindings.Default.GuideKey]));

        Assert.Equal(near, Assert.Single(guided).Unit);
        Assert.StartsWith("Chests and items, 2: ", Assert.Single(Said()));
    }

    [Fact]
    public void GuidingWithNoneLeftSaysSoAndStartsNothing()
    {
        field.View = View(Chest(300, opened: true));
        var control = Control();

        control.Keys([CollectableBindings.Default.GuideKey]);

        Assert.Empty(guided);
        Assert.Equal(["Nothing left to find here"], Said());
    }

    [Fact]
    public void GuidingSkipsOneYouAlreadyStandAtAndSaysSoWhenItIsTheOnlyOne()
    {
        var here = Chest(50);
        var next = Chest(2000);
        field.View = View(here, next);
        Control().Guide();
        Assert.Equal(next, Assert.Single(guided).Unit);

        guided.Clear();
        field.View = View(here);
        Assert.Equal("Already next to Chest", Control().Guide());
        Assert.Empty(guided);
    }

    [Fact]
    public void GuidanceOffSaysSo()
    {
        field.View = View(Chest(1000));
        guidanceOn = false;

        Assert.Equal(AutoWalk.GuidanceOffText, Control().Guide());
    }

    [Fact]
    public void TheChordsActAndHideOnlyTheFaceButton()
    {
        field.View = View(Chest(1000));
        var control = Control();

        control.Pad(0, Rb, made: true);
        Assert.Equal(Rb, control.Pad(0, Rb | B, made: true));
        control.Pad(0, Rb, made: true);
        Assert.Equal(Rb, control.Pad(0, Rb | L3, made: true));

        Assert.Single(guided);
        Assert.StartsWith("Chests and items", Assert.Single(Said()));
    }

    [Fact]
    public void OffOrOutOfFreeRoamTheKeysReachTheGame()
    {
        field.View = View(Chest(1000));
        var control = Control();
        on = false;
        Assert.Equal([CollectableBindings.Default.GuideKey], control.Keys([CollectableBindings.Default.GuideKey]));
        control.Keys([]);
        on = true;
        field.Roaming = false;
        Assert.Equal([CollectableBindings.Default.ListKey], control.Keys([CollectableBindings.Default.ListKey]));
        Assert.Equal(Rb | B, control.Pad(0, Rb | B, made: true));

        Assert.Empty(guided);
        Assert.Empty(Said());
    }

    [Fact]
    public void TheKeysAreInKeyHelp()
    {
        var listed = FieldKeys.All.Where(entry => entry.Feature.Equals(FieldFeature.Collectables))
            .Select(entry => entry.Key.Does).ToList();

        Assert.Contains("Guide me to the nearest unopened chest or item in the area", listed);
        Assert.Contains("Say the chests and items left in the area", listed);
    }

    private CollectablesControl Control() => new(
        field, view => view, announcer, feature => feature == FieldFeature.Collectables && on,
        () => CollectableBindings.Default, target =>
        {
            if (!guidanceOn)
            {
                return false;
            }
            guided.Add(target);
            return true;
        });

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private sealed class ViewField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public FieldView View { get; set; } = new(0, 0, 0, 0, [], MapId: 7);

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => View;

        public int? MapId() => View.MapId;

        public FieldPose? ReadPose() => View.Pose;
    }

    // #2407: comma guides and 5 lists, as F4 and F10 do.
    [Theory]
    [InlineData(0xBC, 0x73)]
    [InlineData(0x35, 0x79)]
    public void TheSecondKeysDoWhatTheFKeysDo(int second, int key)
    {
        Assert.Empty(Control().Keys([key]));
        var expected = Said();
        var targets = guided.Count;
        announcer.Said.Clear();

        Assert.Empty(Control().Keys([second]));

        Assert.Equal(expected, Said());
        Assert.Equal(2 * targets, guided.Count);
    }

    // #2407: comma guides and 5 lists, as F4 and F10 do.
    [Theory]
    [InlineData(0xBC, 0x73)]
    [InlineData(0x35, 0x79)]
    public void TheSecondKeysDoWhatTheFKeysDo(int second, int key)
    {
        Assert.Empty(Control().Keys([key]));
        var expected = Said();
        var targets = guided.Count;
        announcer.Said.Clear();

        Assert.Empty(Control().Keys([second]));

        Assert.Equal(expected, Said());
        Assert.Equal(2 * targets, guided.Count);
    }
}
