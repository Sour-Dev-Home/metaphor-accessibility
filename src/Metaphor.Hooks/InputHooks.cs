using Metaphor.Core.Input;
using Metaphor.Core.Recording;

namespace Metaphor.Hooks;

// The dialogue (#58) and menu (#214) controls' input: hooks on the game's own per-frame reads of a pad and of the
// keyboard. They change what the game sees, so they are written the long way (architecture rule 14's exception,
// IChangesBehaviour). Each is thin: it calls the original, reads the state the original just filled, asks the input
// frame (Metaphor.Core.Input.InputFrame, #301) what to hand the game, writes that back if it differs, and logs. The
// frame holds every rule: menus before dialogue, a read not made fires nothing (#225), only what a binding holds is
// hidden. It asks GameInputReads for the dialogue window (DialogueWindowPointer, #232) and whether the menus are open
// (MenusOpenRead, #268), whose globals the loader locates on its own (#300); a reader whose signature didn't match reads
// as unknown without keeping either hook out. Every read goes through ModuleMemoryReader (rule 10); the one write is
// WriteProcessMemory on this process into the state the original has just filled, and the frame's answer only clears
// bits or drops keys from it (while the settings menu is open, #754, all of them, the keyboard's fixed-key mask at +0
// too), but for a shoulder tap (#811): LB or RB set for a few pad reads after the player let go
// of it, in the same 16-bit mask, and for ADR 0028's one translated press (#1106): the player's A on name entry sets
// Enter on the keyboard reads, held over as many as a real press is (NameEntryEnter.HoldReads), its mask bit at +0
// and its code in the list. The pad hook also hands
// the frame the sticks the original wrote after the mask, and writes back the ones a stick control changed (#701, #184): a stick at rest, or the left stick pushed for auto-walk,
// each axis within the original's 0 to 255. WriteProcessMemory fails instead of faulting, but it also writes through read-only pages,
// so it is safe only on memory known to be the game's own writable data, never on an arbitrary pointer. In dev mode
// each change of a read is logged, as #58's input spike did (numbers only, no game text). The functions, their arguments
// and the names (ours) are in docs/raw-sources/input-route-2026-11-16.md; the layout of what they write is in
// docs/raw-sources/pad-and-keyboard-state-2026-11-16.md.

/// <summary>The game state the input frame asks about, read from the globals the loader located (#300): unknown when a
/// global wasn't located or a read failed.</summary>
internal sealed class GameInputReads(DialogueWindowPointer window, MenusOpenRead menus) : IGameInputState
{
    public long? DialogueWindow() => window.Read();

    public bool MenusOpen() => menus.IsOpen();

    /// <summary>The input frame over <paramref name="services"/>' readers, menu screens and controls, which take each
    /// read in the feature modules' order (#784): the mark key, the menus, the battle status and enemy HP keys (#631),
    /// the dialogue, the field (#181); and its key and pad watchers. While a name entry screen is up, the keys that
    /// type a name reach no control (#807). The shoulder taps take each pad read after the controls (#811). While the
    /// settings menu is open the game gets nothing (#754). The pad's A on name entry becomes one Enter press (#1106).</summary>
    public static InputFrame Frame(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // In dev mode each read and the game state it asks about are recorded (#1872).
        IGameInputState game = new GameInputReads(services.DialogueWindow, services.MenusOpen);
        if (services.Recorder.IsOn)
        {
            game = new RecordedGameInputState(game, new RecordingBoundary(services.Recorder));
        }
        return new(game, services.MenuScreens, services.Controls, services.KeyWatcher, services.PadWatcher,
            services.LastDevice, services.NameEntryUp, services.ShoulderTaps, services.InputBlock, services.NameEntryEnter)
        {
            Recorder = services.Recorder,
        };
    }
}
