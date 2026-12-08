using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Remembers the focused row's line of the screens that speak through <see cref="Tap"/> (#1305), for the repeat
/// binding to say again. It keeps an interrupting line of kind Navigation, or of none (the settings pages' and Key
/// Configuration's rows), never a help, key or private line; a screen left forgets it, and while
/// <see cref="Blocked"/> says Key Configuration is waiting for a key it says nothing. Safe to call from several
/// threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed class FocusedRowMemory : IScreenObserver
{
    private readonly Lock gate = new();
    private string? row;

    /// <summary>True while Key Configuration waits for a key to bind (<see cref="KeyConfigPrompt.Waiting"/>): the press
    /// is the binding, so repeat says nothing. Not blocked when null.</summary>
    public Func<bool>? Blocked { get; set; }

    /// <summary>The focused row's last line, or null when none, or while <see cref="Blocked"/>.</summary>
    public string? Said
    {
        get
        {
            if (Blocked?.Invoke() == true)
            {
                return null;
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

    /// <summary>A screen left forgets the row.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change == ScreenChange.Left)
        {
            Forget();
        }
    }

    /// <summary>Forgets the row: its screen closed (#1760). A screen closed to the field raises no
    /// <see cref="ScreenChange.Left"/>, so the dialogue calls this at the first free-roam read.</summary>
    public void Forget()
    {
        lock (gate)
        {
            row = null;
        }
    }

    private void Remember(string text)
    {
        lock (gate)
        {
            row = text;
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
