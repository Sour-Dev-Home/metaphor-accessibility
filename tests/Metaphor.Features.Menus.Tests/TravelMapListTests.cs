using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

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
        };
    }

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
