using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Remembers the focused row's line of the screens that speak through <see cref="Tap"/> (#1305), for the repeat
/// binding to say again. It keeps an interrupting line of kind Navigation, or of none (the settings pages' and Key
/// Configuration's rows), never a help, key or private line; a screen left forgets it, and so does a screen shown
/// outside the menus that <see cref="Shown"/> says is gone (#1761); while <see cref="Blocked"/> says Key Configuration
/// is waiting for a key it says nothing. Safe to call from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class FocusedRowMemory : IScreenObserver
{
    private readonly Lock gate = new();
    private string? row;
    // The screen last entered or moved on, when it is one shown outside the menus (Screen.OutsideMenus).
    private string? outside;
    // How many lines were remembered, so a check that took no lock can tell a newer line from the one it saw.
    private long lines;

    /// <summary>True while Key Configuration waits for a key to bind (<see cref="KeyConfigPrompt.Waiting"/>): the press
    /// is the binding, so repeat says nothing. Not blocked when null.</summary>
    public Func<bool>? Blocked { get; set; }

    /// <summary>Whether a screen shown outside the menus, by its class, is still on screen: its cursor still called
    /// (<see cref="CursorEvents.CalledRecently"/>). Nothing leaves such a screen (<see cref="MenuScreens"/>), so battle's
    /// skill list closing back to the command wheel tells no <see cref="ScreenChange.Left"/>; without this its row would
    /// be said by X on the wheel, which is Wield Arms (#1761). Null, always shown.</summary>
    public Func<string, bool>? Shown { get; set; }

    /// <summary>The focused row's last line, or null when none, while <see cref="Blocked"/>, or once its screen outside
    /// the menus is no longer <see cref="Shown"/> (which forgets it).</summary>
    public string? Said
    {
        get
        {
            if (Blocked?.Invoke() == true)
            {
                return null;
            }
            string? screenClass;
            long seen;
            lock (gate)
            {
                screenClass = outside;
                seen = lines;
            }
            // Asked outside the gate: it takes the cursor events' own lock. A line told meanwhile (the screen shown
            // again) is kept; the screen stays noted, so a line said late for a gone screen is dropped too.
            if (screenClass is not null && Shown?.Invoke(screenClass) == false)
            {
                lock (gate)
                {
                    if (lines == seen)
                    {
                        row = null;
                    }
                }
            }
            lock (gate)
            {
                return row;
            }
        }
    }

    /// <summary><paramref name="inner"/> with each focus line it is handed remembered.</summary>
    public IAnnouncer Tap(IAnnouncer inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        return new Tapped(this, inner);
    }

    /// <summary>A screen left forgets the row; any other change notes whether its screen is shown outside the menus.
    /// </summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change == ScreenChange.Left)
        {
            Forget();
            return;
        }
        lock (gate)
        {
            outside = change.Screen?.OutsideMenus == true ? change.ScreenClass : null;
        }
    }

    /// <summary>Forgets the row: its screen closed (#1760). A screen closed to the field raises no
    /// <see cref="ScreenChange.Left"/>, so the dialogue calls this at the first free-roam read.</summary>
    public void Forget()
    {
        lock (gate)
        {
            row = null;
            outside = null;
        }
    }

    private void Remember(string text)
    {
        lock (gate)
        {
            row = text;
            lines++;
        }
    }

    private sealed class Tapped(FocusedRowMemory memory, IAnnouncer inner) : IAnnouncer
    {
        public void Announce(Announcement announcement)
        {
            ArgumentNullException.ThrowIfNull(announcement);
            if (announcement is { Interrupt: true, Private: false, Kind: null or SpeechKind.Navigation, Text.Length: > 0 })
            {
                memory.Remember(announcement.Text);
            }
            inner.Announce(announcement);
        }
    }
}
