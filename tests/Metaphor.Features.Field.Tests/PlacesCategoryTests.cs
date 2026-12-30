using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The nearby list's places category (#2525): the whole area's doors and exits with their kind of shop and
/// whether they were gone through, stepped to and guided to; there only while its setting is on. Made-up maps, places
/// and positions.</summary>
[Trait("Category", "Unit")]
public sealed class PlacesCategoryTests
{
    private const int KeyG = 0x59;
    private const int KeyK = 0x4B;
    private const int KeyN = 0x4E;
    private const int KeyOpenBracket = 0xDB;

    private static readonly FieldUnit Shop = new(FieldKind.Door, 0, 0, 9000, "Door to Old Anvil");
    private static readonly FieldUnit Near = new(FieldKind.Door, 0, 0, 500, "Door to a home");
    private static readonly FieldExit Street = new("way", 0, 0, -2000, new(4, 0));

    private readonly RecordingAnnouncer announcer = new();
    private readonly TwoReads field = new();
    private readonly VisitedExits visited = new(null, _ => { });
    private readonly FieldControls controls;
    private bool on = true;
    private long now = 1000;

    public PlacesCategoryTests()
    {
        var overview = new AreaOverviewControl(
            field, view => view, announcer, _ => true, () => true, () => OverviewBindings.Default, visited)
        {
            Exits = new AreaExits(_ => [Street], _ => "Low Street", _ => null),
            ShopKind = (_, unit) => unit.Name == Shop.Name ? "weapon shop" : null,
        };
        controls = new FieldControls(
            () => FieldBindings.Default, feature => feature is not (FieldFeature.Compass or FieldFeature.ClockHours) &&
                (feature != FieldFeature.NearbyPlaces || on), field,
            new FieldPlace(new TextCleaner(TextCleanerRules.None)), announcer, new RecordingCues(), () => now)
        {
            Places = overview.Places,
        };
    }

    private IEnumerable<string> Said() => announcer.Said.Select(line => line.Text);

    [Fact]
    public void TheCategoryHoldsEveryDoorAndExitWithItsKindAndWhetherVisited()
    {
        visited.Mark(7, 0, 500);

        Press(KeyOpenBracket);
        Press(KeyN);

        Assert.Equal(
        [
            "Places in this area, 3",
            "Places in this area, 3. Door to a home, visited, 5 steps ahead. " +
            "Exit to Low Street, not visited, 20 steps behind. " +
            "Door to Old Anvil, weapon shop, not visited, 90 steps ahead",
        ], Said());
    }

    [Fact]
    public void SteppingToAFarShopAndTheGuideKeyGuidesThere()
    {
        Press(KeyOpenBracket);
        Press(KeyK);
        Press(KeyK);
        Press(KeyK);
        Press(KeyG);

        Assert.Equal("Guiding to Door to Old Anvil", Said().Last());
        Assert.True(controls.Beeping);
    }

    [Fact]
    public void WithTheSettingOffTheCategoryIsNotThere()
    {
        on = false;
        Press(KeyOpenBracket);

        Assert.Equal(["Examine, none nearby"], Said());
    }

    [Fact]
    public void TurnedOffWhileShownTheListIsEverythingAgain()
    {
        Press(KeyOpenBracket);
        on = false;
        Press(KeyN);

        Assert.Equal("1 nearby. Door to a home, 5 steps ahead", Said().Last());
    }

    [Fact]
    public void AnAreaWithNoPlacesSaysSo()
    {
        controls.Places = () => new(new(0, 0, 0, 0, []), _ => "");
        Press(KeyOpenBracket);

        Assert.Equal(["Places in this area, none"], Said());
    }

    // No read holds an exit that is no door, so its guidance never takes it for gone when it looks for it again.
    [Fact]
    public void GuidanceToAnExitComesBackAfterAnInterruption()
    {
        Press(KeyOpenBracket);
        Press(KeyK);
        Press(KeyK);
        Press(KeyG);
        Assert.Equal("Guiding to Exit to Low Street", Said().Last());

        field.Roaming = false;
        Wait(3000);
        field.Roaming = true;
        Wait(8000);

        Assert.True(controls.Beeping);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(FieldFeature.AreaOverview, true)]
    [InlineData(FieldFeature.NearbyPlaces, true)]
    public void VisitsAreKeptWhileEitherListSaysThem(FieldFeature? only, bool kept) =>
        Assert.Equal(kept, AreaOverviewControl.KeepsVisits(feature => feature == only));

    [Fact]
    public void ACategoryPressDoesNotReadWhoGivesQuests()
    {
        var reads = 0;
        controls.QuestRoles = _ =>
        {
            reads++;
            return null;
        };

        Press(KeyOpenBracket);
        Press(KeyOpenBracket);

        Assert.Equal(0, reads);
    }

    private void Wait(long milliseconds)
    {
        for (var end = now + milliseconds; now < end;)
        {
            now += Beacon.PollMilliseconds;
            controls.Keys([]);
        }
    }

    private void Press(int key)
    {
        controls.Keys([key]);
        controls.Keys([]);
    }

    private sealed class TwoReads : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => new(0, 0, 0, 0, [Near], MapId: 7);

        public FieldView? ReadArea() => new(0, 0, 0, 0, [Near, Shop, new(FieldKind.Chest, 0, 0, 100)], MapId: 7);

        public int? MapId() => 7;

        public FieldPose? ReadPose() => new(0, 0, 0, 0);
    }
}
