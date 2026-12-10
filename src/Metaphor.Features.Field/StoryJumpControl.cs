using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The dev-mode story jump (#1919): in free roam, F5 or RB with Right on the D-pad moves a test save's story to
/// the next objective row of the flag graph (<c>row-setters.json</c>), F6 or RB with Left to the row before, by asking
/// <see cref="StoryFlagWrites"/> for that row's <see cref="StoryJump.FlagsFor"/>; the field frame writes them, and the
/// objective guidance, which reads the flags, follows. Each press warns that it is for test saves. Without dev mode
/// (ADR 0034) the module makes none, and <see cref="StoryFlagWrites"/> refuses: this says so and writes nothing.
/// <para>The keys and chord: F5 and F6 are in no mod default and in no game default the saved table lists
/// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md); that the game binds neither is [NEEDS VERIFICATION],
/// as for F8 and F9. RB is the field's category layer, which uses only Down and Up (<see cref="FieldBindings"/>), so
/// Right and Left are free there; the game's mask puts RB at <c>0x0800</c>, Right at <c>0x0020</c> and Left at
/// <c>0x0080</c> (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, game build 548ddc95…, Steam 18330018).</para>
/// </summary>
[FeatureSetting<FieldFeature>(FieldFeature.ObjectiveGuidance)]
public sealed class StoryJumpControl : IInputControls
{
    /// <summary>F5: the next row.</summary>
    public const int NextKey = 0x74;

    /// <summary>F6: the row before.</summary>
    public const int PreviousKey = 0x75;

    /// <summary>RB, held for the pad's chords.</summary>
    public const int HoldButtons = 0x0800;

    /// <summary>With <see cref="HoldButtons"/>: the next row.</summary>
    public const int NextButton = 0x0020;

    /// <summary>With <see cref="HoldButtons"/>: the row before.</summary>
    public const int PreviousButton = 0x0080;

    /// <summary>What every press says first.</summary>
    public const string Warning = "Story jump, for test saves only.";

    private readonly Lock gate = new();
    private readonly IReadOnlyList<StoryRow> rows;
    private readonly Func<int, bool?> storyFlag;
    private readonly StoryFlagWrites writes;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> on;
    private readonly FreeRoamGate roam;
    private readonly Action<string>? log;
    private readonly KeyPress next = new();
    private readonly KeyPress previous = new();

    /// <summary>A jump over <paramref name="rows"/> from the row <paramref name="storyFlag"/>'s flags put the save at,
    /// asked of <paramref name="writes"/>, said through <paramref name="announcer"/> while <paramref name="on"/> and
    /// <paramref name="roam"/> say so, each request written to <paramref name="log"/>.</summary>
    public StoryJumpControl(IReadOnlyList<StoryRow> rows, Func<int, bool?> storyFlag, StoryFlagWrites writes,
        IAnnouncer announcer, Func<bool> on, FreeRoamGate roam, Action<string>? log)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(storyFlag);
        ArgumentNullException.ThrowIfNull(writes);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(roam);
        this.rows = rows;
        this.storyFlag = storyFlag;
        this.writes = writes;
        this.announcer = announcer;
        this.on = on;
        this.roam = roam;
        this.log = log;
    }

    /// <summary>Takes one read of the pad: the chord's press jumps; its last button is hidden while held.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var nextHeld = next.Holds(buttons, HoldButtons | NextButton);
        var previousHeld = previous.Holds(buttons, HoldButtons | PreviousButton);
        var acting = (nextHeld || previousHeld) && on() && roam.Open();
        bool forward;
        bool back;
        lock (gate)
        {
            forward = next.Update(pad, nextHeld && acting);
            back = previous.Update(pad, previousHeld && acting);
        }
        Act(forward, back);
        return acting ? buttons & ~((nextHeld ? NextButton : 0) | (previousHeld ? PreviousButton : 0)) : buttons;
    }

    /// <summary>Takes one read of the keys: a press jumps, and the held key is hidden.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var nextHeld = next.Holds(keys, NextKey);
        var previousHeld = previous.Holds(keys, PreviousKey);
        var acting = (nextHeld || previousHeld) && on() && roam.Open();
        bool forward;
        bool back;
        lock (gate)
        {
            forward = next.Update(KeyPress.KeyboardSource, nextHeld && acting);
            back = previous.Update(KeyPress.KeyboardSource, previousHeld && acting);
        }
        Act(forward, back);
        return acting
            ? [.. keys.Where(key => !(nextHeld && key == NextKey) && !(previousHeld && key == PreviousKey))]
            : keys;
    }

    /// <summary>Asks for the row after the current one (<paramref name="forward"/>) or before it, and says what
    /// happens.</summary>
    public void Jump(bool forward)
    {
        var current = StoryJump.Current(rows, storyFlag);
        if (StoryJump.Step(rows, current, forward) is not { } target ||
            StoryJump.FlagsFor(rows, target) is not { } flags)
        {
            Say(Warning + (forward ? " No objective row after this one." : " No objective row before this one."));
            return;
        }
        var row = target.ToString(CultureInfo.InvariantCulture);
        var asked = writes.Request(new(flags.On, flags.Off, written => Say(written
            ? "Story at objective row " + row + "."
            : "Story jump to row " + row + " failed: the flags weren't written.")));
        if (!asked)
        {
            Say(Warning + " It needs dev mode; nothing changed.");
            return;
        }
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"story jump: row {target} on={MainMissionFlags.Describe(flags.On)} off={MainMissionFlags.Describe(flags.Off)}"));
        Say(Warning + " Jumping to objective row " + row + " in free roam.");
    }

    private void Act(bool forward, bool back)
    {
        if (forward)
        {
            Jump(forward: true);
        }
        else if (back)
        {
            Jump(forward: false);
        }
    }

    private void Say(string line) => announcer.Announce(new Announcement(line, Interrupt: true));
}
