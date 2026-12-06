using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says "Warning" when the game's warning box opens (#1417), cutting off the last line, instead of the bare
/// position an unknown screen would get. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 the box opened from the Party list (A on a party row, the buzzer cue 3) has a cursor whose
/// owner is <c>CommonWarningChoiceWithLayout</c>, settling with count 0 and flags 0x42; it was heard as "1" before #1421.
/// Seen in three message logs: 2026-11-21 22.50.55 (1617335 ms), #1417's first report (2535728 ms) and 2026-12-04
/// (1461530 ms).
/// None fetches a message through a hooked path while the box is open, so its text isn't read: which label it draws is
/// <c>[NEEDS VERIFICATION]</c>, with the capture step on #1417.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class WarningBoxFocus(IAnnouncer announcer) : IScreenObserver
{
    /// <summary>The warning box, by its cursor owner's class on build 548ddc95 (#1417).</summary>
    public static Screen Screen { get; } = new("Warning", "CommonWarningChoiceWithLayout@ope@ui@app");

    private readonly IAnnouncer announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));

    /// <summary>Says "Warning" when the box is entered. The class's "Common" suggests other boxes share it, so one with
    /// rows (a count above 0) also says "n of total" on entering and on each focus move, as an unknown screen would
    /// (<c>[NEEDS VERIFICATION]</c>: only count 0 has been seen). Anything else says nothing.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Index < 0)
        {
            return;
        }
        var rows = change.Count > 0;
        var said = change.Change switch
        {
            ScreenChange.Entered => rows ? $"{Screen.Name}, {change.Position()}" : Screen.Name,
            ScreenChange.FocusMoved when rows => change.Position(),
            _ => null,
        };
        if (said is not null)
        {
            announcer.Announce(new Announcement(said, Interrupt: true));
        }
    }
}
