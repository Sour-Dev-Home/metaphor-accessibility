using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the on-screen keyboard (#870) asks of the name entry screen; <see cref="NameEntrySpeech"/> answers.
/// </summary>
public interface INameEntryScreen
{
    /// <summary>Whether the screen updated lately enough to still be up: a visit lasts while it does.</summary>
    bool OnScreen();

    /// <summary>Whether the typing step is up right now.</summary>
    bool Typing();

    /// <summary>Whether the prompt up asks for the player's own name rather than the protagonist's: the frame's
    /// <c>isPlayerNameEntry</c> flag, logged as <c>player=1</c> or <c>player=0</c> (#1789).</summary>
    bool PlayerName();

    /// <summary>The box's text, or null when it is empty.</summary>
    string? LastName();

    /// <summary>The name so far as the read-back says it, or null when the screen isn't up.</summary>
    string? ReadBack();

    /// <summary>The confirm step's hints with the pad buttons bound now (#1506).</summary>
    string PadConfirmHint();
}

/// <summary>The mod's on-screen keyboard for name entry on a pad (#870; maintainer's decisions, 2026-12-04): Steam's
/// controller keyboard can't be read by a screen reader and, outside Big Picture, a pad alone can't type. On the typing
/// step the first pad press opens it (that press does nothing else), also after typing on the keyboard (#1542), and
/// from then on it takes every pad button, the game gets none; keyboard keys still reach the game. The D-pad moves on <see cref="NameEntryKeyboardGrid"/>,
/// saying "w, 2 of 10" across and "a, row 3" up or down; A types the key, B deletes, Y toggles capitals, X or R3 reads
/// the name so far, Menu (the pad's Start) finishes. A letter at the start of the name, or after a space or a dash, is a capital.
/// Characters go to the game as its own typing does (<see cref="NameEntryCharacters"/>, ADR 0028), so the game's limit
/// and refusals apply, and the box's echo (<see cref="NameEntrySpeech"/>) says what was typed. Finishing sends Enter and
/// closes it; a button pressed while it was open stays hidden from the game until let go. Lines that hold the name are
/// private. Locked: any of the game's threads may call it.</summary>
/// <remarks>Arcana's on-screen keyboard (github.com/ChipsAhoiMcCoy/arcana, Zlib, tag v0.6.0, commit 73db802,
/// <c>src/screens/name_entry.cpp</c>, <c>src/core/virtual_keyboard.cpp</c>) gave the buttons, the spoken places and the
/// automatic capitals; idea only, no code copied (CREDITS.md). The ready name, B on an empty name and the opening are
/// the maintainer's.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.NameEntryKeyboard)]
public sealed class NameEntryKeyboard : IInputControls
{
    /// <summary>The ready-made name: short, common in English and given to people of any gender.</summary>
    public const string PlayerReadyName = "Alex";

    /// <summary>The ready name at the protagonist's prompt: the game's stock protagonist name (#1789, maintainer's
    /// decision).</summary>
    public const string ProtagonistReadyName = "Will";

    /// <summary>The ready name for the prompt up: the player's own name or the protagonist's
    /// (<see cref="INameEntryScreen.PlayerName"/>).</summary>
    public static string ReadyNameFor(bool playerName) => playerName ? PlayerReadyName : ProtagonistReadyName;

    /// <summary>Said when the keyboard opens, on the ready name.</summary>
    public static string OpeningFor(bool playerName) =>
        "On-screen keyboard. Ready name, " + ReadyNameFor(playerName) + ". Press A to use it. " +
        "D-pad moves. A types. B deletes. Y capitals. X reads. " + BindingNames.SpokenButtons(Start) + " finishes.";

    /// <summary>Said for B, or Start, while nothing is typed: nothing is sent.</summary>
    public const string Empty = NameEntrySpeech.EmptyName;

    public const string CapitalsOn = "Capitals on";
    public const string CapitalsOff = "Capitals off";

    // The game's pad bits on build 548ddc95 (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md; BindingNames).
    private const int Up = 0x0010;
    private const int Down = 0x0040;
    private const int Left = 0x0080;
    private const int Right = 0x0020;
    private const int A = 0x4000;
    private const int B = 0x2000;
    private const int X = 0x8000;
    private const int Y = 0x1000;
    private const int Start = 0x0008;
    private const int RightThumb = 0x0004;
    private const int Buttons = 16;

    private readonly INameEntryScreen screen;
    private readonly Func<char, bool> post;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> blocked;
    private readonly KeyPress[] presses = [.. Enumerable.Range(0, Buttons).Select(_ => new KeyPress())];
    private readonly NameEntryKeyboardGrid grid = new();
    private readonly Lock gate = new();
    private bool open;
    private bool finished;
    private bool capitals;
    private int hidden;

    /// <param name="screen">The name entry screen.</param>
    /// <param name="post">Hands the game one character (<see cref="NameEntryCharacters.Post"/>).</param>
    /// <param name="announcer">Where the keyboard speaks.</param>
    /// <param name="blocked">Whether the settings menu keeps the pad from the game (#754): the keyboard then does
    /// nothing.</param>
    public NameEntryKeyboard(INameEntryScreen screen, Func<char, bool> post, IAnnouncer announcer, Func<bool> blocked)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(blocked);
        this.screen = screen;
        this.post = post;
        this.announcer = announcer;
        this.blocked = blocked;
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        List<Announcement> said = [];
        int handed;
        lock (gate)
        {
            var pressed = Pressed(pad, buttons);
            Follow();
            if (blocked())
            {
                return buttons & ~hidden;
            }
            if (!open && pressed != 0 && !finished && screen.Typing())
            {
                open = true;
                grid.Reset();
                hidden |= pressed;
                said.Add(new Announcement(OpeningFor(screen.PlayerName()), Interrupt: true));
            }
            else if (open)
            {
                hidden |= buttons;
                Act(pressed, said);
            }
            handed = open ? 0 : buttons & ~hidden;
        }
        foreach (var line in said)
        {
            announcer.Announce(line);
        }
        return handed;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => keys;

    // The buttons that went down on this read, held by no pad before it; a hidden button let go on every pad stops
    // being hidden.
    private int Pressed(int pad, int buttons)
    {
        var pressed = 0;
        for (var bit = 0; bit < Buttons; bit++)
        {
            var mask = 1 << bit;
            if (presses[bit].Update(pad, KeyPress.HoldsChord(buttons, mask)))
            {
                pressed |= mask;
            }
            if (!presses[bit].Held)
            {
                hidden &= ~mask;
            }
        }
        return pressed;
    }

    // Off the screen a visit is over; once the typing step ends the keyboard closes, and a finished one may open
    // again when the game goes back to typing.
    private void Follow()
    {
        if (!screen.OnScreen())
        {
            open = false;
            finished = false;
            capitals = false;
        }
        else if (!screen.Typing())
        {
            open = false;
            finished = false;
        }
    }

    private void Act(int pressed, List<Announcement> said)
    {
        if ((pressed & Up) != 0)
        {
            Moved(KeyboardMove.Up, said);
        }
        if ((pressed & Down) != 0)
        {
            Moved(KeyboardMove.Down, said);
        }
        if ((pressed & Left) != 0)
        {
            Moved(KeyboardMove.Left, said);
        }
        if ((pressed & Right) != 0)
        {
            Moved(KeyboardMove.Right, said);
        }
        if ((pressed & A) != 0)
        {
            Press(grid.Current, said);
        }
        if ((pressed & B) != 0)
        {
            Delete(said);
        }
        if ((pressed & Y) != 0)
        {
            ToggleCapitals(said);
        }
        if ((pressed & (X | RightThumb)) != 0)
        {
            said.Add(new Announcement(screen.ReadBack() ?? Empty, Interrupt: true, Private: true));
        }
        if ((pressed & Start) != 0)
        {
            Finish(said);
        }
    }

    // A move says the key and its place; at an edge, the same key again.
    private void Moved(KeyboardMove move, List<Announcement> said)
    {
        grid.Move(move);
        var key = Spoken(grid.Current);
        var line = grid.Row == 0 ? key
            : move is KeyboardMove.Left or KeyboardMove.Right ? $"{key}, {grid.Column + 1} of {grid.RowLength}"
            : $"{key}, row {grid.Row}";
        said.Add(new Announcement(line, Interrupt: true));
    }

    private void Press(KeyboardKey key, List<Announcement> said)
    {
        switch (key.Kind)
        {
            case KeyboardKeyKind.ReadyName:
                UseReadyName(said);
                break;
            case KeyboardKeyKind.Character:
                post(Typed(key.Character));
                break;
            case KeyboardKeyKind.Space:
                post(' ');
                break;
            case KeyboardKeyKind.Capitals:
                ToggleCapitals(said);
                break;
            case KeyboardKeyKind.Delete:
                Delete(said);
                break;
            default:
                Finish(said);
                break;
        }
    }

    private void Delete(List<Announcement> said)
    {
        if (screen.LastName() is null)
        {
            said.Add(new Announcement(Empty, Interrupt: true));
            return;
        }
        post(NameEntryCharacters.Backspace);
    }

    private void ToggleCapitals(List<Announcement> said)
    {
        capitals = !capitals;
        said.Add(new Announcement(capitals ? CapitalsOn : CapitalsOff, Interrupt: true));
    }

    private void Finish(List<Announcement> said)
    {
        if (screen.LastName() is null)
        {
            said.Add(new Announcement(Empty, Interrupt: true));
            return;
        }
        if (post(NameEntryCharacters.Enter))
        {
            Close(said, screen.PadConfirmHint());
        }
    }

    // Replaces whatever is typed with the ready name, then finishes.
    private void UseReadyName(List<Announcement> said)
    {
        var typed = screen.LastName()?.Length ?? 0;
        for (var i = 0; i < typed; i++)
        {
            if (!post(NameEntryCharacters.Backspace))
            {
                return;
            }
        }
        var ready = ReadyNameFor(screen.PlayerName());
        foreach (var character in ready)
        {
            if (!post(character))
            {
                return;
            }
        }
        if (post(NameEntryCharacters.Enter))
        {
            Close(said, $"{ready}. {screen.PadConfirmHint()}");
        }
    }

    private void Close(List<Announcement> said, string line)
    {
        open = false;
        finished = true;
        said.Add(new Announcement(line, Interrupt: true, Private: true));
    }

    // Capitals on, or a letter at the start of the name or after a space or a dash, types a capital.
    private bool Capital() =>
        capitals || screen.LastName() is not { Length: > 0 } name || name[^1] is ' ' or '-';

    private char Typed(char character) =>
        char.IsAsciiLetter(character) && Capital() ? char.ToUpperInvariant(character) : character;

    private string Spoken(KeyboardKey key) => key.Kind switch
    {
        KeyboardKeyKind.ReadyName => $"Ready name, {ReadyNameFor(screen.PlayerName())}",
        KeyboardKeyKind.Character => key.Character switch
        {
            '-' => "dash",
            '\'' => "apostrophe",
            '.' => "period",
            var letter when char.IsAsciiLetter(letter) && Capital() => $"capital {char.ToUpperInvariant(letter)}",
            var other => other.ToString(),
        },
        var word => word.ToString(),
    };
}
