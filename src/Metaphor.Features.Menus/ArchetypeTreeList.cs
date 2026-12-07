using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the list needs from the tree's focus speech (<see cref="ArchetypeTreeFocus"/>).</summary>
public interface IArchetypeNodeSpeech
{
    /// <summary>"&lt;archetype&gt;, &lt;line&gt;, rank &lt;n&gt;" for class id <paramref name="id"/>, or null when it
    /// isn't a used archetype.</summary>
    string? Line(int id);

    /// <summary>The next focus of archetype <paramref name="id"/> isn't said, since the list says it; null clears it.
    /// </summary>
    void Quiet(int? id);

    /// <summary>"studied" or "not studied" once the tree has fetched archetype <paramref name="id"/>'s study state while
    /// it is focused; null before.</summary>
    string? State(int id);
}

/// <summary>The Archetype Tree's list (#1728, the maintainer's decision of 2026-12-06): the travel map list's keys
/// (<see cref="TravelMapKeys"/>, the same bindings) step through the archetypes the cursor can land on, in tree order
/// (by class id, which is ClassName order: each line's ranks in turn), wrapping with "First" or "Last". The tree's
/// cursor jumps to each through the game's own cursor move, and once it lands the step says the archetype, its line and
/// rank, whether it is studied, and its place in the list: "Destroyer, Berserker, rank 2, studied, 5 of 12". Moving the
/// cursor by hand is left to <see cref="ArchetypeTreeFocus"/>, and a step continues from the node under the cursor.
/// </summary>
/// <remarks>The tree's frames come from the hook layer on the game's own thread (<see cref="Frame"/>); the keys only
/// leave a request, which the next frame carries out. The study state is the one the tree fetches as the node gains
/// focus (System_Academy_24 or _02), so the step waits up to <see cref="StateFrames"/> frames for it after landing.
/// Whether a node not studied can be studied now or is still locked is [NEEDS VERIFICATION]: the node's state word is
/// written to the report log on landing to pin it (docs/findings/archetype-tree-cursor-jump-static.md).</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ArchetypeTreeList)]
public sealed class ArchetypeTreeList : ISteppedList
{
    /// <summary>How long after its last frame the tree counts as up, for the keys.</summary>
    public const long UpMilliseconds = 1000;

    /// <summary>How many frames a step keeps moving the cursor toward its node before it gives up.</summary>
    public const int MoveFrames = 30;

    /// <summary>How many frames after landing a step waits for the study state before speaking without it.</summary>
    public const int StateFrames = 15;

    private readonly IArchetypeNodeSpeech speech;
    private readonly IAnnouncer announcer;
    private readonly Func<long> clock;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private long lastFrame = long.MinValue / 2;
    private int pending;
    private Jump? jump;

    private sealed class Jump(ArchetypeTreeNode target, int position, int count, string? edge)
    {
        public ArchetypeTreeNode Target { get; } = target;
        public int Position { get; } = position;
        public int Count { get; } = count;
        public string? Edge { get; } = edge;
        public int Frames { get; set; }
        public int Landed { get; set; } = -1;
    }

    /// <param name="speech">The tree's focus speech, for each archetype's line and study state.</param>
    /// <param name="announcer">Where the list speaks.</param>
    /// <param name="clock">Milliseconds, for whether the tree is up.</param>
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

    /// <summary>One frame of the tree, on the game's thread: any step asked for since the last frame, then the
    /// cursor's progress toward the step's node.</summary>
    public void Frame(IArchetypeTreeView view)
    {
        ArgumentNullException.ThrowIfNull(view);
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
        }
        if (step != 0 && !view.TakesInput)
        {
            Note?.Invoke($"archetype tree: {(step > 0 ? "next" : "previous")} key dropped: {view.InputNote}");
        }
        else if (step != 0)
        {
            // The step's move lands in this frame's hit test, after the hook; moving again now would recompute against
            // a scrolled view, so following waits for the next frame.
            Start(view, step);
            return;
        }
        Follow(view);
    }

    // Forgets an unfinished jump and the focus line it quieted.
    private void Drop()
    {
        bool had;
        lock (gate)
        {
            had = jump is not null;
            jump = null;
        }
        if (had)
        {
            speech.Quiet(null);
        }
    }

    private void Start(IArchetypeTreeView view, int step)
    {
        var nodes = view.Nodes.Where(node => speech.Line(node.Id) is not null).OrderBy(node => node.Id).ToList();
        if (nodes.Count == 0)
        {
            announcer.Announce(new Announcement("No archetypes to pick", Interrupt: true));
            return;
        }
        int? from;
        lock (gate)
        {
            from = jump?.Target.Id ?? view.Focused;
        }
        var at = from is { } id ? nodes.FindIndex(node => node.Id == id) : -1;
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
        speech.Quiet(target.Id);
        lock (gate)
        {
            jump = new Jump(target, index + 1, nodes.Count, edge);
        }
        if (view.Focused != target.Id && !view.MoveTo(target.Id))
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture, $"archetype tree: can't move to {target.Id}"));
        }
    }

    // Lands the step's jump: once the node is under the cursor and its study state is known, or after StateFrames, it
    // speaks; until then it moves the cursor again each frame, for MoveFrames, then speaks without moving.
    private void Follow(IArchetypeTreeView view)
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
        current.Frames++;
        if (view.Focused == current.Target.Id)
        {
            if (current.Landed < 0)
            {
                current.Landed = current.Frames;
                Note?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"archetype tree: landed on {current.Target.Id} (node state {current.Target.State}) after {current.Frames} frames"));
            }
            if (speech.State(current.Target.Id) is { } state)
            {
                Say(current, state);
            }
            else if (current.Frames - current.Landed >= StateFrames)
            {
                Say(current, null);
            }
            return;
        }
        if (current.Frames >= MoveFrames)
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"archetype tree: missed {current.Target.Id} after {current.Frames} frames, under the cursor {view.Focused?.ToString(CultureInfo.InvariantCulture) ?? "none"}"));
            Say(current, null);
            return;
        }
        view.MoveTo(current.Target.Id);
    }

    private void Say(Jump done, string? state)
    {
        lock (gate)
        {
            if (jump == done)
            {
                jump = null;
            }
        }
        speech.Quiet(null);
        var line = speech.Line(done.Target.Id) ?? "Archetype";
        var said = string.Join(", ", new[]
        {
            line, state, string.Create(CultureInfo.InvariantCulture, $"{done.Position} of {done.Count}"),
        }.OfType<string>());
        announcer.Announce(new Announcement(done.Edge is null ? said : $"{done.Edge}. {said}", Interrupt: true));
    }
}
