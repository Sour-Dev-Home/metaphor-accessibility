using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The "Skip?" menu Start, Escape or a click opens in a 2D cutscene (#809): it has no cursor and fetches no
/// message the mod sees, so <see cref="Opened"/> says the question and its two buttons, for the device the game draws
/// glyphs for (#778), when a Start or Escape press, or the movie's pause (#1540), and the game's cue 4 land together
/// (the maintainer's decision of 2026-11-24: speak on Start while a movie plays; the cue stands in for "a movie
/// plays").</summary>
/// <remarks>Build 548ddc95 (Steam 18330018), docs/findings/movie-pause-open-static.md (update of 2026-12-01): the
/// menu's own signals, its component's request and its layout's animation 4768, come only as it closes, and the
/// Debug logs of 2026-11-29 paired every open with a Start press and cue 4 within 1 ms, and no other Start press with
/// cue 4. So this goes by a side effect rather than the screen's identity (judgement rule 5): no game signal of the
/// open is known. The cue comes from the UI-sound play in <c>.ecode</c>, a hook that ships in every build
/// (docs/findings/skip-menu-open-ui-sound.md), so this speaks in every build too. Escape opened the menu with cue 4
/// once in the 2026-12-01c log, and no other of 12 logged Escape presses had cue 4. The words are the mod's own;
/// confirm is A on a pad or Space on the keyboard, as on the game-over screen (#623); B, Escape and C all go back
/// (heard 2026-11-23). A mouse click opens the menu with no press (#1540, Debug log 2026-12-04b): there the movie
/// manager's pause (docs/findings/movie-hold-and-pause-static.md) and cue 4 land together, so a pause stands in for the
/// press. The words name the last pad or keyboard; whether the game draws mouse glyphs is [NEEDS VERIFICATION].
/// </remarks>
[FeatureSetting<MenusFeature>(MenusFeature.SkipSceneQuestion)]
public sealed class SkipSceneQuestion : IInputControls, IGameCueObserver, IMoviePauseCallObserver
{
    /// <summary>The skip menu's layout class.</summary>
    public const string Layout = "MoviePauseLayout@ui@app";

    /// <summary>The animation the layout starts as the menu closes, not as it opens.</summary>
    public const int CloseAnimation = 4768;

    /// <summary>The cue the game plays as the menu opens: the shared menu-open sound.</summary>
    public const int OpenCue = 4;

    /// <summary>The Start (Menu) button in the game's pad mask (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    /// </summary>
    public const int StartButton = 0x0008;

    /// <summary>Escape's virtual-key code: the keyboard's Start, which opened the menu with cue 4 in the 2026-12-01c log.
    /// </summary>
    public const int EscapeKey = 0x1B;

    /// <summary>Names the key Confirm is bound to now (#1506); the defaults' fixed names when unset. Before any press
    /// names a device the words name none (#1508).</summary>
    public BoundKeys KeyNames { get; init; } = BoundKeys.Defaults;

    // How far apart the press and the cue may land; the logs show at most 1 ms.
    private const long TogetherMilliseconds = 100;

    private readonly IAnnouncer announcer;
    private readonly LastInputDevice device;
    private readonly Func<long> millisecondsNow;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private readonly Dictionary<int, int> held = [];
    private bool escapeHeld;
    private long? startAt;
    private long? cueAt;

    /// <param name="announcer">Where the question is said, behind its setting.</param>
    /// <param name="device">The device the game draws button glyphs for, to name the buttons.</param>
    /// <param name="millisecondsNow">The clock that pairs a Start press with the cue.</param>
    /// <param name="on">Whether its setting is on; the pad's held buttons are tracked either way, so a press is never
    /// missed after it turns on.</param>
    public SkipSceneQuestion(IAnnouncer announcer, LastInputDevice device, Func<long> millisecondsNow, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        ArgumentNullException.ThrowIfNull(on);
        this.announcer = announcer;
        this.device = device;
        this.millisecondsNow = millisecondsNow;
        this.on = on;
    }

    /// <summary>Takes a pad read and notes a new Start press; hands the buttons on unchanged.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        bool open;
        lock (gate)
        {
            var pressed = buttons & ~held.GetValueOrDefault(pad);
            held[pad] = buttons;
            if ((pressed & StartButton) == 0 || !on())
            {
                return buttons;
            }
            startAt = millisecondsNow();
            open = Paired();
        }
        if (open)
        {
            Opened();
        }
        return buttons;
    }

    /// <summary>Takes a read of the keys held and notes a new Escape press; hands the keys on unchanged.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var escape = keys.Contains(EscapeKey);
        bool open;
        lock (gate)
        {
            var pressed = escape && !escapeHeld;
            escapeHeld = escape;
            if (!pressed || !on())
            {
                return keys;
            }
            startAt = millisecondsNow();
            open = Paired();
        }
        if (open)
        {
            Opened();
        }
        return keys;
    }

    /// <summary>Takes a movie pause call; a pause with cue 4 opens the menu, as a Start press does, so a mouse click's
    /// open is said too (#1540).</summary>
    public void Paused(int id, bool paused)
    {
        if (!paused)
        {
            return;
        }
        bool open;
        lock (gate)
        {
            if (!on())
            {
                return;
            }
            startAt = millisecondsNow();
            open = Paired();
        }
        if (open)
        {
            Opened();
        }
    }

    /// <summary>Takes a cue the game set; cue 4 with a Start press or a movie pause opens the menu.</summary>
    public void Played(int cue)
    {
        if (cue != OpenCue)
        {
            return;
        }
        bool open;
        lock (gate)
        {
            cueAt = millisecondsNow();
            open = Paired();
        }
        if (open)
        {
            Opened();
        }
    }

    /// <summary>Says the question as the menu opens.</summary>
    public void Opened()
    {
        // Both devices say Confirm's and Cancel's bound keys or pad buttons (#1506). That this screen takes Confirm
        // (action 4) and Cancel (action 5) rather than other actions with those keys is [NEEDS VERIFICATION] by ear. A
        // cleared Confirm says "Confirm". The game's press test always takes Escape for Cancel, but no fixed pad button
        // (docs/findings/pad-confirm-cancel-bindings-static.md), so a cleared Cancel says Escape on the keyboard and
        // "back" on the pad.
        var (confirm, back) = device.Known switch
        {
            InputDevice.Keyboard => (KeyNames.Name(GameActions.Confirm) is var key and not KeyWords.Unassigned
                ? key
                : "Confirm", KeyNames.Name(GameActions.Cancel) is var cancel and not KeyWords.Unassigned
                ? cancel
                : "Escape"),
            InputDevice.Controller => (KeyNames.PadName(GameActions.Confirm) is var button and not KeyWords.Unassigned
                ? button
                : "Confirm", KeyNames.PadName(GameActions.Cancel) is var padBack and not KeyWords.Unassigned
                ? padBack
                : "back"),
            _ => ("Confirm", "back"),
        };
        announcer.Announce(new Announcement($"Skip scene? {confirm} to skip, {back} to keep watching.", Interrupt: true)
        {
            Kind = SpeechKind.Navigation,
        });
    }

    // Whether the latest Start press (or pause) and cue 4 landed together; a pair is used once. Called under the gate.
    private bool Paired()
    {
        if (startAt is not { } start || cueAt is not { } cue || Math.Abs(start - cue) > TogetherMilliseconds)
        {
            return false;
        }
        (startAt, cueAt) = (null, null);
        return true;
    }
}
