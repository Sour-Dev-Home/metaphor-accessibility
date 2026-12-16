using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The screen keys line as each menu screen opens (#1029), the game's keys only (the mod's are a
/// first-time tip), queued after the screen's own line: each distinct line once per opening of the menus, so going back to a screen doesn't say it again until the menus close. The title
/// screen is left out, as in <see cref="MenuKeysOnOpen"/>. The idea of each menu saying its keys as it opens comes from
/// Unseen Desire 0.1.8 (<see cref="ScreenKeys"/>, CREDITS.md); the idea only, no code. Safe to call from several
/// threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.ScreenKeysOnOpen)]
public sealed class ScreenKeysOnOpen : IScreenObserver
{
    private readonly Lock gate = new();
    private readonly HashSet<string> said = new(StringComparer.Ordinal);
    private readonly Func<string?> line;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> menusOpen;
    private readonly Screen titleScreen;

    /// <param name="line">The screen keys line for the screen now, read as it is entered.</param>
    /// <param name="announcer">Where it is said, queued after the screen's line.</param>
    /// <param name="menusOpen">Whether the game's menus read open now.</param>
    /// <param name="titleScreen">The title screen, left out.</param>
    public ScreenKeysOnOpen(Func<string?> line, IAnnouncer announcer, Func<bool> menusOpen, Screen titleScreen)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(menusOpen);
        ArgumentNullException.ThrowIfNull(titleScreen);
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
            // The menus closed: the next opening says each screen's line again.
            lock (gate)
            {
                said.Clear();
            }
            return;
        }
        if (change.Change != ScreenChange.Entered || change.Screen == titleScreen || line() is not { Length: > 0 } now)
        {
            return;
        }
        lock (gate)
        {
            if (!said.Add(now))
            {
                return;
            }
        }
        announcer.Announce(new Announcement(now, Interrupt: false) { Kind = SpeechKind.Help });
    }
}
