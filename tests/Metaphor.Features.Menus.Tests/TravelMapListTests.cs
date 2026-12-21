using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The travel map's destination list (#1579): keys jump the pin to the places it can rest on, nearest first,
/// each said with its quests and position; the map's opening says where you are once, then only the count. Made-up
/// places and text only.</summary>
[Trait("Category", "Unit")]
public sealed class TravelMapListTests
{
    private const int Names = 4;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageFilesById files = new();
    private readonly FakeView view = new();
    private readonly List<MessageReference?> jumpedNames = [];
    private readonly HashSet<string> heardTips = [];
    private static readonly string[] NameTexts = ["Harbour", "Old Mill", "Fort", "Ruins", "Pass"];

    private int heardBefore;
    private long now = 10_000;
    private bool on = true;
    private readonly TravelMapList list;

    public TravelMapListTests()
    {
        files.Observe(new MessageFileCompiled("EN/message/Test_Places.msg", Names,
            string.Join("\n\n", NameTexts.Select((text, i) => $"@Test_Place_{i:000}\n{{\n{text}\n}}"))));
        // Harbour (0) is home; the fort is nearest, then the mill; the pass can't be picked yet.
        view.All =
        [
            Place(0, 0, 0, quests: 1),
            Place(1, 30, 0),
            Place(2, 10, 0, quests: 2),
            Place(3, 0, 50),
            Place(4, 5, 5, pickable: false),
        ];
        list = new TravelMapList(files, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => on)
        {
            FirstOpen = text => heardTips.Add(TravelMapList.TipId) && Say(text),
            KeyNames = () => ("U", "Y"),
            Jumped = jumpedNames.Add,
            Objective = () => objective,
            PinMoved = rested.Add,
            Note = notes.Add,
        };
    }

    private readonly List<string> notes = [];
    private readonly List<TravelPlace> rested = [];
    private ObjectivePlaceAnswer objective = new([], false, "No map known");

    private bool Say(string text)
    {
        announcer.Announce(new Announcement(text, Interrupt: false));
        return true;
    }

    private static TravelMapPlace Place(int id, float x, float y, int quests = 0, bool pickable = true) =>
        new(0, id, x, y, new MessageReference(Names, id), quests, pickable);

    private IEnumerable<Announcement> Lines => announcer.Said.Skip(heardBefore);

    private IEnumerable<string> Said() => Lines.Select(said => said.Text);

    private void Frame(int frames = 1)
    {
        for (var i = 0; i < frames; i++)
        {
            list.Frame(view);
            now += 16;
        }
    }

    private void Open()
    {
        view.Pin = (0, 0);
        Frame();
        heardBefore = announcer.Said.Count;
    }

    [Fact]
    public void TheFirstOpeningSaysWhereYouAreThePlacesAndTheKeysAndLaterOnesOnlyTheCount()
    {
        view.Pin = (0, 0);
        Frame(3);
        now += TravelMapList.OpenGapMilliseconds;
        Frame(3);

        Assert.Equal(
            ["Travel map. You're at Harbour. 4 places, nearest first, 1 more not available yet. U for the next place, " +
                "Y for the one before.",
                "Travel map, 4 places"],
            Said());
    }

    [Fact]
    public void NothingIsSaidOnOpeningUntilThePinIsOnAPlace()
    {
        Frame(3);

        Assert.Empty(Said());
    }

    [Fact]
    public void NextJumpsToThePlacesNearestFirstSayingQuestsAndPositionThenWrapsSayingFirst()
    {
        Open();

        foreach (var _ in Enumerable.Range(0, 4))
        {
            Assert.True(list.Step(1));
            Frame();
            view.Pin = (0, view.Jumps[^1].Id);
        }

        Assert.Equal([2, 1, 3, 0], view.Jumps.Select(place => place.Id));
        Assert.Equal(
            ["Fort, 2 quests, 2 of 4", "Old Mill, no quests, 3 of 4", "Ruins, no quests, 4 of 4",
                "First. Harbour, 1 quest, 1 of 4"],
            Said());
        Assert.All(Lines, said => Assert.True(said.Interrupt));
        Assert.Equal(view.Jumps.Select(place => place.Name), jumpedNames);
    }

    // #2242: the quests by state stand for the game's count where they are known.
    [Fact]
    public void AStepSaysTheQuestsByStateInPlaceOfTheCountWhereKnown()
    {
        var states = new TravelMapList(files, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => on)
        {
            QuestLine = (name, count) => count == 2 ? "quest to hand in" : null,
        };
        view.Pin = (0, 0);
        states.Frame(view);
        heardBefore = announcer.Said.Count;
        Assert.True(states.Step(1));
        states.Frame(view);

        Assert.Equal("Fort, quest to hand in, 2 of 4", Assert.Single(Said()));
    }

    [Fact]
    public void PreviousFromTheFirstWrapsSayingLast()
    {
        Open();

        list.Step(-1);
        Frame();

        Assert.Equal(["Last. Ruins, no quests, 4 of 4"], Said());
    }

    [Fact]
    public void AStepContinuesFromThePlaceThePinWasMovedTo()
    {
        Open();
        view.Pin = (0, 1);

        list.Step(1);
        Frame();

        Assert.Equal(3, view.Jumps.Single().Id);
    }

    [Fact]
    public void AStepWhileThePinIsOffEveryPlaceStartsAtTheNearest()
    {
        Open();
        view.Pin = null;

        list.Step(1);
        Frame();

        Assert.Equal(0, view.Jumps.Single().Id);
    }

    [Fact]
    public void AStepWhileTheMapTakesNoInputIsDropped()
    {
        Open();
        view.TakesInput = false;

        list.Step(1);
        Frame();
        view.TakesInput = true;
        Frame();

        Assert.Empty(view.Jumps);
        Assert.Empty(Said());
        Assert.Equal(["travel map: next key dropped: takes no input"], notes);
    }

    // By ear 2026-12-05 (#1579): U and Y did nothing with the pin on a place, likely in state 2 or 3, which the pointer
    // step runs in as in state 1 (docs/findings/travel-map-pin-jump-static.md).
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void UAndYStepThroughThePlacesInStatesTwoAndThree(int state)
    {
        view.TakesInput = TravelMapLayout.TakesInput(state, 1, campOpen: false);
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default);
        Open();

        Assert.Empty(keys.Keys([0x55]));
        Frame();
        keys.Keys([]);
        view.Pin = (0, view.Jumps[^1].Id);
        Assert.Empty(keys.Keys([0x59]));
        Frame();

        Assert.Equal([2, 0], view.Jumps.Select(place => place.Id));
        Assert.Equal(["Fort, 2 quests, 2 of 4", "Harbour, 1 quest, 1 of 4"], Said());
    }

    [Fact]
    public void AStepKeySoonAfterTheMapsFramesStoppedIsNoted()
    {
        Open();
        now += 5_000;

        Assert.False(list.Step(-1));
        now += TravelMapList.NoteMilliseconds;
        Assert.False(list.Step(-1));

        Assert.Equal(["travel map: previous key with no map frame for 5016 ms"], notes);
    }

    [Fact]
    public void ThePlaceLineAfterTheOpeningQueuesBehindIt()
    {
        var destination = new TravelMapDestination(files, announcer, new TextCleaner(TextCleanerRules.None), () => now);
        var opened = new TravelMapList(files, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => on)
        {
            FirstOpen = Say,
            Opened = destination.QueueNext,
        };
        view.Pin = (0, 0);

        opened.Frame(view);
        destination.Shown(new MessageReference(Names, 0), null);
        now += 100;
        destination.Shown(new MessageReference(Names, 2), null);

        Assert.Equal([false, false, true], announcer.Said.Select(said => said.Interrupt));
        Assert.Equal("Harbour", announcer.Said[1].Text);
    }

    [Fact]
    public void KeysAreTheListsOnlyWhileTheMapIsUpAndTheListIsOn()
    {
        Assert.False(list.Step(1));
        Open();
        Assert.True(list.Step(1));
        now += TravelMapList.UpMilliseconds;
        Assert.False(list.Step(1));
        Frame();
        on = false;
        Assert.False(list.Step(1));
    }

    [Fact]
    public void TheHelpLineNamesThePlacesNotYetAvailableWhileTheMapIsUp()
    {
        Assert.Null(list.HelpLine());
        Open();

        Assert.Equal("Travel map: 1 more place not available yet.", list.HelpLine());
    }

    [Fact]
    public void OffTheListDoesNothing()
    {
        on = false;
        view.Pin = (0, 0);
        Frame();

        Assert.Empty(Said());
    }

    [Fact]
    public void TheKeysStepAndAreKeptFromTheGameOnlyWhileTheMapIsUp()
    {
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default);
        const int U = 0x55;
        const int LB = 0x0400;
        const int Down = 0x0040;

        Assert.Equal([U], keys.Keys([U]));
        keys.Keys([]);
        Open();
        Assert.Empty(keys.Keys([U]));
        Frame();
        keys.Keys([]);
        Assert.Equal(0, keys.Pad(0, LB | Down, made: true) & Down);
        Frame();

        Assert.Equal([2, 1], view.Jumps.Select(place => place.Id));
    }

    [Fact]
    public void ThePreviousKeyAndPadUpStepBack()
    {
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default);
        const int Y = 0x59;
        const int LB = 0x0400;
        const int Up = 0x0010;
        Open();

        Assert.Empty(keys.Keys([Y]));
        Frame();
        keys.Keys([]);
        Assert.Equal(0, keys.Pad(0, LB | Up, made: true) & Up);
        Frame();

        Assert.Equal([3, 1], view.Jumps.Select(place => place.Id));
    }

    [Fact]
    public void WithNoPlaceToPickAStepSaysSoAndDoesNotJump()
    {
        view.All = [Place(0, 0, 0, pickable: false)];
        Open();

        list.Step(1);
        Frame();

        Assert.Empty(view.Jumps);
        Assert.Equal(["No places to pick"], Said());
    }

    [Fact]
    public void OnePlaceIsSaidInTheSingularAndAnUnnamedOneAsSuch()
    {
        view.All = [Place(0, 0, 0), new TravelMapPlace(0, 9, 1, 1, null, 0, false)];
        heardTips.Add(TravelMapList.TipId);
        view.Pin = (0, 9);
        Frame();
        view.All = [new TravelMapPlace(0, 9, 1, 1, null, 0, true)];

        list.Step(1);
        Frame();

        Assert.Equal(["Travel map, 1 place", "First. Unnamed place, no quests, 1 of 1"], Said());
    }

    // #1593: the objective key jumps to the field's answer, here the fort (2) as a later row's place.
    [Fact]
    public void TheObjectiveKeyJumpsToTheObjectivesPlaceSayingItIsTheNextObjective()
    {
        objective = new([new(1, 9), new(0, 2)], Ahead: true, null);
        Open();

        Assert.True(list.ToObjective());
        Frame();

        Assert.Equal([2], view.Jumps.Select(place => place.Id));
        Assert.Equal(["Fort, next objective, 2 quests"], Said());
        Assert.Equal(view.Jumps.Select(place => place.Name), jumpedNames);
    }

    [Fact]
    public void TheObjectiveKeySaysWhyWhenThereIsNoPlaceToJumpTo()
    {
        Open();
        list.ToObjective();
        Frame();
        objective = new([new(0, 4)], Ahead: false, null);
        list.ToObjective();
        Frame();

        Assert.Empty(view.Jumps);
        Assert.Equal(["No map known", TravelMapList.NotAvailableText], Said());
    }

    [Fact]
    public void OIsTheObjectiveKeyKeptFromTheGameOnlyWhileTheMapIsUp()
    {
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default);
        const int O = 0x4F;
        objective = new([new(0, 3)], Ahead: false, null);

        Assert.Equal([O], keys.Keys([O]));
        keys.Keys([]);
        Assert.False(list.ToObjective());
        Open();
        Assert.Empty(keys.Keys([O]));
        Frame();

        Assert.Equal([3], view.Jumps.Select(place => place.Id));
    }

    // #1787: LB with Menu, the field's objective chord, jumps there too, Menu kept from the game only while the map is
    // up; the Archetype Tree's copy has no objective chord.
    [Fact]
    public void LbWithMenuIsTheObjectiveChordKeptFromTheGameOnlyWhileTheMapIsUp()
    {
        const int lb = 0x0400;
        const int menu = 0x0008;
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default);
        objective = new([new(0, 3)], Ahead: false, null);

        Assert.Equal(lb | menu, keys.Pad(0, lb | menu, made: true));
        keys.Pad(0, 0, made: true);
        Open();
        Assert.Equal(menu, keys.Pad(0, menu, made: true));
        Assert.Equal(lb, keys.Pad(0, lb | menu, made: true));
        Frame();

        Assert.Equal([3], view.Jumps.Select(place => place.Id));
        Assert.Equal(lb | menu, new TravelMapKeys(list, () => TravelMapBindings.Default with { ObjectiveButton = 0 })
            .Pad(0, lb | menu, made: true));
    }

    [Fact]
    public void TheObjectiveKeyDoesNothingWithTheListOff()
    {
        Open();
        on = false;

        Assert.False(list.ToObjective());
    }

    [Fact]
    public void TheObjectiveKeyIsReadFromTheSettings()
    {
        var settings = ModSettings.Parse("""{ "keys": { "menus": { "travelMapObjectiveKey": "P" } } }""",
            SettingCatalogue.Empty, _ => { });

        Assert.Equal(0x50, TravelMapBindings.From(settings).ObjectiveKey);
        Assert.Equal(0x4F, TravelMapBindings.From(ModSettings.Defaults).ObjectiveKey);
    }

    [Fact]
    public void EachPlaceThePinRestsOnIsToldOnce()
    {
        Open();
        Frame(2);
        list.Step(1);
        Frame(2);

        Assert.Equal([new TravelPlace(0, 0), new TravelPlace(0, 2)], rested);
    }

    private sealed class FakeView : ITravelMapView
    {
        public IReadOnlyList<TravelMapPlace> All { get; set; } = [];

        public List<TravelMapPlace> Jumps { get; } = [];

        public (int Kind, int Id)? Pin { get; set; }

        public bool TakesInput { get; set; } = true;

        public IReadOnlyList<TravelMapPlace> Places(int kind) => kind == 0 ? All : [];

        public void Jump(TravelMapPlace place)
        {
            Jumps.Add(place);
            Pin = (place.Kind, place.Id);
        }
    }
}
