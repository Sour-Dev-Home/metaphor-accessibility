using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The cursor manager's own fields, at the hook's own offsets, and the input's command: the cursor hook's only
/// reads that don't go through its owner readers (#1397). They take the manager and the command alone, never a screen
/// owner, so <c>MenuCursorHook</c> itself reads no memory but an owner's, inside <see cref="RowReadLimits"/>. Init
/// properties, not a positional record, whose <c>Deconstruct</c> would write through <c>out</c> parameters
/// (architecture rule on pointer writes).</summary>
internal readonly struct CursorManagerFields
{
    // The cursor's top (scroll) and row, whose sum the class's index getter returns, and the flags the handler tests.
    private const int TopOffset = 0x60;
    private const int RowOffset = 0x64;
    private const int FlagsOffset = 0xAC;

    // The list's item count (#289), matched to the rows on screen on six screens; read per input, since a manager can be
    // reused by a later screen (docs/raw-sources/list-count-session6-2026-11-17.md, game build 548ddc95…).
    private const int CountOffset = 0x58;

    // The grid cursor's own fields (#563), read only on a manager of its class: cells to a row, column, row in view,
    // rows scrolled, page and page stride (docs/raw-sources/grid-cursor-fields-static-2026-11-21.md, game build
    // 548ddc95…).
    private const int GridColumnsOffset = 0xE0;
    private const int GridColumnOffset = 0xEC;
    private const int GridLineOffset = 0xF0;
    private const int GridScrollOffset = 0x64;
    private const int GridPageOffset = 0xF4;
    private const int GridPageStrideOffset = 0x54;

    // The manager's switches, a fw::StaticArray<char, n>: how many, then the bytes from +0x10 of the array. The game
    // writes switch 2 to hold the cursor (0xe99eb0; docs/findings/study-page-holds-its-skill-cursor.md, game build
    // 548ddc95…, #1997).
    private const int SwitchCountOffset = 0xB8;
    private const int SwitchesOffset = 0xC0;
    private const int HeldSwitch = 2;

    public int Command { get; init; }

    public int Top { get; init; }

    public int Row { get; init; }

    /// <summary>The manager's vtable as a module offset, null when unreadable or the module base is unknown.</summary>
    public long? ClassRva { get; init; }

    public int Flags { get; init; }

    public int? Count { get; init; }

    /// <summary>The input's <paramref name="command"/> and <paramref name="manager"/>'s fields; null when the command,
    /// top or row can't be read, and then nothing else is read. Plain ModuleMemoryReader reads, which fail instead of
    /// faulting.</summary>
    public static CursorManagerFields? Read(nint manager, nint command, nint? moduleBase)
    {
        if (ModuleMemoryReader.ReadInt32(command) is not { } commandValue ||
            ModuleMemoryReader.ReadInt32(manager + TopOffset) is not { } top ||
            ModuleMemoryReader.ReadInt32(manager + RowOffset) is not { } row)
        {
            return null;
        }
        return new CursorManagerFields
        {
            Command = commandValue,
            Top = top,
            Row = row,
            ClassRva = moduleBase is { } module && ModuleMemoryReader.ReadPointer(manager) is { } vtable
                ? vtable - module
                : null,
            Flags = ModuleMemoryReader.ReadInt32(manager + FlagsOffset) ?? 0,
            Count = ModuleMemoryReader.ReadInt32(manager + CountOffset),
        };
    }

    /// <summary>Whether the game holds the cursor (<see cref="ScreenModes"/>), or null when the switches are unreadable or
    /// the byte isn't 0 or 1. Two bounded reads through ModuleMemoryReader, which fails instead of faulting.</summary>
    public static int? ReadHeld(nint manager) =>
        ModuleMemoryReader.ReadInt32(manager + SwitchCountOffset) is > HeldSwitch
            && ModuleMemoryReader.ReadInt32(manager + SwitchesOffset) is { } switches
            && ((switches >> (8 * HeldSwitch)) & 0xFF) is ScreenModes.CursorFree or ScreenModes.CursorHeld
            ? (switches >> (8 * HeldSwitch)) & 0xFF
            : null;

    /// <summary>The grid cursor's cell, or null when a field is unreadable or they don't read as a grid. Six bounded
    /// reads through ModuleMemoryReader, which fails instead of faulting.</summary>
    public static GridCursor? ReadGrid(nint manager) =>
        ModuleMemoryReader.ReadInt32(manager + GridColumnsOffset) is { } columns
            && ModuleMemoryReader.ReadInt32(manager + GridColumnOffset) is { } column
            && ModuleMemoryReader.ReadInt32(manager + GridLineOffset) is { } line
            && ModuleMemoryReader.ReadInt32(manager + GridScrollOffset) is { } scroll
            && ModuleMemoryReader.ReadInt32(manager + GridPageOffset) is { } page
            && ModuleMemoryReader.ReadInt32(manager + GridPageStrideOffset) is { } stride
            ? GridCursor.Of(columns, column, line, scroll, page, stride)
            : null;
}
