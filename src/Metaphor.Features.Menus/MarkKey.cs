using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The mark key (#597): the player presses it when something was wrong or missing, anywhere in the game, and
/// it writes a numbered marker with the time to the report log and plays the mark cue, so whoever reads the log finds
/// the moment without the player describing it. Nothing is sent anywhere. While the feature is on, the key is dropped
/// from every keyboard read, so the game never sees it. The pad has a chord (#1167): View and Menu held together for a
/// second write the same marker, and the game sees neither button while they are both down. Safe to use from several threads.</summary>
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
    private bool padFired;
    private long? padHeldSince;
    private int marks;

    /// <param name="settings">The settings in force, read on each keyboard read: the feature's toggle and
    /// <c>keys.report.markKey</c>.</param>
    /// <param name="cues">Where the mark cue plays.</param>
    /// <param name="report">Where each marker is written.</param>
    /// <param name="millisecondsNow">A clock for the pad chord's hold; defaults to the system tick count.</param>
    public MarkKey(
        Func<ModSettings> settings, ICuePlayer cues, ISessionReport report, Func<long>? millisecondsNow = null)
    {
        this.millisecondsNow = millisecondsNow ?? (() => Environment.TickCount64);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(report);
        this.settings = settings;
        this.cues = cues;
        this.report = report;
    }

    /// <summary>The pad chord (#1167): the buttons held together, View and Menu (XInput's Back <c>0x0001</c> and Start
    /// <c>0x0008</c> in the game's pad mask on build 548ddc95…, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    /// Nothing else in the mod binds View alone or with Menu (the settings chord is LT and RT, then View); that the game
    /// binds nothing to the pair is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int DefaultButtons = 0x0001 | 0x0008;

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

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var now = settings();
        var key = now.Binding("report", "markKey", DefaultKey);
        var down = now.IsOn(MenusFeature.MarkKey) && key != 0 && keys.Contains(key);
        int number;
        lock (gate)
        {
            var pressed = down && !held;
            held = down;
            if (!pressed)
            {
                return down ? [.. keys.Where(k => k != key)] : keys;
            }
            number = ++marks;
        }
        report.Mark(number);
        cues.Play(Cue.Mark);
        return [.. keys.Where(k => k != key)];
    }
}
