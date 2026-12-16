using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The Archetype Tree's list (#1728): the travel map list's keys (<see cref="TravelMapKeys"/>, the same
/// bindings) step through the archetypes the cursor can land on, in <see cref="ArchetypeTreeOrder"/> (line by line as
/// they sit on the tree, each from its base out: the maintainer's decision of 2026-12-07), wrapping with "First" or
/// "Last". The tree's cursor jumps to each through the game's own cursor move, and once it lands the step says the
/// archetype as <see cref="ArchetypeTreeFocus"/> does, with the rank the character has earned in it, and its position in
/// the list: "Wizard, rank 12, 5 of 39", "Knight, not studied, 25 of 39" (#1995). Moving the cursor by hand is left to <see cref="ArchetypeTreeFocus"/>, and a step
/// continues from the node under the cursor.</summary>
/// <remarks>The tree's frames come from the hook layer on the game's own thread (<see cref="Frame"/>); the keys only
/// leave a request, which the next frame carries out. Waits are in milliseconds, not frames: the 2026-12-07 session ran
/// the tree at about 200 frames a second, and its focus came 100 to 200 ms after the move (each re-move restarted the
/// game's hold on the snap, so a move every frame never landed). So a step moves once, again after
/// <see cref="RetryMilliseconds"/> if the cursor isn't there, and speaks after <see cref="GiveUpMilliseconds"/> without
/// it. Until it speaks no focus line of the tree's is said; then the node's own next one isn't, for
/// <see cref="QuietMilliseconds"/> or until the cursor moves by hand.
/// The node's state word is written to the report log on landing: 4 for an archetype the character has, 0 for one they
/// can study, 3 for one whose requirements aren't met (docs/findings/archetype-tree-character-and-buttons-static.md).
/// </remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ArchetypeTreeList)]
public sealed class ArchetypeTreeList : ISteppedList, IArchetypeTreeList, IArchetypeTreeShown
{
    /// <summary>How long after its last frame the tree counts as up, for the keys.</summary>
    public const long UpMilliseconds = 1000;

    /// <summary>How long after its last frame the tree still holds its chord's shoulder back (#1996): some frames at any
    /// playable rate, so a press on the screen after it isn't held.</summary>
    public const long HoldMilliseconds = 250;

    /// <summary>How long after its move a step moves the cursor once more if it isn't on the node.</summary>
    public const long RetryMilliseconds = 400;

    /// <summary>How long after its move a step speaks without the cursor on its node.</summary>
    public const long GiveUpMilliseconds = 1000;

    /// <summary>How long after a step spoke without landing the tree's focus lines stay quiet, for a late landing.
    /// </summary>
    public const long QuietMilliseconds = 1000;

    private readonly IArchetypeNodeSpeech speech;
    private readonly IAnnouncer announcer;
    private readonly Func<long> clock;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private long lastFrame = long.MinValue / 2;
    private int pending;
    private Jump? jump;
    private bool laidOut;

    // The last frame seen, the list on or off (#1995), and what it showed.
    private long lastShown = long.MinValue / 2;
    private bool takesInput;
    private int? character;
    private int? focused;
    private IReadOnlyList<int>? unnamed;

    // After a step spoke: its node, until when its next focus line stays quiet, and the node under the cursor then.
    private (int Id, long Until, int? Left)? lingering;

    // The node whose cost the game last gave, and the frame that asked, on the game's thread only (#933).
    private int? costed;
    private long lastCost = long.MinValue / 2;

    private sealed class Jump(ArchetypeTreeNode target, int position, int count, string? edge, long at)
    {
        public ArchetypeTreeNode Target { get; } = target;
        public int Position { get; } = position;
        public int Count { get; } = count;
        public string? Edge { get; } = edge;
        public long Moved { get; } = at;
        public bool Retried { get; set; }
    }

    /// <param name="speech">The tree's focus speech, for each archetype's name and earned rank.</param>
    /// <param name="announcer">Where the list speaks.</param>
    /// <param name="clock">Milliseconds, for whether the tree is up and how long a step waits.</param>
    /// <param name="on">Whether the list is on; off, frames and keys do nothing.</param>
    public ArchetypeTreeList(IArchetypeNodeSpeech speech, IAnnouncer announcer, Func<long> clock, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(on);
        this.speech = speech;
        this.announcer = announcer;
        this.clock = clock;
        this.on = on;
    }

    /// <summary>Why a step did nothing, or where it landed, for the report log.</summary>
    public Action<string>? Note { get; init; }

    /// <summary>Whether the tree has shown a frame in the last <see cref="UpMilliseconds"/>.</summary>
    public bool IsUp
    {
        get
        {
            var now = clock();
            lock (gate)
            {
                return now - lastFrame < UpMilliseconds;
            }
        }
    }

    /// <summary>Whether the tree took input in a frame of the last <see cref="HoldMilliseconds"/>, so its chord's
    /// shoulder is kept from the game.</summary>
    public bool HoldsShoulder
    {
        get
        {
            var now = clock();
            lock (gate)
            {
                return takesInput && now - lastShown < HoldMilliseconds;
            }
        }
    }

    public bool IsShown => WhileShown(() => true);

    public bool TakesInput => WhileShown(() => takesInput);

    public int? Character => WhileShown(() => character);

    public int? Focused => WhileShown(() => focused);

    public bool IsUnnamed(int id) => WhileShown(() => unnamed?.Contains(id) == true);

    private T? WhileShown<T>(Func<T?> last)
    {
        var now = clock();
        lock (gate)
        {
            return now - lastShown < UpMilliseconds ? last() : default;
        }
    }

    /// <summary>A next (<paramref name="direction"/> 1) or previous (-1) press. Returns whether the tree is up, so the
    /// key is the list's; the next frame jumps.</summary>
    public bool Step(int direction)
    {
        if (!on() || direction == 0)
        {
            return false;
        }
        var now = clock();
        lock (gate)
        {
            if (now - lastFrame >= UpMilliseconds)
            {
                return false;
            }
            pending = Math.Sign(direction);
            return true;
        }
    }

    bool ISteppedList.StepBy(int direction) => Step(direction);

    /// <summary>The tree has no objective key.</summary>
    public bool ToObjective() => false;

    /// <summary>One frame of the tree, on the game's thread: the focused node's cost from the game when it changes and
    /// the details want it (list on or off), any step asked for since the last frame, then the cursor's progress
    /// toward the step's node.</summary>
    public void Frame(IArchetypeTreeView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        TakeShown(view);
        TakeCost(view);
        TakeUnlock(view);
        if (!on())
        {
            Drop();
            return;
        }
        var now = clock();
        int step;
        bool gap;
        lock (gate)
        {
            gap = now - lastFrame >= UpMilliseconds;
            lastFrame = now;
            step = pending;
            pending = 0;
        }
        // A jump left when the tree's frames stopped (it closed) belongs to that visit, not this one.
        if (gap)
        {
            Drop();
            laidOut = false;
        }
        if (step != 0 && !view.TakesInput)
        {
            Note?.Invoke($"archetype tree: {(step > 0 ? "next" : "previous")} key dropped: {view.InputNote}");
        }
        else if (step != 0)
        {
            Start(view, step, now);
            return;
        }
        Linger(view, now);
        Follow(view, now);
    }

    // What this frame shows, for the focus speech: the tree's own step runs after it and fetches the focused node's name,
    // so the character is known by then. Which archetypes it doesn't name (#2011) is asked of the game once per focus,
    // character or visit, and again each frame until it can be.
    private void TakeShown(IArchetypeTreeView view)
    {
        var (input, whose, under) = (view.TakesInput, view.Character, view.Focused);
        var now = clock();
        bool same;
        lock (gate)
        {
            same = unnamed is not null && now - lastShown < UpMilliseconds && whose == character && under == focused;
        }
        var hidden = same ? null : view.Unnamed;
        lock (gate)
        {
            (lastShown, takesInput, character, focused) = (now, input, whose, under);
            unnamed = same ? unnamed : hidden;
        }
    }

    // Asks the game once per focus for the node's cost as the tree shows it (#933): the cost function is called on the
    // game's thread, in the tree's own step, as the tree's requirement panel calls it.
    private void TakeCost(IArchetypeTreeView view)
    {
        if (!speech.WantsCost)
        {
            costed = null;
            return;
        }
        var now = clock();
        var focused = view.Focused;
        // A new visit asks again: a bond's rank may have changed the discount since.
        var same = focused == costed && now - lastCost < UpMilliseconds;
        lastCost = now;
        if (same)
        {
            return;
        }
        costed = focused;
        if (focused is { } id)
        {
            speech.GameCost(id, view.StudyCost(id));
        }
    }

    // The panel's unlock condition for an archetype shown as Unknown (#2016), list on or off: the tree's own step filled
    // the panel in the call that fetched "Unknown", so the frame after that one reads this focus's, and each frame after
    // it until it can be read.
    private void TakeUnlock(IArchetypeTreeView view)
    {
        if (speech.WantsUnlock && view.Unlock is { } unlock)
        {
            speech.Unlock(unlock);
        }
    }

    // Forgets an unfinished jump and the focus lines it quieted.
    private void Drop()
    {
        bool had;
        lock (gate)
        {
            had = jump is not null || lingering is not null;
            jump = null;
            lingering = null;
        }
        if (had)
        {
            speech.Quiet(null, others: false);
        }
    }

    // After a step spoke, its node's next focus line stays quiet for QuietMilliseconds (the game's focus may come after
    // the step spoke: [NEEDS VERIFICATION] how late), unless the cursor moves by hand to another node first.
    private void Linger(IArchetypeTreeView view, long now)
    {
        (int Id, long Until, int? Left)? after;
        lock (gate)
        {
            after = lingering;
        }
        if (after is not { } waiting
            || (now < waiting.Until && (view.Focused == waiting.Id || view.Focused == waiting.Left)))
        {
            return;
        }
        lock (gate)
        {
            lingering = null;
        }
        speech.Quiet(null, others: false);
    }

    private void Start(IArchetypeTreeView view, int step, long now)
    {
        var named = view.Nodes.Select(node => (Node: node, Name: speech.Name(node.Id)))
            .Where(node => node.Name is not null)
            .Select(node => (node.Node, Name: node.Name!, At: view.Position(node.Node.Id)))
            .ToList();
        if (named.Count == 0)
        {
            announcer.Announce(new Announcement("No archetypes to pick", Interrupt: true));
            return;
        }
        if (!laidOut)
        {
            laidOut = true;
            Note?.Invoke("archetype tree: line bases " + string.Join("; ", named.GroupBy(node => node.Name.Line)
                .Select(line => line.OrderBy(node => node.Name.Rank).First())
                .Select(node => string.Create(CultureInfo.InvariantCulture,
                    $"{node.Name.Line} at {(node.At is { } at ? $"{at.X:0.#},{at.Y:0.#}" : "unread")}"))));
        }
        var order = ArchetypeTreeOrder.Of(named.Select(node => (node.Node.Id, node.Name, node.At)));
        var nodes = order.Select(id => named.First(node => node.Node.Id == id)).ToList();
        int? from;
        lock (gate)
        {
            from = jump?.Target.Id ?? lingering?.Id ?? view.Focused;
        }
        var at = from is { } id ? nodes.FindIndex(node => node.Node.Id == id) : -1;
        int index;
        string? edge = null;
        if (at < 0)
        {
            index = step > 0 ? 0 : nodes.Count - 1;
        }
        else
        {
            index = at + step;
            if (index >= nodes.Count)
            {
                (index, edge) = (0, "First");
            }
            else if (index < 0)
            {
                (index, edge) = (nodes.Count - 1, "Last");
            }
        }
        var target = nodes[index];
        speech.Quiet(target.Node.Id, others: true);
        lock (gate)
        {
            lingering = null;
            jump = new Jump(target.Node, index + 1, nodes.Count, edge, now);
        }
        if (view.Focused != target.Node.Id && !view.MoveTo(target.Node.Id))
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture, $"archetype tree: can't move to {target.Node.Id}"));
        }
    }

    // Lands the step's jump: once the node is under the cursor it speaks; until then it moves the cursor once more after
    // RetryMilliseconds, and speaks without landing after GiveUpMilliseconds.
    private void Follow(IArchetypeTreeView view, long now)
    {
        Jump? current;
        lock (gate)
        {
            current = jump;
        }
        if (current is null)
        {
            return;
        }
        var waited = now - current.Moved;
        if (view.Focused == current.Target.Id)
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"archetype tree: landed on {current.Target.Id} (node state {current.Target.State}) after {waited} ms"));
            Say(current, view.Focused, now);
            return;
        }
        if (waited >= GiveUpMilliseconds)
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"archetype tree: missed {current.Target.Id} after {waited} ms, under the cursor {view.Focused?.ToString(CultureInfo.InvariantCulture) ?? "none"}"));
            Say(current, view.Focused, now);
            return;
        }
        if (waited >= RetryMilliseconds && !current.Retried)
        {
            current.Retried = true;
            view.MoveTo(current.Target.Id);
        }
    }

    // Speaks the step; from here only the node's own next focus stays quiet, while lingering.
    private void Say(Jump done, int? focused, long now)
    {
        lock (gate)
        {
            if (jump == done)
            {
                jump = null;
            }
            lingering = (done.Target.Id, now + QuietMilliseconds, focused);
        }
        speech.Quiet(done.Target.Id, others: false);
        var said = string.Create(CultureInfo.InvariantCulture,
            $"{speech.Line(done.Target.Id) ?? "Archetype"}, {done.Position} of {done.Count}");
        announcer.Announce(new Announcement(done.Edge is null ? said : $"{done.Edge}. {said}", Interrupt: true));
    }
}
