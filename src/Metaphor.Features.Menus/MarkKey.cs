using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The mark key (#597): the player presses it when something was wrong or missing, anywhere in the game, and
/// it writes a numbered marker with the time to the report log and plays the mark cue, so whoever reads the log finds
/// the moment without the player describing it. Nothing is sent anywhere. While the feature is on, the key is dropped
/// from every keyboard read, so the game never sees it. The pad has a chord (#1167): holding LT and RT, then Menu, for a
/// second writes the same marker, and the game sees none of the three while they are all down. Safe to use from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.MarkKey)]
public sealed class MarkKey : IInputControls
{
    /// <summary>F8 (<c>0x77</c>), off the number row and away from the mod's letter keys. That the game binds nothing
    /// to F8 is <c>[NEEDS VERIFICATION]</c>: no saved source lists the game's keyboard map; the game's keyboard read
    /// lists F1 to F12 when held (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).</summary>
    public const int DefaultKey = 0x77;

    private readonly Lock gate = new();
    private readonly Func<ModSettings> settings;
    private readonly ICuePlayer cues;
    private readonly ISessionReport report;
    private readonly Func<long> millisecondsNow;
    private bool held;
    private bool interestingHeld;
    private bool padFired;
    private long? padHeldSince;
    private int marks;

    /// <param name="settings">The settings in force, read on each keyboard read: the feature's toggle and
    /// <c>keys.report.markKey</c>.</param>
    /// <param name="cues">Where the mark cue plays.</param>
    /// <param name="report">Where each marker is written.</param>
    /// <param name="millisecondsNow">The mod's clock (#1872), for the pad chord's hold.</param>
    public MarkKey(
        Func<ModSettings> settings, ICuePlayer cues, ISessionReport report, Func<long> millisecondsNow)
    {
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        this.millisecondsNow = millisecondsNow;
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(report);
        this.settings = settings;
        this.cues = cues;
        this.report = report;
    }

    /// <summary>The pad chord (#1167, moved by #1721): LT and RT held, then Menu (<c>0x0100</c>, <c>0x0200</c> and
    /// <c>0x0008</c> in the game's pad mask on build 548ddc95, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md),
    /// beside the settings chord (<see cref="MenuKeys.ChordButtons"/>, then View). The triggers are held back from the
    /// game while it forms (the module's shoulder hold), so Menu, which completes it, never reaches the game; no other
    /// mod chord is LT and RT with Menu (docs/raw-sources/action-default-pad-masks-by-log-2026-12-01c.md for the
    /// game's buttons). Until #1721 it was View and Menu, whose first button reached the game.</summary>
    public const int DefaultButtons = 0x0100 | 0x0200 | 0x0008;

    /// <summary>How long the chord is held before it marks, so it can't fire by accident.</summary>
    public const long HoldMilliseconds = 1000;

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var now = settings();
        var chord = now.Binding("report", "markButtons", DefaultButtons);
        var down = now.IsOn(MenusFeature.MarkKey) && chord != 0 && (buttons & chord) == chord;
        int number;
        lock (gate)
        {
            if (!down)
            {
                padHeldSince = null;
                padFired = false;
                return buttons;
            }
            var at = millisecondsNow();
            padHeldSince ??= at;
            if (padFired || at - padHeldSince < HoldMilliseconds)
            {
                return buttons & ~chord;
            }
            padFired = true;
            number = ++marks;
        }
        report.Mark(number);
        cues.Play(Cue.Mark);
        return buttons & ~chord;
    }

    /// <summary>F7 (<c>0x76</c>), the dev-mode "interesting" mark (#1586): beside F8, in no game default (the full table in
    /// docs/raw-sources/action-default-keys-by-log-2026-12-01c.md has no function keys) and no other mod default, as
    /// checked on #1586 (2026-12-04).</summary>
    public const int DefaultInterestingKey = 0x76;

    /// <summary>What the interesting mark says: that it saved no recording, so a player who meant F8, the key beside it
    /// with the same cue, hears the slip while the recorder still holds the moment (#1975).</summary>
    public const string InterestingText = "Marked as interesting, no recording";

    /// <summary>Dev mode only (#1586): told each press of <c>keys.report.interestingKey</c>
    /// (<see cref="DefaultInterestingKey"/>), which then also plays the mark cue and says <see cref="InterestingText"/>
    /// through <see cref="Speech"/>; the game never sees the key. None, and the key left to the game, when null.
    /// </summary>
    public Action? Interesting { get; init; }

    /// <summary>Where the interesting mark's word is said; nothing said when null.</summary>
    public IAnnouncer? Speech { get; init; }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var now = settings();
        var on = now.IsOn(MenusFeature.MarkKey);
        var key = now.Binding("report", "markKey", DefaultKey);
        key = SecondKey.Of(keys, key, MenuKeys.MarkSecondKey.From(now));
        var down = on && key != 0 && keys.Contains(key);
        var other = Interesting is null ? 0 : now.Binding("report", "interestingKey", DefaultInterestingKey);
        var otherDown = on && other != 0 && other != key && keys.Contains(other);
        int number;
        bool pressed;
        bool otherPressed;
        lock (gate)
        {
            pressed = down && !held;
            held = down;
            otherPressed = otherDown && !interestingHeld;
            interestingHeld = otherDown;
            number = pressed ? ++marks : 0;
        }
        if (pressed)
        {
            report.Mark(number);
            cues.Play(Cue.Mark);
        }
        if (otherPressed)
        {
            Interesting?.Invoke();
            cues.Play(Cue.Mark);
            Speech?.Announce(new Announcement(InterestingText, Interrupt: true));
        }
        return down || otherDown ? [.. keys.Where(k => k != key && (!otherDown || k != other))] : keys;
    }
}
