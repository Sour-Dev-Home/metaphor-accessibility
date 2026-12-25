using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The flag key (#1021, testing): during or right after a scene description, a press flags it in the report
/// log for fixing. Each press within the window steps the flag on: too long, wrong, missing something, too early, too
/// late (#2494), cleared, and round again; every step is logged, so the last line for a description is the flag that stands. The window is
/// <see cref="WindowMilliseconds"/> after the description was said or the last press, since the mod can't tell when
/// speech ends (#1424).</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.DescriptionFlags)]
public sealed class DescriptionFlags
{
    /// <summary>How long after a description, or after the last press on it, a press still flags it.</summary>
    public const long WindowMilliseconds = 30_000;

    /// <summary>Said by a press with no description in the window.</summary>
    public const string NothingToFlag = "No description to flag";

    /// <summary>The flag key's id in the list of tips heard.</summary>
    public const string TipId = "description-flag";

    // The kinds in the order presses step through them: the log's word, then what is said.
    private static readonly (string Kind, string Said)[] Kinds =
    [
        ("too-long", "Flagged: too long"),
        ("wrong", "Flagged: wrong"),
        ("missing", "Flagged: missing something"),
        ("too-early", "Flagged: too early"),
        ("too-late", "Flagged: too late"),
        ("cleared", "Flag cleared"),
    ];

    private readonly Func<long> milliseconds;
    private readonly Action<string> report;
    private readonly IAnnouncer announcer;
    private readonly Lock gate = new();
    private string? scene;
    private string places = "";
    private long lastAt;
    private int kind = -1;

    /// <param name="milliseconds">The clock, in milliseconds.</param>
    /// <param name="report">Where a flag is written: the report log.</param>
    /// <param name="announcer">Where a press's result is said.</param>
    public DescriptionFlags(Func<long> milliseconds, Action<string> report, IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(announcer);
        this.milliseconds = milliseconds;
        this.report = report;
        this.announcer = announcer;
    }

    /// <summary>Whether flags are taken now; off, <see cref="Said"/> keeps nothing and a press does nothing. On when
    /// omitted.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>A description was said: <paramref name="entries"/> of <paramref name="scene"/>'s card. It is what a
    /// press flags from now, starting at the first kind.</summary>
    public void Said(string scene, IReadOnlyList<SceneEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(entries);
        if (!On() || entries.Count == 0)
        {
            return;
        }
        lock (gate)
        {
            this.scene = scene;
            places = SceneProbe.Places(entries);
            lastAt = milliseconds();
            kind = -1;
        }
    }

    /// <summary>A press: steps the flag of the description in the window, logs it and says it; with none, says
    /// <see cref="NothingToFlag"/>.</summary>
    public void Press()
    {
        if (!On())
        {
            return;
        }
        string line;
        string said;
        lock (gate)
        {
            var now = milliseconds();
            if (scene is null || now - lastAt > WindowMilliseconds)
            {
                said = NothingToFlag;
                line = "";
            }
            else
            {
                kind = (kind + 1) % Kinds.Length;
                lastAt = now;
                line = $"description-flag scene={scene} {places} kind={Kinds[kind].Kind}";
                said = Kinds[kind].Said;
            }
        }
        if (line.Length > 0)
        {
            report(line);
        }
        announcer.Announce(new Announcement(said, Interrupt: true));
    }

    /// <summary>The tip said with the first description while flags are on, naming <paramref name="key"/>, or on a
    /// controller <paramref name="chord"/>, the pad chord as "LT and RT, then A" (#2162); null when what the device in
    /// use presses is unbound.</summary>
    public static string? TipText(int key, int chord = 0, InputDevice device = InputDevice.Keyboard)
    {
        var name = device == InputDevice.Controller
            ? BindingNames.SpokenButtons(chord & ShoulderTaps.Triggers) is { } held &&
                BindingNames.SpokenButtons(chord & ~ShoulderTaps.Triggers) is { } last ? $"{held}, then {last}," : null
            : BindingNames.SpokenKey(key);
        return name is null
            ? null
            : $"Press {name} during a description, or up to 30 seconds after, to flag it: once for too long, twice for " +
              "wrong, three times for missing something, four times for too early, five times for too late, six times " +
              "to clear.";
    }
}

/// <summary>The flag key's binding (#1021): <c>8</c> (<c>0x38</c>), anywhere in the game, with a pad chord since #1787
/// (<see cref="ButtonsBinding"/>). It is in no
/// game default (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md lists the digits 0 to 5, 7 and 9) and no
/// other mod default; the function keys are taken (F10 is Windows' menu key and F12 Steam's screenshot, as
/// <c>MenuKeys.ScreenKeysKey</c> says). The press is hidden from the game while flags are on.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.DescriptionFlags)]
public sealed class DescriptionFlagKey : IInputControls
{
    /// <summary><c>keys.dialogue.flagKey</c>.</summary>
    public static BoundKey Binding { get; } = new("dialogue", "flagKey", 0x38);

    /// <summary><c>keys.dialogue.flagButtons</c> (#1787): LT and RT held, then A (<c>0x0100</c>, <c>0x0200</c>,
    /// <c>0x4000</c>, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95), the mod's trigger layer
    /// beside the settings, help and mark chords. The triggers are held back from the game while it forms (the menus'
    /// shoulder hold), no single-button mod binding is A, and A is hidden while the chord is held.</summary>
    public static BoundKey ButtonsBinding { get; } = new("dialogue", "flagButtons", 0x0100 | 0x0200 | 0x4000);

    /// <summary>The pad chord in force, read on each pad read; 0 for none. None when omitted.</summary>
    public Func<int> Buttons { get; init; } = () => 0;

    private readonly Func<int> liveKey;
    private readonly Action press;
    private readonly KeyPress held = new();
    private readonly Lock gate = new();

    /// <param name="key">The key in force, read on each input read.</param>
    /// <param name="press">Steps the flag (<see cref="DescriptionFlags.Press"/>).</param>
    public DescriptionFlagKey(Func<int> key, Action press)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(press);
        liveKey = key;
        this.press = press;
    }

    /// <summary>Whether the key is taken now: off, every read reaches the game untouched, as with descriptions off.
    /// On when omitted.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>A press of the pad chord steps the flag as the key does (#1787); the chord is hidden while held.
    /// </summary>
    public int Pad(int pad, int buttons, bool made)
    {
        var chord = Buttons();
        if (!made || chord == 0 || !On())
        {
            return buttons;
        }
        var now = held.Holds(buttons, chord);
        bool pressed;
        lock (gate)
        {
            pressed = held.Update(pad, now);
        }
        if (pressed)
        {
            press();
        }
        // Not the triggers: they are held back while the chord forms, so the game never sees one let go.
        return now ? buttons & ~(chord & ~ShoulderTaps.Triggers) : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var key = liveKey();
        if (key == 0 || !On())
        {
            return keys;
        }
        var now = held.Holds(keys, key);
        bool pressed;
        lock (gate)
        {
            pressed = held.Update(KeyPress.KeyboardSource, now);
        }
        if (pressed)
        {
            press();
        }
        return now ? [.. keys.Where(k => k != key)] : keys;
    }
}
