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

    private sealed class FakeSpeech : IArchetypeNodeSpeech
    {
        public Dictionary<int, string> States { get; } = [];
        public List<int?> Quieted { get; } = [];

        public string? Line(int id) => id is 2 or 5 or 7 or 9 ? $"Archetype {id}, Line, rank 1" : null;

        public void Quiet(int? id) => Quieted.Add(id);

        public string? State(int id) => States.GetValueOrDefault(id);
    }

    private sealed class FakeView : IArchetypeTreeView
    {
        public bool TakesInput { get; set; } = true;
        public string InputNote => "takes no input: mode=0 ready=0";
        public int? Focused { get; set; }
        public IReadOnlyList<ArchetypeTreeNode> Nodes { get; set; } = [];
        public bool Lands { get; set; } = true;
        public List<int> Moves { get; } = [];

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

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void UAndYStepTheCursorThroughTheArchetypesInTreeOrder()
    {
        var keys = new TravelMapKeys(list, () => TravelMapBindings.Default);
        view.Focused = 5;
        speech.States[9] = "not studied";
        speech.States[5] = "studied";
        speech.States[2] = "studied";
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
        Assert.Equal(
            ["Archetype 9, Line, rank 1, not studied, 3 of 3", "Archetype 5, Line, rank 1, studied, 2 of 3",
                "Archetype 2, Line, rank 1, studied, 1 of 3"],
            Said());
    }

    [Fact]
    public void AStepWrapsWithFirstAndLast()
    {
        view.Focused = 9;
        speech.States[2] = "studied";
        speech.States[9] = "studied";
        Frame();
        list.Step(1);
        Frame();
        Frame();
        list.Step(-1);
        Frame();
        Frame();

        Assert.Equal(["First. Archetype 2, Line, rank 1, studied, 1 of 3", "Last. Archetype 9, Line, rank 1, studied, 3 of 3"],
            Said());
    }

    [Fact]
    public void TheStepQuietsTheFocusLineThenClearsItOnceSaid()
    {
        speech.States[2] = "studied";
        Frame();
        list.Step(1);
        Frame();
        Frame();

        Assert.Equal([2, null], speech.Quieted);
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
        Assert.Equal([2, null], speech.Quieted);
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
        Assert.Equal([2, null], speech.Quieted);
    }

    [Fact]
    public void ALandingWaitsForTheStudyStateThenSpeaksWithoutIt()
    {
        Frame();
        list.Step(1);
        for (var i = 0; i < ArchetypeTreeList.StateFrames; i++)
        {
            Frame();
            Assert.Empty(Said());
        }
        Frame();
        Assert.Empty(Said());
        Frame();

        Assert.Equal(["Archetype 2, Line, rank 1, 1 of 3"], Said());
        Assert.Contains(notes, note => note.StartsWith("archetype tree: landed on 2 (node state 0)", StringComparison.Ordinal));
    }

    [Fact]
    public void AMissedJumpMovesAgainThenSpeaksAndNotes()
    {
        view.Lands = false;
        Frame();
        list.Step(1);
        for (var i = 0; i <= ArchetypeTreeList.MoveFrames; i++)
        {
            Frame();
        }

        Assert.Equal(ArchetypeTreeList.MoveFrames, view.Moves.Count);
        Assert.Equal(["Archetype 2, Line, rank 1, 1 of 3"], Said());
        Assert.Contains(notes, note => note.StartsWith("archetype tree: missed 2", StringComparison.Ordinal));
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
