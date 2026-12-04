using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Messages;

namespace Metaphor.Hooks;

// Issue #685: the game's message log (the backlog). The function, its argument and every field offset below are our
// reading of the exe on one build (docs/findings/message-log-screen-static.md, docs/findings/message-log-rows-utf32.md),
// and a Debug session's dumps at those addresses held plausible string counts and pointers; the text's encoding is not
// yet heard in the game. The one argument is pointer-sized (rule 9).

/// <summary>The update function of the game's message log, <c>UUIC_Common_MessageLog</c>'s 14th virtual function:
/// <c>void (UUIC_Common_MessageLog* this)</c>. The log isn't a choice, so it never calls the shared cursor getter and
/// its cursor inputs had no screen class (#685's comment of 2026-11-21: <c>screen=?</c>); its update moves the
/// <c>CursorManager</c> whose pointer is at <c>+0x30</c>, so each call records the log as that manager's owner, as
/// <see cref="DifficultySelectOwnerHook"/> does for the difficulty list, and so <see cref="MessageLogRowsMemory"/> finds
/// the log from its cursor. One pointer read a call. In Debug builds it also logs the focused row's string lengths
/// when the cursor moves, for the next session to check the rows' encoding (<c>[NEEDS VERIFICATION]</c>).</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class MessageLogOwnerHook : IGameHook, IObserves3
{
    private const int ManagerOffset = 0x30;
    // The manager's cursor index, as the menu cursor hook reads it (docs/findings/difficulty-select-shared-cursor.md).
    private const int IndexOffset = 0x60;

    private readonly CursorOwners owners;
    private readonly MessageLog? log;
    // The last (log, index) logged, so a Debug build logs a row once per move, not every frame.
    private long lastLogged = -1;

    public MessageLogOwnerHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        owners = services.ScreenClasses.Owners;
        log = services.Log;
    }

    public string SignatureName => "MessageLogUpdate";

    /// <summary>Observed before the update runs; only <paramref name="messageLog"/> is an argument, the other two are
    /// whatever the registers held.</summary>
    public void Observe(nint messageLog, nint second, nint third)
    {
        if (ModuleMemoryReader.ReadPointer(messageLog + ManagerOffset) is not { } manager || manager == 0)
        {
            return;
        }
        owners.Saw(messageLog, manager);
        if (log is not null)
        {
            LogFocusedRow(log, messageLog, manager);
        }
    }

    // Debug builds only (the log is null in Release): bounded reads through ModuleMemoryReader. Lengths and counts only,
    // never the text: a row can hold the player's typed name.
    private void LogFocusedRow(MessageLog messageLogFile, nint messageLog, nint manager)
    {
        if (ModuleMemoryReader.ReadInt32(manager + IndexOffset) is not { } index ||
            MessageLogRowsMemory.Row(messageLog, index) is not { } row)
        {
            return;
        }
        var key = ((long)messageLog << 8) ^ index;
        if (Interlocked.Exchange(ref lastLogged, key) == key)
        {
            return;
        }
        var count = ModuleMemoryReader.ReadInt32(row + MessageLogRows.StringCountOffset);
        var strings = count is > 0 and <= MessageLogRows.MaxStrings
            ? string.Join(',', Enumerable.Range(0, count.Value).Select(at =>
                Units(MessageLogRowsMemory.StringAt(row, at))))
            : "none";
        messageLogFile.MenuNote(string.Create(CultureInfo.InvariantCulture,
            $"messagelog log=0x{messageLog:x} index={index} state={ModuleMemoryReader.ReadInt32(messageLog + 0x18)} " +
            $"count={ModuleMemoryReader.ReadInt32(messageLog + 0x50)} valid={ModuleMemoryReader.ReadInt32(messageLog + 0x58)} " +
            $"row=0x{row:x} strings={count} units={strings} " +
            $"speaker={Units(MessageLogRowsMemory.SpeakerOf(row))} " +
            $"chosen={ModuleMemoryReader.ReadInt32(row + MessageLogRows.ChosenOffset)}"));
    }

    // A string's shape: its 32-bit unit count, where its first zero falls (-1 for none) and how many units are above
    // ASCII, as "count/zero/wide"; "none" when unread.
    private static string Units(nint? stringData)
    {
        if (MessageLogRowsMemory.Units(stringData) is not { } bytes)
        {
            return "none";
        }
        var units = Enumerable.Range(0, bytes.Length / 4).Select(at => BitConverter.ToUInt32(bytes, at * 4)).ToList();
        return string.Create(CultureInfo.InvariantCulture,
            $"{units.Count}/{units.IndexOf(0)}/{units.Count(unit => unit > 0x7f)}");
    }
}

/// <summary>Reads the message log's rows (#685) from the log that owns a cursor (<see cref="MessageLogOwnerHook"/>), at
/// the offsets <see cref="MessageLogRows"/> keeps: bounded reads through <see cref="ModuleMemoryReader"/>, each string's
/// text read only where <c>VirtualQuery</c> says it's readable. Safe from any game thread.</summary>
internal sealed class MessageLogRowsMemory(CursorOwners owners) : IMessageLogRows
{
    public MessageLogRow? RowAt(long manager, int index)
    {
        if (owners.OwnerOf(manager) is not { } messageLog || Row((nint)messageLog, index) is not { } row ||
            ModuleMemoryReader.ReadInt32(row + MessageLogRows.StringCountOffset) is not { } count ||
            count is <= 0 or > MessageLogRows.MaxStrings)
        {
            return null;
        }
        var strings = Enumerable.Range(0, count).Select(at => Text(StringAt(row, at))).ToList();
        var chosen = FlagSet(row + MessageLogRows.ChoiceFlagOffset)
            ? ModuleMemoryReader.ReadInt32(row + MessageLogRows.ChosenOffset)
            : null;
        return MessageLogRows.Row(Text(SpeakerOf(row)), strings, chosen);
    }

    /// <summary>The row's speaker's <c>StringData</c> pointer, or null when its flag says it has none: the pointer
    /// isn't cleared then (docs/findings/message-log-rows-utf32.md).</summary>
    internal static nint? SpeakerOf(nint row) =>
        FlagSet(row + MessageLogRows.SpeakerFlagOffset)
            ? ModuleMemoryReader.ReadPointer(row + MessageLogRows.SpeakerOffset)
            : null;

    // One bounded byte read: whether the byte at the address is non-zero; false when unread.
    private static bool FlagSet(nint at)
    {
        var flag = new byte[1];
        return ModuleMemoryReader.ReadBytes(at, flag) && flag[0] != 0;
    }

    /// <summary>Row <paramref name="index"/> of <paramref name="messageLog"/>, or null when its layout is unread or the
    /// index is outside the rows.</summary>
    internal static nint? Row(nint messageLog, int index) =>
        ModuleMemoryReader.ReadPointer(messageLog + MessageLogRows.LayoutOffset) is { } layout &&
        MessageLogRows.RowAddress(layout, index) is { } row
            ? (nint)row
            : null;

    /// <summary>The <c>StringData</c> pointer of string <paramref name="at"/> of <paramref name="row"/>.</summary>
    internal static nint? StringAt(nint row, int at) =>
        ModuleMemoryReader.ReadPointer(row + MessageLogRows.StringsOffset + (at * MessageLogRows.StringStride));

    /// <summary>A <c>StringData</c>'s units, at most <see cref="MessageLogRows.MaxTextBytes"/>, or null when unread.
    /// </summary>
    internal static byte[]? Units(nint? stringData)
    {
        if (stringData is not { } at || at == 0 ||
            ModuleMemoryReader.ReadPointer(at + MessageLogRows.TextBeginOffset) is not { } begin ||
            ModuleMemoryReader.ReadPointer(at + MessageLogRows.TextBeginOffset + 8) is not { } end ||
            MessageLogRows.TextLength(begin, end) is not { } length)
        {
            return null;
        }
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (architecture rule 10).
        var bytes = new byte[length];
        return ModuleMemoryReader.ReadBytesAvoidingGuardPages(begin, bytes) ? bytes : null;
    }

    private static string? Text(nint? stringData) =>
        Units(stringData) is { } bytes ? MessageLogRows.Decode(bytes) : null;
}
