using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>While automatic speech is off, says so once each time the game's menus open (#2077), so silence doesn't
/// look like a fault. Said outside the switch (it is off), as a notice: it waits behind a voiced line and a scene
/// rather than cut in, and it comes after the first screen's line. Not for each sub-screen, and not on the title
/// screen. The switch is off only until the next launch (it isn't saved), so a launch needs no reminder.
/// Safe to call from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class ReaderOffReminder : IScreenObserver
{
    private readonly Func<bool> off;
    private readonly Func<string> line;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> menusOpen;
    private readonly Screen titleScreen;
    private int said;

    /// <param name="off">Whether automatic speech is off now.</param>
    /// <param name="line">The reminder, read when said.</param>
    /// <param name="announcer">Where it is said, outside the switch.</param>
    /// <param name="menusOpen">Whether the game's menus read open now.</param>
    /// <param name="titleScreen">The title screen, left out.</param>
    public ReaderOffReminder(
        Func<bool> off, Func<string> line, IAnnouncer announcer, Func<bool> menusOpen, Screen titleScreen)
    {
        ArgumentNullException.ThrowIfNull(off);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(menusOpen);
        ArgumentNullException.ThrowIfNull(titleScreen);
        this.off = off;
        this.line = line;
        this.announcer = announcer;
        this.menusOpen = menusOpen;
        this.titleScreen = titleScreen;
    }

    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (!menusOpen())
        {
            Interlocked.Exchange(ref said, 0); // The next opening reminds again.
            return;
        }
        if (change.Change != ScreenChange.Entered || change.Screen == titleScreen)
        {
            return;
        }
        // The opening is used up by its first screen, off or on: turning it off inside the menus is said by the switch.
        if (Interlocked.Exchange(ref said, 1) == 0 && off())
        {
            announcer.Announce(new Announcement(line(), Interrupt: false) { Kind = SpeechKind.Notice });
        }
    }
}
