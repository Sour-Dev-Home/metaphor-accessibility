using Metaphor.Core;
using Metaphor.Core.Messages;

namespace Metaphor.Hooks;

/// <summary>A reader of one game global the loader locates on its own (#300): it declares the global as data and takes
/// its address, once, before any hook goes live. Until then, or when the global wasn't located, it reads as unknown.
/// </summary>
internal interface IReadsGlobal
{
    /// <summary>The global it reads: its signature and where the load's <c>disp32</c> sits.</summary>
    GlobalSpec Global { get; }

    /// <summary>Hands it the global's address. Called at most once, only when the global was located, and before any
    /// hook goes in.</summary>
    void Locate(nint address);
}

/// <summary>Reads, without a hook of its own, the message the game's dialogue window holds (#232): <c>[W+0x60]</c>,
/// non-zero while a line or a choice is up and 0 once the window closes. It replaces the <c>.text1</c> window hooks as
/// the dialogue controls' window state, since those follow message handles, not the window (58 of 58 windows against
/// 21 of 58 in docs/raw-sources/dialogue-window-flag-session5-2026-11-17.md). The global <c>W</c> is loaded by the first
/// instruction of the <c>.ecode</c> function <c>MsgIsSelectWindowOpened</c> jumps to, <c>mov rcx,[rip+disp32]</c>
/// (7 bytes), which the loader locates by its signature and only reads, never hooks or calls
/// (docs/raw-sources/dialogue-window-flag-2026-11-16.md). Game build 548ddc95… (Steam build 18330018). Every read goes
/// through <see cref="ModuleMemoryReader"/>; nothing is written.</summary>
internal sealed class DialogueWindowPointer : IReadsGlobal
{
    private const int CurrentMessage = 0x60;

    private static readonly GlobalSpec Spec = new(
        "dialogue window", [GameBuilds.Steam18330018], "MsgIsSelectWindowOpenedBody",
        LoadOffset: 0, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "dialogue controls");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint windowGlobal;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => windowGlobal = address;

    /// <summary>The message the window holds, 0 when none, or null when the global is unknown, the window object doesn't
    /// exist yet, or a read failed.</summary>
    public long? Read()
    {
        if (windowGlobal == 0 || ModuleMemoryReader.ReadPointer(windowGlobal) is not { } window || window == 0)
        {
            return null;
        }
        return ModuleMemoryReader.ReadPointer(window + CurrentMessage);
    }

    // The window's box type, and what it keeps for later: non-zero while a request waits for the line before it to close
    // (docs/findings/early-line-request-is-deferred-static.md). Build 548ddc95… (Steam 18330018).
    private const int BoxType = 0x560;
    private const int Pending = 0x1f8;

    /// <summary>The line the window holds now, or null when it holds none or a read failed (#1759).</summary>
    public WindowLine? ReadLine()
    {
        var line = new byte[WindowLine.Length];
        return Read() is { } message && message != 0 && ModuleMemoryReader.ReadBytes((nint)message, line)
            ? WindowLine.From(line)
            : null;
    }

    /// <summary>Whether the window keeps a request for later: non-zero when it does, or null when the global is unknown or
    /// a read failed (#1759).</summary>
    public int? ReadPending() => ReadInt(Pending);

    /// <summary>The window's box type, for the dev log (#1759), or null as <see cref="ReadPending"/>.</summary>
    public int? ReadBoxType() => ReadInt(BoxType);

    private int? ReadInt(int offset) =>
        windowGlobal != 0 && ModuleMemoryReader.ReadPointer(windowGlobal) is { } window && window != 0
            ? ModuleMemoryReader.ReadInt32(window + offset)
            : null;

    // W is the message manager, app::msg::Manager: its five message variables, the <V n> tags, are 0x28-byte slots
    // from +0x220, each with its tag byte at +0x20 (docs/findings/battle-banner-name-variable-static.md; the array's
    // class and count of 5 read live in the by-ear session of 2026-11-23, #739). Build 548ddc95… (Steam 18330018).
    private const int Variables = 0x220;
    private const int VariableLength = 0x28;
    private const int VariableCount = 5;

    /// <summary>Fills <paramref name="into"/> from the start of message variable <paramref name="slot"/> (0 to 4).
    /// False when the global is unknown, the manager doesn't exist yet, the slot is out of range, the buffer is longer
    /// than a slot or a read failed. For a battle banner's subject (#739).</summary>
    public bool ReadMessageVariable(int slot, Span<byte> into)
    {
        if (slot is < 0 or >= VariableCount || into.Length > VariableLength || windowGlobal == 0
            || ModuleMemoryReader.ReadPointer(windowGlobal) is not { } manager || manager == 0)
        {
            return false;
        }
        return ModuleMemoryReader.ReadBytes(manager + Variables + (slot * VariableLength), into);
    }

    /// <summary>The int message variable <paramref name="slot"/> holds under tag 1, or null for another tag, a slot out
    /// of range or a failed read. For an item or attribute tag's run-time value (#108).</summary>
    public int? ReadMessageNumber(int slot)
    {
        var bytes = new byte[Core.Messages.MessageVariables.Length];
        return ReadMessageVariable(slot, bytes) ? Core.Messages.MessageVariables.Number(bytes) : null;
    }

    /// <summary>The message serial message variable <paramref name="slot"/> holds under tag 2, or null for another tag, a
    /// slot out of range or a failed read. For a line's archetype or named value (#1974).</summary>
    public int? ReadMessageSerial(int slot)
    {
        var bytes = new byte[Core.Messages.MessageVariables.Length];
        return ReadMessageVariable(slot, bytes) ? Core.Messages.MessageVariables.Serial(bytes) : null;
    }
}
