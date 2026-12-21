using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The area overview's keys and chords (#2169): in free roam with the setting on, the overview key says the
/// overview, hidden from the game; otherwise everything reaches the game. The doors one by one are the field's "tell me
/// more" key's since #1037 (<see cref="FieldMoreKeyTests"/>). Made-up maps and positions.</summary>
[Trait("Category", "Unit")]
public sealed class AreaOverviewControlTests
{
    private const int Rb = 0x0800;
    private const int Y = 0x1000;
    private const int X = 0x8000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ViewField field = new();
    private readonly VisitedExits visited = new(null, _ => { });
    private bool on = true;

    [Fact]
    public void TheOverviewKeySaysTheOverviewAndIsHidden()
    {
        var control = Control();

        Assert.Empty(control.Keys([OverviewBindings.Default.Key]));
        control.Keys([OverviewBindings.Default.Key]);

        Assert.Equal(["This area: 1 door, not visited; 1 person."], Said());
    }

    [Fact]
    public void TheDetailsSayTheDoorsAndAVisitedOneIsSaidSo()
    {
        visited.Mark(7, 0, 300);

        Assert.Equal("Doors: Door, 3 steps ahead, visited.", Control().Details());
    }

    // #1037: F3 and RB with X are the field's "tell me more" key now, not the overview's.
    [Fact]
    public void TheDetailsKeyAndChordAreLeftToTheTellMeMoreKey()
    {
        var control = Control();

        Assert.Equal([OverviewBindings.Default.DetailsKey], control.Keys([OverviewBindings.Default.DetailsKey]));
        control.Pad(0, Rb, made: true);
        Assert.Equal(Rb | X, control.Pad(0, Rb | X, made: true));

        Assert.Empty(Said());
    }

    [Fact]
    public void TheChordSaysTheOverviewAndHidesOnlyTheFaceButton()
    {
        var control = Control();

        control.Pad(0, Rb, made: true);
        Assert.Equal(Rb, control.Pad(0, Rb | Y, made: true));

        Assert.Equal(["This area: 1 door, not visited; 1 person."], Said());
    }

    [Fact]
    public void OffOrOutOfFreeRoamTheKeyReachesTheGame()
    {
        var control = Control();
        on = false;
        Assert.Equal([OverviewBindings.Default.Key], control.Keys([OverviewBindings.Default.Key]));
        control.Keys([]);
        on = true;
        field.Roaming = false;
        Assert.Equal([OverviewBindings.Default.Key], control.Keys([OverviewBindings.Default.Key]));
        Assert.Equal(Rb | Y, control.Pad(0, Rb | Y, made: true));

        Assert.Empty(Said());
    }

    [Fact]
    public void EachReadOfTheKeysFollowsTheDoorsGoneThrough()
    {
        long now = 0;
        var control = new AreaOverviewControl(
            field, view => view, announcer, _ => true, () => true, () => OverviewBindings.Default, visited)
        {
            Visits = new ExitVisits(field, visited, () => true, () => now),
        };

        control.Keys([]);
        now += ExitVisits.SettleMilliseconds;
        control.Keys([]);
        field.View = field.View with { MapId = 8 };
        control.Keys([]);

        Assert.True(visited.Visited(7, 0, 300));
    }

    [Fact]
    public void PassersByAreLeftOutWhileThatSettingIsOn()
    {
        var passerBy = new FieldUnit(FieldKind.Person, 0, 0, 900, Id: "npc-2-1");
        field.View = field.View with { Units = [.. field.View.Units, passerBy] };
        var hiding = true;
        var control = new AreaOverviewControl(
            field, view => view, announcer,
            feature => feature != FieldFeature.HidePassersBy || hiding, () => true, () => OverviewBindings.Default,
            visited);

        Assert.Equal("This area: 1 door, not visited; 1 person.", control.Summary());
        hiding = false;
        Assert.Equal("This area: 1 door, not visited; 2 people.", control.Summary());
    }

    [Fact]
    public void ShopkeepersAreSaidOnlyWithTheirSettingOn()
    {
        var shops = false;
        var spots = new Dictionary<int, IReadOnlyList<PersonPlacement>>
        {
            [7] = [new("f_9999_001", 0, null, new(0, 0, 5000), Gates, Shop: true)],
        };
        var control = new AreaOverviewControl(
            field, view => view, announcer, feature => feature != FieldFeature.AreaOverviewShops || shops, () => true,
            () => OverviewBindings.Default, visited)
        {
            ShopSpots = map => spots.TryGetValue(map, out var list) ? list : [],
        };

        Assert.Equal("This area: 1 door, not visited; 1 person.", control.Summary());
        shops = true;
        Assert.Equal("This area: 1 door, not visited; 1 person, a shopkeeper.", control.Summary());
        field.View = field.View with { MapId = 8 };
        Assert.Equal("This area: 1 door, not visited; 1 person.", control.Summary());
    }

    // #2429: with the setting off, nothing changes.
    [Fact]
    public void QuestPeopleAreSaidOnlyWithTheirSettingOn()
    {
        var quests = false;
        var control = new AreaOverviewControl(
            field, view => view, announcer, feature => feature != FieldFeature.QuestPeople || quests, () => true,
            () => OverviewBindings.Default, visited)
        {
            QuestRoles = _ => _ => QuestRole.Gives,
        };

        Assert.Equal("This area: 1 door, not visited; 1 person.", control.Summary());
        quests = true;
        Assert.Equal("This area: 1 door, not visited; 1 person, a quest giver.", control.Summary());
    }

    private static readonly PlacementGates Gates =
        new(PlacementGates.AllSlots, PlacementGates.AllWeekdays, PlacementGates.AllWeather, [], [], [], null, [], 0);

    private AreaOverviewControl Control() => new(
        field, view => view, announcer, feature => feature == FieldFeature.AreaOverview && on, () => true,
        () => OverviewBindings.Default, visited);

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private sealed class ViewField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public FieldView View { get; set; } = new(
            0, 0, 0, 0, [new FieldUnit(FieldKind.Door, 0, 0, 300), new FieldUnit(FieldKind.Person, 0, 0, 5000)],
            MapId: 7);

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => View;

        public int? MapId() => View.MapId;

        public FieldPose? ReadPose() => View.Pose;
    }
}
