using System.Buffers.Binary;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Archetype Tree's list (#1728): the travel map list's keys step the tree's cursor from archetype to
/// archetype in class id order, each said once the cursor lands with its state and position. Made-up archetypes only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeTreeListTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly FakeSpeech speech = new();
    private readonly FakeView view = new();
    private readonly List<string> notes = [];
    private readonly ArchetypeTreeList list;
    private long now = 10_000;
    private bool on = true;

    public ArchetypeTreeListTests()
    {
        list = new ArchetypeTreeList(speech, announcer, () => now, () => on) { Note = notes.Add };
        // Shown out of order, with one with no name.
        view.Nodes = [new(9, 1), new(2, 0), new(5, 3), new(40, 0)];
    }

    // #1029: the screen keys ask whether the tree takes input; that must not wait on the list setting.
    [Fact]
    public void TheTreeTakingInputIsKnownWithTheListSettingOff()
    {
        on = false;

        list.Frame(view);

        Assert.True(list.TakesInput);
        view.TakesInput = false;
        list.Frame(view);
        Assert.False(list.TakesInput);
    }

    private sealed class FakeSpeech : IArchetypeNodeSpeech
    {
        // Two lines: Alpha (2 its base, 5) and Beta (9 its base, 7, 12).
        private static readonly Dictionary<int, ArchetypeNodeName> Names = new()
        {
            [2] = new("Archetype 2", 1, 1),
            [5] = new("Archetype 5", 1, 2),
            [9] = new("Archetype 9", 2, 1),
            [7] = new("Archetype 7", 2, 2),
            [12] = new("Archetype 12", 2, 3),
        };

        public Dictionary<int, string> Standings { get; } = [];
        public List<string> Quieted { get; } = [];

        public ArchetypeNodeName? Name(int id) => Names.GetValueOrDefault(id);

        public void Quiet(int? id, bool others) => Quieted.Add(id is null ? "-" : others ? $"{id}+" : $"{id}");

        public string? Line(int id) =>
            Name(id) is { } name ? Standings.TryGetValue(id, out var standing) ? $"{name.Name}, {standing}" : name.Name : null;

        public bool WantsCost { get; set; }
        public List<(int Id, int? Mag)> Costs { get; } = [];

        public void GameCost(int id, int? mag) => Costs.Add((id, mag));

        public bool WantsUnlock { get; set; }
        public ArchetypeUnlock? Unlocked { get; private set; }

        public void Unlock(ArchetypeUnlock unlock) => (Unlocked, WantsUnlock) = (unlock, false);
    }

    private sealed class FakeView : IArchetypeTreeView
    {
        public bool TakesInput { get; set; } = true;
        public string InputNote => "takes no input: mode=0 ready=0";
        public int? Focused { get; set; }
        public int? Character { get; set; }
        public IReadOnlyList<ArchetypeTreeNode> Nodes { get; set; } = [];
        public bool Lands { get; set; } = true;
        public List<int> Moves { get; } = [];
        public Dictionary<int, (float X, float Y)> Spots { get; } = [];

        public (float X, float Y)? Position(int id) => Spots.TryGetValue(id, out var spot) ? spot : null;

        public List<int> CostCalls { get; } = [];

        public int? StudyCost(int id)
        {
            CostCalls.Add(id);
            return id * 100;
        }

        public IReadOnlyList<int>? Hidden { get; set; }
        public int UnnamedReads { get; private set; }

        public IReadOnlyList<int>? Unnamed
        {
            get
            {
                UnnamedReads++;
                return Hidden;
            }
        }

        public ArchetypeUnlock? Condition { get; set; }
        public int UnlockReads { get; private set; }

        public ArchetypeUnlock? Unlock
        {
            get
            {
                UnlockReads++;
                return Condition;
            }
        }

        // The game's move puts the cursor on the node, and its own frame hit-tests it before the list's next frame.
        public bool MoveTo(int id)
        {
            Moves.Add(id);
            if (Lands)
            {
                Focused = id;
            }
            return true;
        }
    }

    private void Frame()
    {
        list.Frame(view);
        now += 16;
    }

    // Frames every 16 ms until the clock reads at least at - 16, then sets it to at for the next frame.
    private void Until(long at)
    {
        while (now + 16 < at)
        {
            Frame();
        }
        now = at;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // #933 by ear: the details said the table's MAG, not the discounted figure the screen shows; the game's own cost
    // function gives it, asked once per focus on the game's thread, the list on or off.
    [Fact]
    public void EachNewFocusAsksTheGameForItsCostOnce()
    {
        on = false;
        speech.WantsCost = true;
        view.Focused = 5;
        Frame();
        Frame();
        view.Focused = 9;
        Frame();

        Assert.Equal([5, 9], view.CostCalls);
        Assert.Equal([(5, 500), (9, 900)], speech.Costs);
    }

    [Fact]
    public void ANewVisitAsksAgainForTheSameFocus()
    {
        speech.WantsCost = true;
        view.Focused = 5;
        Frame();
        now += ArchetypeTreeList.UpMilliseconds;
        Frame();

        Assert.Equal([5, 5], view.CostCalls);
    }

    // #2011: asked of the game once per focus and character, the list on or off, so the focus speech knows as it speaks.
    [Fact]
    public void TheArchetypesTheTreeDoesNotNameAreAskedOncePerFocusAndCharacter()
    {
        on = false;
        (view.Focused, view.Character, view.Hidden) = (5, 1, [9]);
        Frame();
        Frame();

        Assert.Equal((1, 5), (view.UnnamedReads, list.Focused));
        Assert.True(list.IsUnnamed(9));
        Assert.False(list.IsUnnamed(5));

        (view.Character, view.Hidden) = (2, []);
        Frame();
        Assert.False(list.IsUnnamed(9));
        view.Focused = 9;
        Frame();
        now += ArchetypeTreeList.UpMilliseconds;
        Assert.Null(list.Focused);
        Frame();
        Assert.Equal(4, view.UnnamedReads);
    }

    // Unread, every archetype keeps its name, the last character's answer isn't kept, and the next frame asks again.
    [Fact]
    public void WhenTheGameCannotBeAskedNoArchetypeIsUnknown()
    {
        (view.Focused, view.Character, view.Hidden) = (5, 1, [9]);
        Frame();
        (view.Character, view.Hidden) = (2, null);
        Frame();

        Assert.False(list.IsUnnamed(9));
        view.Hidden = [5];
        Frame();
        Assert.True(list.IsUnnamed(5));
    }

    // #2016: read off the panel only for an Unknown archetype, the list on or off, until it can be read.
    [Fact]
    public void AnUnknownArchetypesUnlockConditionIsReadUntilItIsThere()
    {
        on = false;
        Frame();
        Assert.Equal(0, view.UnlockReads);

        speech.WantsUnlock = true;
        Frame();
        Assert.Null(speech.Unlocked);
        view.Condition = new("Maria", 5);
        Frame();
        Frame();

        Assert.Equal((new ArchetypeUnlock("Maria", 5), 2), (speech.Unlocked, view.UnlockReads));
    }

    // 0xbfcc40 gives ranks 1 to 8 the sprites 0x3fb to 0x402, and no rank -1.
    [Theory]
    [InlineData(0x3fb, 1)]
    [InlineData(0x402, 8)]
    [InlineData(0x3fa, null)]
    [InlineData(0x403, null)]
    [InlineData(-1, null)]
    [InlineData(null, null)]
    public void ARankIsReadFromItsSpriteAlone(int? sprite, int? rank) =>
        Assert.Equal(rank, ArchetypeTreeLayout.UnlockRank(sprite));

    [Fact]
    public void WithoutTheDetailsWantingItTheGameIsNotAskedForACost()
    {
        view.Focused = 5;
        Frame();

        Assert.Empty(view.CostCalls);
    }

    [Fact]
    public void UAndYStepTheCursorThroughTheArchetypesInTreeOrder()
    {
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default);
        view.Focused = 5;
        speech.Standings[9] = "not studied";
        speech.Standings[5] = "rank 12";
        speech.Standings[2] = "rank 20";
        Frame();

        Assert.Empty(keys.Keys([0x55]));
        Frame();
        Frame();
        keys.Keys([]);
        Assert.Empty(keys.Keys([0x59]));
        Frame();
        Frame();
        keys.Keys([]);
        Assert.Empty(keys.Keys([0x59]));
        Frame();
        Frame();

        // One move per step: the landing is checked from the next frame.
        Assert.Equal([9, 5, 2], view.Moves);
        // #1995: the earned rank and the position, no line and no place in it.
        Assert.Equal(
            ["Archetype 9, not studied, 3 of 3", "Archetype 5, rank 12, 2 of 3", "Archetype 2, rank 20, 1 of 3"], Said());
    }

    // The maintainer's decision of 2026-12-07: line by line as they sit on the tree, each from its base out.
    [Fact]
    public void TheOrderIsLineByLineAsTheySitThenOutFromEachBase()
    {
        ArchetypeNodeName Named(int line, int rank) => new("A", line, rank);

        // Line 2's base sits above line 1's; in line 2, rank 3 sits nearer the base than rank 2.
        var order = ArchetypeTreeOrder.Of(
        [
            (2, Named(1, 1), (0f, 100f)), (5, Named(1, 2), (50f, 100f)),
            (9, Named(2, 1), (0f, 0f)), (7, Named(2, 2), (200f, 0f)), (12, Named(2, 3), (100f, 0f)),
        ]);
        // Bases in one column go top to bottom; in one row, left to right.
        var row = ArchetypeTreeOrder.Of([(2, Named(1, 1), (300f, 0.4f)), (9, Named(2, 1), (0f, 0.6f))]);
        // Without every spot: by line number, then rank.
        var unread = ArchetypeTreeOrder.Of([(9, Named(2, 1), (0f, 0f)), (5, Named(1, 2), null), (2, Named(1, 1), (0f, 9f))]);

        Assert.Equal([9, 12, 7, 2, 5], order);
        Assert.Equal([9, 2], row);
        Assert.Equal([2, 5, 9], unread);
    }

    [Fact]
    public void AStepFollowsTheTreesLayout()
    {
        view.Nodes = [new(2, 0), new(5, 0), new(7, 0), new(9, 0), new(12, 0)];
        view.Spots[2] = (0, 100);
        view.Spots[5] = (50, 100);
        view.Spots[9] = (0, 0);
        view.Spots[7] = (200, 0);
        view.Spots[12] = (100, 0);
        view.Focused = 9;
        Frame();
        list.Step(1);
        Frame();
        Frame();

        Assert.Equal(["Archetype 12, 2 of 5"], Said());
        Assert.Contains(notes, note => note == "archetype tree: line bases 1 at 0,100; 2 at 0,0");
    }

    [Fact]
    public void AStepWrapsWithFirstAndLast()
    {
        view.Focused = 9;
        Frame();
        list.Step(1);
        Frame();
        Frame();
        list.Step(-1);
        Frame();
        Frame();

        Assert.Equal(["First. Archetype 2, 1 of 3", "Last. Archetype 9, 3 of 3"], Said());
    }

    [Fact]
    public void TheStepQuietsEveryFocusLineThenOnlyItsNodesOnceSaid()
    {
        Frame();
        list.Step(1);
        Frame();
        Frame();

        Assert.Equal(["2+", "2"], speech.Quieted);
    }

    // Review of #1728: a jump left when the tree closed came back on the next visit, and its quiet stayed set.
    [Fact]
    public void AJumpLeftWhenTheTreeClosedIsDroppedOnTheNextVisit()
    {
        view.Lands = false;
        Frame();
        list.Step(1);
        Frame();
        now += ArchetypeTreeList.UpMilliseconds;
        Frame();

        Assert.Equal([2], view.Moves);
        Assert.Equal(["2+", "-"], speech.Quieted);
        Assert.Empty(Said());
    }

    [Fact]
    public void TurningTheListOffDropsItsJump()
    {
        view.Lands = false;
        Frame();
        list.Step(1);
        Frame();
        on = false;
        Frame();
        on = true;
        Frame();

        Assert.Equal([2], view.Moves);
        Assert.Equal(["2+", "-"], speech.Quieted);
    }

    [Fact]
    public void ALandingSpeaksAtOnceAndNotesTheNodesState()
    {
        Frame();
        list.Step(1);
        Frame();
        Frame();

        Assert.Equal(["Archetype 2, 1 of 3"], Said());
        Assert.Contains(notes, note => note.StartsWith("archetype tree: landed on 2 (node state 0)", StringComparison.Ordinal));
    }

    // #1996: its chord's shoulder is held back only while it takes input, not on the screen after it.
    [Fact]
    public void TheShoulderIsHeldOnlyWhileTheTreeTakesInput()
    {
        Assert.False(list.HoldsShoulder);
        view.TakesInput = false;
        Frame();
        Assert.False(list.HoldsShoulder);
        view.TakesInput = true;
        list.Frame(view);
        Assert.True(list.HoldsShoulder);
        now += ArchetypeTreeList.HoldMilliseconds;
        Assert.False(list.HoldsShoulder);
    }

    // #1995: the focus speech asks whose tree is up, the list on or off.
    [Fact]
    public void TheTreesFramesSayWhoseItIsUntilTheyStop()
    {
        on = false;
        view.Character = 4;
        Assert.False(list.IsShown);
        Frame();

        Assert.True(list.IsShown);
        Assert.True(list.TakesInput);
        Assert.Equal(4, list.Character);
        now += ArchetypeTreeList.UpMilliseconds;
        Assert.False(list.IsShown);
        Assert.False(list.TakesInput);
        Assert.Null(list.Character);
    }

    // By ear 2026-12-07: at 200 frames a second, a move every frame for 30 frames never let the game's snap land, so
    // each step missed, spoke, and the tree's own focus line followed ~200 ms later.
    [Fact]
    public void AStepMovesOnceThenOnceMoreAndSpeaksAfterASecondWithoutLanding()
    {
        view.Lands = false;
        Frame();
        list.Step(1);
        var moved = now;
        Frame();
        for (var i = 0; i < 20; i++)
        {
            Frame();
        }
        Assert.Single(view.Moves);
        now = moved + ArchetypeTreeList.RetryMilliseconds;
        Frame();
        now = moved + ArchetypeTreeList.GiveUpMilliseconds - 1;
        Frame();
        Assert.Empty(Said());
        now = moved + ArchetypeTreeList.GiveUpMilliseconds;
        Frame();

        Assert.Equal([2, 2], view.Moves);
        Assert.Equal(["Archetype 2, 1 of 3"], Said());
        Assert.Contains(notes, note => note.StartsWith("archetype tree: missed 2", StringComparison.Ordinal));
    }

    // By ear 2026-12-07: "Berserker, Berserker, rank 1, 37 of 39" then the focus line "Berserker, Berserker, rank 1"
    // when the cursor landed after the step had spoken.
    [Fact]
    public void AfterAStepSpeaksItsNodesNextFocusStaysQuietForASecond()
    {
        view.Lands = false;
        Frame();
        list.Step(1);
        var moved = now;
        Frame();
        Until(moved + ArchetypeTreeList.GiveUpMilliseconds);
        var said = now;
        Frame();
        Assert.Single(Said());
        // Every focus while on the way, then only the node's own.
        Assert.Equal(["2+", "2"], speech.Quieted);
        view.Focused = 2;
        Until(said + ArchetypeTreeList.QuietMilliseconds - 1);
        Assert.Equal(["2+", "2"], speech.Quieted);
        Until(said + ArchetypeTreeList.QuietMilliseconds);
        Frame();

        Assert.Equal(["2+", "2", "-"], speech.Quieted);
    }

    // Review of this change: after a step spoke, a move by hand was muted for a second.
    [Fact]
    public void AMoveByHandAfterAStepEndsTheQuiet()
    {
        view.Lands = false;
        view.Focused = 9;
        Frame();
        list.Step(1);
        var moved = now;
        Frame();
        Until(moved + ArchetypeTreeList.GiveUpMilliseconds);
        Frame();
        view.Focused = 5;
        Frame();

        Assert.Equal(["2+", "2", "-"], speech.Quieted);
        list.Step(1);
        Frame();
        Assert.Equal(9, view.Moves.Last());
    }

    [Fact]
    public void AKeyWhileTheTreeTakesNoInputIsNoted()
    {
        view.TakesInput = false;
        Frame();
        list.Step(1);
        Frame();

        Assert.Empty(view.Moves);
        Assert.Equal(["archetype tree: next key dropped: takes no input: mode=0 ready=0"], notes);
    }

    [Fact]
    public void OffTheTreeTheKeysPassToTheGame()
    {
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default with { ObjectiveKey = 0 });

        Assert.Equal([0x55], keys.Keys([0x55]));
        Frame();
        now += ArchetypeTreeList.UpMilliseconds;
        Assert.Equal([0x4F], keys.Keys([0x4F]));
        Assert.Empty(view.Moves);
    }

    [Fact]
    public void OffTheListDoesNothing()
    {
        on = false;
        Frame();

        Assert.False(list.Step(1));
        Frame();
        Assert.Empty(view.Moves);
        Assert.False(list.ToObjective());
    }

    [Fact]
    public void TheLayoutReadsTheNodesTheCursorCanLandOn()
    {
        var items = new byte[4 * ArchetypeTreeLayout.NodeSize];
        int[][] raw = [[3, 1], [7, ArchetypeTreeLayout.Skipped], [0, 0], [59, 0]];
        for (var i = 0; i < raw.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(items.AsSpan(i * ArchetypeTreeLayout.NodeSize), raw[i][0]);
            BinaryPrimitives.WriteInt32LittleEndian(items.AsSpan((i * ArchetypeTreeLayout.NodeSize) + 4), raw[i][1]);
        }

        // Item 0 is class id 1 whatever its first int, as the hit test counts them.
        Assert.Equal([new ArchetypeTreeNode(1, 1)], ArchetypeTreeLayout.Read(4, items));
        Assert.Empty(ArchetypeTreeLayout.Read(59, items));
        Assert.Empty(ArchetypeTreeLayout.Read(5, items));
    }

    // #2011: the game's test is asked only of nodes the layout lists; one in the skipped state is unnamed without it.
    [Fact]
    public void TheLayoutReadsTheNodesTheTreeDoesNotName()
    {
        var items = new byte[5 * ArchetypeTreeLayout.NodeSize];
        int[][] raw = [[1, 3], [2, ArchetypeTreeLayout.Skipped], [3, 3], [0xffff, -1], [5, 4]];
        for (var i = 0; i < raw.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(items.AsSpan(i * ArchetypeTreeLayout.NodeSize), raw[i][0]);
            BinaryPrimitives.WriteInt32LittleEndian(items.AsSpan((i * ArchetypeTreeLayout.NodeSize) + 4), raw[i][1]);
        }
        List<int> asked = [];
        bool Secret(int id)
        {
            asked.Add(id);
            return id == 3;
        }

        Assert.Equal([2, 3], ArchetypeTreeLayout.Unnamed(5, items, Secret)!);
        Assert.Equal([1, 3, 5], asked);
        Assert.Null(ArchetypeTreeLayout.Unnamed(59, items, Secret));
        Assert.Null(ArchetypeTreeLayout.Unnamed(6, items, Secret));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(null, 1, false)]
    [InlineData(1, null, false)]
    public void TheTreeTakesInputInModeOneWhenReady(int? mode, int? ready, bool takes) =>
        Assert.Equal(takes, ArchetypeTreeLayout.TakesInput(mode, (byte?)ready));

    [Fact]
    public void TheMoveIsTheNodesSpotLessTheCursor() =>
        Assert.Equal((15f, -5f), ArchetypeTreeLayout.Delta((10f, 20f), (30f, 5f), (25f, 30f)));
}
