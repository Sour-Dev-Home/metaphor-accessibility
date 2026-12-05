using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The name entry's read-back (#585): R3 on the pad (the menus' details button) and F4 on the keyboard
/// (<see cref="MenuBindings.NameReadBackKey"/>; Ctrl+R until #1575, as the screen reader's Ctrl silenced it), pressed while the
/// name entry screen is up, says the name typed so far, privately, and is hidden from the game. Elsewhere the binding
/// reaches the game unchanged. While the game takes typed text the input frame keeps the letter keys from every
/// control (#807) unless Ctrl is held, so R alone types its letter and only the Ctrl chord reaches this. A press is an up-to-down edge on any pad or the keyboard, as for the menu controls. Any
/// of the game's threads may call it.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.NameReadBack)]
public sealed class NameReadBack : IInputControls
{
    private const int KeyboardSource = KeyPress.KeyboardSource;

    private readonly Func<string?> name;
    private readonly IAnnouncer announcer;
    private readonly Func<MenuBindings> bindings;
    private readonly Lock gate = new();
    private readonly KeyPress press = new();

    /// <param name="name">The name to say, or null when the screen isn't up (<see cref="NameEntrySpeech.ReadBack"/>).
    /// </param>
    /// <param name="announcer">Where the name is said.</param>
    /// <param name="bindings">The menus' bindings in force, read on each input read.</param>
    public NameReadBack(Func<string?> name, IAnnouncer announcer, Func<MenuBindings> bindings)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(bindings);
        this.name = name;
        this.announcer = announcer;
        this.bindings = bindings;
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var binding = bindings().DetailsButtons;
        var held = binding != 0 && (buttons & binding) == binding;
        return Read(pad, held) ? buttons & ~binding : buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        // Ctrl and the key together (#585): a letter alone is typing. Either Ctrl's code: the game's key list holds the
        // left and right ones, 0xA2 and 0xA3, and skips 0x11 (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md,
        // build 548ddc95).
        var key = bindings().NameReadBackKey;
        // F4 by default (#1575): your screen reader's Ctrl silenced Ctrl+R. A saved letter or digit still needs Ctrl.
        var chord = key != 0 && keys.Contains(key) && (!TypesACharacter(key) || keys.Any(IsControl));
        return Read(KeyboardSource, chord) ? [.. keys.Where(held => held != key)] : keys;
    }

    /// <summary>Whether <paramref name="key"/> is a Ctrl key's virtual-key code.</summary>
    private static bool IsControl(int key) => key is 0x11 or 0xA2 or 0xA3;

    // The keys the name entry types (as InputFrame's): the letters, digits and brackets.
    private static bool TypesACharacter(int key) =>
        key is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A) or 0xDB or 0xDD;

    // Records what the source holds, says the name on a press while the screen is up, and says whether to hide the
    // binding: held while the screen is up.
    private bool Read(int source, bool held)
    {
        bool pressed;
        lock (gate)
        {
            pressed = press.Update(source, held);
        }
        if (!held)
        {
            return false;
        }
        if (name() is not { } said)
        {
            return false;
        }
        if (pressed)
        {
            announcer.Announce(new Announcement(said, Interrupt: true, Private: true));
        }
        return true;
    }
}
