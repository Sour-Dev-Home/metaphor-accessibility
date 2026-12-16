using Metaphor.Core.Announcements;

namespace Metaphor.Features.Dialogue;

/// <summary>The automatic speech on/off switch (#58, named in #2077): spoken dialogue goes through it, and is dropped while it's off. It starts on.
/// Toggling announces the new state through the announcer underneath, so the player hears it either way. Safe to call
/// from any of the game's threads.
/// The idea of a key that turns the reader on and off comes from Persona-4-Golden-Access by AquaRose7 (GPL-3.0,
/// <c>M/Components/Speech.cs</c> and <c>Dialogue.cs</c> at <c>dcff255</c>;
/// docs/raw-sources/persona-4-golden-access-2026-11-16.md). No code is copied.</summary>
public sealed class DialogueReader : IReaderSwitch
{
    private readonly IAnnouncer announcer;
    private readonly Func<bool, string> line;
    private volatile bool on = true;

    /// <param name="announcer">Where the switch's own line is said, on or off.</param>
    /// <param name="line">What the switch says for the new state, true for on (#2077): the name and the way back,
    /// from the menus project, which knows the bindings. Null for the plain "Automatic speech on" and "off".</param>
    public DialogueReader(IAnnouncer announcer, Func<bool, string>? line = null)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
        this.line = line ?? (now => now ? "Automatic speech on" : "Automatic speech off");
    }

    /// <summary>Whether dialogue is spoken.</summary>
    public bool On => on;

    bool IReaderSwitch.IsOn => on;

    public void Announce(Announcement announcement)
    {
        if (on)
        {
            announcer.Announce(announcement);
        }
    }

    /// <summary>Turns the reader off if it's on, or on if it's off, and says which.</summary>
    public void Toggle()
    {
        on = !on;
        announcer.Announce(new Announcement(line(on), Interrupt: true)
        {
            Kind = SpeechKind.Key,
        });
    }
}
