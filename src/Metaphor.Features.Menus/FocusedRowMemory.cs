using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Remembers the focused row's line of the screens that speak through <see cref="Tap"/> (#1305), for the repeat
/// binding to say again. It keeps an interrupting line of kind Navigation, or of none (the settings pages' and Key
/// Configuration's rows), never a help, key or private line; a screen left forgets it, and so does a screen shown
/// outside the menus that <see cref="Shown"/> says is gone (#1761); while <see cref="Blocked"/> says Key Configuration
/// is waiting for a key it says nothing, and <see cref="IsTaken"/> tells a press the game acts on. Safe to call from several
/// threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class FocusedRowMemory : IScreenObserver
{
    private readonly Lock gate = new();
    private string? row;
    // The screen last entered or moved on, when it is one shown outside the menus (Screen.OutsideMenus).
    private string? outside;
    // The screen last entered or moved on, by its class, until it is left.
    private string? current;
    // The screen the row belongs to, when its speech named one (Tap): its line may come before its screen is entered.
    private string? owner;
    // How many lines were remembered, so a check that took no lock can tell a newer line from the one it saw.
    private long lines;

    /// <summary>True while Key Configuration waits for a key to bind (<see cref="KeyConfigPrompt.Waiting"/>): the press
    /// is the binding, so repeat says nothing. Not blocked when null.</summary>
    public Func<bool>? Blocked { get; set; }

    /// <summary>Whether a screen shown outside the menus, or one a line named (<see cref="Tap"/>), by its class, is still
    /// on screen: its cursor still called (<see cref="CursorEvents.CalledRecently"/>), or its own word for it. Nothing leaves such a screen (<see cref="MenuScreens"/>), so battle's
    /// skill list closing back to the command wheel tells no <see cref="ScreenChange.Left"/>; without this its row would
    /// be said by X on the wheel, which is Wield Arms (#1761). Null, always shown.</summary>
    public Func<string, bool>? Shown { get; set; }

    /// <summary>Whether a press of the repeat binding is the game's own action on a screen, by its class
    /// (<see cref="RepeatButtonUses"/>, #1761). Null, never.</summary>
    public Func<string, RepeatPress, bool>? TakenByGame { get; set; }

    /// <summary>The class of the screen last entered or moved on, or null once it is left.</summary>
    public string? Current
    {
        get
        {
            lock (gate)
            {
                return current;
            }
        }
    }

    /// <summary>Whether <paramref name="press"/> is the game's own (<see cref="TakenByGame"/>) on the screen the row
    /// belongs to, or with none named the one last entered or moved on.</summary>
    public bool IsTaken(RepeatPress press)
    {
        string? screenClass;
        lock (gate)
        {
            screenClass = owner ?? current;
        }
        return screenClass is not null && TakenByGame?.Invoke(screenClass, press) == true;
    }

    /// <summary>The focused row's last line, or null when none, while <see cref="Blocked"/>, or once its screen is no
    /// longer <see cref="Shown"/> (which forgets it).</summary>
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
                screenClass = owner ?? outside;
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
                        owner = null;
                    }
                }
            }
            lock (gate)
            {
                return row;
            }
        }
    }

    /// <summary><paramref name="inner"/> with each focus line it is handed remembered, while <paramref name="on"/>
    /// (always when null). <paramref name="screenClass"/> names the screen the lines belong to when they can be said
    /// before that screen is entered, as the shop's quantity box's first is: leaving the screen before it keeps the line.
    /// </summary>
    public IAnnouncer Tap(IAnnouncer inner, Func<bool>? on = null, string? screenClass = null)
    {
        ArgumentNullException.ThrowIfNull(inner);
        return new Tapped(this, inner, on, screenClass);
    }

    /// <summary><paramref name="inner"/> with each line it is handed forgetting the row first: for a page that no cursor
    /// record tells, so the row of the screen behind it isn't said over it, its own line kept or not (#1761).</summary>
    public IAnnouncer Ending(IAnnouncer inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        return new Ended(this, inner);
    }

    /// <summary>A screen left forgets the row, unless the row is the next screen's own (<see cref="Tap"/>); any other
    /// change notes the screen and whether it is shown outside the menus.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (gate)
        {
            var left = change.Change == ScreenChange.Left;
            current = left ? null : change.ScreenClass;
            // The row of a named screen is kept as the screen before it is left, and goes with any other screen.
            if (owner is null ? left : left == (owner == change.ScreenClass))
            {
                row = null;
                owner = null;
            }
            if (left)
            {
                outside = null;
                return;
            }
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
            owner = null;
            outside = null;
        }
    }

    private void Remember(string text, string? screenClass)
    {
        lock (gate)
        {
            row = text;
            owner = screenClass;
            lines++;
        }
    }

    private sealed class Tapped(FocusedRowMemory memory, IAnnouncer inner, Func<bool>? on, string? screenClass)
        : IAnnouncer
    {
        public void Announce(Announcement announcement)
        {
            ArgumentNullException.ThrowIfNull(announcement);
            if (announcement is { Interrupt: true, Private: false, Kind: null or SpeechKind.Navigation, Text.Length: > 0 }
                && on?.Invoke() != false)
            {
                memory.Remember(announcement.Text, screenClass);
            }
            inner.Announce(announcement);
        }
    }

    private sealed class Ended(FocusedRowMemory memory, IAnnouncer inner) : IAnnouncer
    {
        public void Announce(Announcement announcement)
        {
            memory.Forget();
            inner.Announce(announcement);
        }
    }
}
