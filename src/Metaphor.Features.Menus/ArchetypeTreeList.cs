using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the archetype tree hook calls on <see cref="ArchetypeTreeList"/>: a port the recording decorates
/// (#1872).</summary>
public interface IArchetypeTreeList
{
    /// <inheritdoc cref="ArchetypeTreeList.Frame"/>
    void Frame(IArchetypeTreeView view);
}

/// <summary>What the list needs from the tree's focus speech (<see cref="ArchetypeTreeFocus"/>).</summary>
public interface IArchetypeNodeSpeech
{
    /// <summary>Class id <paramref name="id"/>'s name, line and rank, or null when it isn't a used archetype.</summary>
    ArchetypeNodeName? Name(int id);

    /// <summary>The list's step says archetype <paramref name="id"/>: its next focus isn't said, and with
    /// <paramref name="others"/> (while the cursor is on its way) no other either; null clears it.</summary>
    void Quiet(int? id, bool others);

    /// <summary>"studied" or "not studied" once the tree has fetched archetype <paramref name="id"/>'s study state while
    /// it is focused; null before.</summary>
    string? State(int id);

    /// <summary>Whether the details say a MAG cost, so the list asks the game for the focused archetype's (#933).
    /// </summary>
    bool WantsCost { get; }

    /// <summary>The MAG studying archetype <paramref name="id"/> costs as the tree shows it, from the game; null when
    /// the game's cost function can't be called.</summary>
    void GameCost(int id, int? mag);
}

/// <summary>The Archetype Tree's list (#1728): the travel map list's keys (<see cref="TravelMapKeys"/>, the same
/// bindings) step through the archetypes the cursor can land on, in <see cref="ArchetypeTreeOrder"/> (line by line as
/// they sit on the tree, each from its base out: the maintainer's decision of 2026-12-07), wrapping with "First" or
/// "Last". The tree's cursor jumps to each through the game's own cursor move, and once it lands the step says the line
/// when it changes, the archetype and its rank, whether it is studied, and its place in the list: "Mage line, Wizard,
/// rank 2, studied, 5 of 39". Moving the cursor by hand is left to <see cref="ArchetypeTreeFocus"/>, and a step
/// continues from the node under the cursor.</summary>
/// <remarks>The tree's frames come from the hook layer on the game's own thread (<see cref="Frame"/>); the keys only
/// leave a request, which the next frame carries out. Waits are in milliseconds, not frames: the 2026-12-07 session ran
/// the tree at about 200 frames a second, and its focus came 100 to 200 ms after the move (each re-move restarted the
/// game's hold on the snap, so a move every frame never landed). So a step moves once, again after
/// <see cref="RetryMilliseconds"/> if the cursor isn't there, and speaks after <see cref="GiveUpMilliseconds"/> without
/// it. Until it speaks no focus line of the tree's is said; then the node's own next one isn't, for
/// <see cref="QuietMilliseconds"/> or until the cursor moves by hand.
/// The study state is the one the tree fetches as the node gains focus (System_Academy_24 or _02). Whether a node not
/// studied can be studied now or is still locked is [NEEDS VERIFICATION]: the node's state word is written to the
/// report log on landing to pin it (docs/findings/archetype-tree-cursor-jump-static.md).</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ArchetypeTreeList)]
public sealed class ArchetypeTreeList : ISteppedList, IArchetypeTreeList
{
    /// <summary>How long after its last frame the tree counts as up, for the keys.</summary>
    public const long UpMilliseconds = 1000;

    /// <summary>How long after its move a step moves the cursor once more if it isn't on the node.</summary>
    public const long RetryMilliseconds = 400;

    /// <summary>How long after its move a step speaks without the cursor on its node.</summary>
    public const long GiveUpMilliseconds = 1000;

    /// <summary>How long after landing a step waits for the study state before speaking without it.</summary>
    public const long StateMilliseconds = 100;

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

    // After a step spoke: its node, until when its next focus line stays quiet, and the node under the cursor then.
    private (int Id, long Until, int? Left)? lingering;

    // The node whose cost the game last gave, and the frame that asked, on the game's thread only (#933).
    private int? costed;
    private long lastCost = long.MinValue / 2;

    private sealed class Jump(ArchetypeTreeNode target, int position, int count, string? edge, string? line, long at)
    {
        public ArchetypeTreeNode Target { get; } = target;
        public int Position { get; } = position;
        public int Count { get; } = count;
        public string? Edge { get; } = edge;
        public string? Line { get; } = line;
        public long Moved { get; } = at;
        public bool Retried { get; set; }
        public long? Landed { get; set; }
    }

    /// <param name="speech">The tree's focus speech, for each archetype's name and study state.</param>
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
        TakeCost(view);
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
        var fromLine = at >= 0 ? nodes[at].Name.Line : (from is { } focused ? speech.Name(focused)?.Line : null);
        var line = fromLine == target.Name.Line ? null : target.Name.LineName is { } name ? $"{name} line" : null;
        speech.Quiet(target.Node.Id, others: true);
        lock (gate)
        {
            lingering = null;
            jump = new Jump(target.Node, index + 1, nodes.Count, edge, line, now);
        }
        if (view.Focused != target.Node.Id && !view.MoveTo(target.Node.Id))
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture, $"archetype tree: can't move to {target.Node.Id}"));
        }
    }

    // Lands the step's jump: once the node is under the cursor and its study state is known, or StateMilliseconds
    // after, it speaks; until then it moves the cursor once more after RetryMilliseconds, and speaks without landing
    // after GiveUpMilliseconds.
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
            if (current.Landed is null)
            {
                current.Landed = now;
                Note?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"archetype tree: landed on {current.Target.Id} (node state {current.Target.State}) after {waited} ms"));
            }
            if (speech.State(current.Target.Id) is { } state)
            {
                Say(current, state, view.Focused, now);
            }
            else if (now - current.Landed >= StateMilliseconds)
            {
                Say(current, null, view.Focused, now);
            }
            return;
        }
        if (waited >= GiveUpMilliseconds)
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"archetype tree: missed {current.Target.Id} after {waited} ms, under the cursor {view.Focused?.ToString(CultureInfo.InvariantCulture) ?? "none"}"));
            Say(current, null, view.Focused, now);
            return;
        }
        if (waited >= RetryMilliseconds && !current.Retried)
        {
            current.Retried = true;
            view.MoveTo(current.Target.Id);
        }
    }

    // Speaks the step; from here only the node's own next focus stays quiet, while lingering.
    private void Say(Jump done, string? state, int? focused, long now)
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
        var name = speech.Name(done.Target.Id);
        var said = string.Join(", ", new[]
        {
            done.Line, name?.Name ?? "Archetype",
            name is { } known ? string.Create(CultureInfo.InvariantCulture, $"rank {known.Rank}") : null, state,
            string.Create(CultureInfo.InvariantCulture, $"{done.Position} of {done.Count}"),
        }.OfType<string>());
        announcer.Announce(new Announcement(done.Edge is null ? said : $"{done.Edge}. {said}", Interrupt: true));
    }
}
