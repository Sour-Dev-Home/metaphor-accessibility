namespace Metaphor.Features.Menus;

/// <summary>A move on the on-screen keyboard's grid (#870), from the pad's D-pad.</summary>
public enum KeyboardMove
{
    Up,
    Down,
    Left,
    Right,
}

/// <summary>What a key of the on-screen keyboard does when A is pressed on it.</summary>
public enum KeyboardKeyKind
{
    /// <summary>Types the ready-made name and finishes, the first option (maintainer, 2026-12-04).</summary>
    ReadyName,

    /// <summary>Types its <see cref="KeyboardKey.Character"/>.</summary>
    Character,

    Space,
    Capitals,
    Delete,
    Done,
}

/// <summary>One key of the on-screen keyboard: what it does, and for a character key its character.</summary>
public readonly record struct KeyboardKey(KeyboardKeyKind Kind, char Character = '\0');

/// <summary>The on-screen keyboard's layout and cursor (#870): the ready-made name alone on top (row 0), then a QWERTY
/// grid, <c>1234567890</c> / <c>qwertyuiop</c> / <c>asdfghjkl</c> / <c>zxcvbnm-'.</c>, then Space, Capitals, Delete
/// and Done. The cursor starts on the ready name. Moves never wrap: at an edge the cursor stays. Up and down keep the
/// same part of the row, so from the 10-key rows into the 4-key one and back each key lands under the one above it.
/// Not thread-safe: its owner locks.</summary>
/// <remarks>The grid, its rows and its no-wrap moves are Arcana's (github.com/ChipsAhoiMcCoy/arcana, Zlib, tag v0.6.0,
/// commit 73db802, <c>src/core/virtual_keyboard.cpp</c>; read for
/// docs/raw-sources/access-mod-controller-name-entry-2026-12-03.md). Idea only, no code copied (CREDITS.md). Which
/// symbols the game's box accepts is <c>[NEEDS VERIFICATION]</c>; a refused one isn't echoed.</remarks>
public sealed class NameEntryKeyboardGrid
{
    private static readonly KeyboardKey[][] Rows =
    [
        [new(KeyboardKeyKind.ReadyName)],
        Characters("1234567890"),
        Characters("qwertyuiop"),
        Characters("asdfghjkl"),
        Characters("zxcvbnm-'."),
        [new(KeyboardKeyKind.Space), new(KeyboardKeyKind.Capitals), new(KeyboardKeyKind.Delete),
            new(KeyboardKeyKind.Done)],
    ];

    /// <summary>The cursor's row: 0 is the ready name, 1 the digits, 5 the word keys.</summary>
    public int Row { get; private set; }

    /// <summary>The cursor's place in its row, from 0.</summary>
    public int Column { get; private set; }

    /// <summary>How many keys the cursor's row has.</summary>
    public int RowLength => Rows[Row].Length;

    /// <summary>The key under the cursor.</summary>
    public KeyboardKey Current => Rows[Row][Column];

    /// <summary>Puts the cursor back on the ready name.</summary>
    public void Reset()
    {
        Row = 0;
        Column = 0;
    }

    /// <summary>Moves the cursor one key and says whether it moved; at an edge it stays.</summary>
    public bool Move(KeyboardMove move)
    {
        switch (move)
        {
            case KeyboardMove.Left when Column > 0:
                Column--;
                return true;
            case KeyboardMove.Right when Column < RowLength - 1:
                Column++;
                return true;
            case KeyboardMove.Up when Row > 0:
                ChangeRow(Row - 1);
                return true;
            case KeyboardMove.Down when Row < Rows.Length - 1:
                ChangeRow(Row + 1);
                return true;
            default:
                return false;
        }
    }

    // The same part of the new row: key c of n lands on key c * m / n of m.
    private void ChangeRow(int row)
    {
        Column = Column * Rows[row].Length / RowLength;
        Row = row;
    }

    private static KeyboardKey[] Characters(string keys) =>
        [.. keys.Select(character => new KeyboardKey(KeyboardKeyKind.Character, character))];
}
