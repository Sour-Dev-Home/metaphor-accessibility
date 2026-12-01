using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Metaphor.Core;
using Metaphor.Core.Input;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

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
// so it is safe only on memory known to be the game's own writable data, never on an arbitrary pointer. In Debug builds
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
    public static InputFrame Frame(HookServices services) =>
        new(new GameInputReads(services.DialogueWindow, services.MenusOpen), services.MenuScreens, services.Controls,
            services.KeyWatcher, services.PadWatcher, services.LastDevice, services.NameEntryUp, services.ShoulderTaps,
            services.InputBlock, services.NameEntryEnter);
}

/// <summary>The pad read: <c>(32-bit pad number, pointer to the game's pad state) → al</c>; it writes the game's own
/// 16-bit button mask at <c>+0</c>.</summary>
[GameHook(GameBuilds.Steam18330018)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class PadReadHook : IGameHook, IChangesBehaviour
{
    // Both arguments pointer-sized (rule 9): the pad number's upper half passes through as the game left it.
    private delegate nint Function(nint pad, nint state);

    private static readonly nint CurrentProcess = -1;

    private readonly InputFrame frame;
    private readonly MessageLog? log;
    private readonly InputStateChanges changes = new();
    private readonly Function callback;
    private IHook<Function>? hook;

    public PadReadHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        frame = GameInputReads.Frame(services);
        log = services.Log;
        callback = OnCall;
    }

    public string SignatureName => "PadRead";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    // https://learn.microsoft.com/windows/win32/api/memoryapi/nf-memoryapi-writeprocessmemory
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(nint process, nint address, byte[] buffer, nuint size, out nuint written);

    private nint OnCall(nint pad, nint state)
    {
        var result = hook!.OriginalFunction(pad, state);
        try
        {
            if (ModuleMemoryReader.ReadInt32(state) is { } value)
            {
                var buttons = value & 0xFFFF;
                // A zero al is taken as "no read made" (#225): Steam Input's virtual pad 1 returns it while holding
                // leftover bits (tests/fixtures/sessions/steam-input-pad1-noise.txt). What the return means is
                // [NEEDS VERIFICATION], pending capture evening #229 (likely "pad not connected").
                var made = (result & 0xFF) != 0;
                var answer = frame.Pad((int)pad, buttons, made);
                if (answer.Buttons != buttons)
                {
                    var mask = new byte[2];
                    BinaryPrimitives.WriteUInt16LittleEndian(mask, (ushort)answer.Buttons);
                    WriteProcessMemory(CurrentProcess, state, mask, (nuint)mask.Length, out _);
                }
                if (made)
                {
                    Sticks(state, (int)pad, buttons);
                }
                if (log is not null)
                {
                    Log(answer.Window, (int)pad, buttons, answer.Buttons, result);
                }
            }
        }
        catch (Exception)
        {
        }
        return result;
    }

    // The sticks the original just wrote after the mask (#701, #184): four 16-bit values at +2 to +9, the right stick's x
    // and y, then the left's (docs/findings/pad-sticks-in-pad-state-static.md). Handed to the frame on a made read and
    // written back only when a control changed them, so with no stick control on nothing is written. A changed stick
    // is the frame's PadSticks, each axis within 0 to 255, as the original writes.
    private const int SticksOffset = 2;

    private void Sticks(nint state, int pad, int buttons)
    {
        var raw = new byte[8];
        if (!ModuleMemoryReader.ReadBytes(state + SticksOffset, raw))
        {
            return;
        }
        var read = new PadSticks(
            BinaryPrimitives.ReadUInt16LittleEndian(raw), BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(2)),
            BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(4)), BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(6)));
        var handed = frame.Sticks(pad, buttons, read, made: true);
        if (handed == read)
        {
            return;
        }
        var bytes = new byte[8];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, Axis(handed.RightX));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), Axis(handed.RightY));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4), Axis(handed.LeftX));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6), Axis(handed.LeftY));
        WriteProcessMemory(CurrentProcess, state + SticksOffset, bytes, (nuint)bytes.Length, out _);
        if (log is not null)
        {
            var source = string.Create(CultureInfo.InvariantCulture, $"pad{pad}sticks");
            var text = string.Create(CultureInfo.InvariantCulture,
                $"right=({read.RightX},{read.RightY})->({handed.RightX},{handed.RightY}) left=({read.LeftX},{read.LeftY})->({handed.LeftX},{handed.LeftY})");
            if (changes.Changed(source, text))
            {
                log.InputChanged(source, text);
            }
        }
    }

    // Never more than the original writes for an axis.
    private static ushort Axis(int value) => (ushort)Math.Clamp(value, 0, 0xFF);

    private void Log(long? window, int pad, int buttons, int handed, nint result)
    {
        if (changes.Changed("msgwindow", window?.ToString(CultureInfo.InvariantCulture) ?? "?"))
        {
            log!.WindowRead(window);
        }
        var source = string.Create(CultureInfo.InvariantCulture, $"pad{pad}");
        var text = string.Create(CultureInfo.InvariantCulture,
            $"buttons=0x{buttons:x4} handed=0x{handed:x4} returned={result & 0xFF}");
        if (changes.Changed(source, text))
        {
            log!.InputChanged(source, text);
        }
#if DEBUG
        // The capture build (#809, #263, #257, #262): a named line for each watched button's press, as the game read it.
        if (pad is < 0 or > MaxCapturedPad)
        {
            return;
        }
        var before = lastButtons.TryGetValue(pad, out var last) ? last : 0;
        lastButtons[pad] = buttons;
        if (CaptureLines.Presses(pad, before, buttons) is { } pressed)
        {
            log!.Capture(pressed);
        }
#endif
    }

#if DEBUG
    // Each pad's buttons at its last read, for the press lines. The pad number comes from the game's caller, so only
    // pads 0 to 7 are kept.
    private const int MaxCapturedPad = 7;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> lastButtons = new();
#endif
}

/// <summary>The keyboard read: <c>(32-bit value, pointer to the game's 15-byte keyboard state) → al</c>; it writes a
/// count of held keys at <c>+4</c> and up to six key codes from <c>+8</c>.</summary>
[GameHook(GameBuilds.Steam18330018)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class KeyboardReadHook : IGameHook, IChangesBehaviour
{
    private delegate nint Function(nint first, nint state);

    private const int CountOffset = 4;
    private const int SlotsOffset = 8;

    // Enter's bit in the fixed-key mask at +0 (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    private const int EnterBit = 0x400;

    private static readonly nint CurrentProcess = -1;

    private readonly InputFrame frame;
    private readonly MessageLog? log;
    private readonly Func<bool> nameEntryUp;
    private readonly InputStateChanges changes = new();
    private readonly Function callback;
    private IHook<Function>? hook;

    public KeyboardReadHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        frame = GameInputReads.Frame(services);
        log = services.Log;
        nameEntryUp = services.NameEntryUp;
        callback = OnCall;
    }

    public string SignatureName => "KeyboardRead";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    // https://learn.microsoft.com/windows/win32/api/memoryapi/nf-memoryapi-writeprocessmemory
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(nint process, nint address, byte[] buffer, nuint size, out nuint written);

    private nint OnCall(nint first, nint state)
    {
        var result = hook!.OriginalFunction(first, state);
        try
        {
            var slots = new byte[GameKeyList.Slots];
            if (ModuleMemoryReader.ReadInt32(state + CountOffset) is { } count &&
                ModuleMemoryReader.ReadBytes(state + SlotsOffset, slots))
            {
                var keys = GameKeyList.Read(count, slots);
                // The window is read here too: the keyboard may be read on frames, or a thread, the pad isn't.
                var answer = frame.Keys(keys, made: (result & 0xFF) != 0);
                var handed = answer.Keys;
                // ADR 0028's one translated press (#1106): the player's A on name entry, each read of its held Enter set
                // as a real Enter sets it, its mask bit and its code (docs/findings/name-entry-enter-keyboard-read-logged.md
                // and name-entry-enter-held-over-reads.md;
                // which of the two the screen reads is [NEEDS VERIFICATION]). Only on a read the original made.
                if (answer.Enter && ModuleMemoryReader.ReadInt32(state) is { } mask && (mask & EnterBit) == 0)
                {
                    var bits = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(bits, mask | EnterBit);
                    WriteProcessMemory(CurrentProcess, state, bits, 4, out _);
                }
                // While the settings menu keeps every key (#754), the fixed-key mask at +0 (Escape, the arrows, Enter)
                // is cleared too: the same 4 bytes of the state the original has just filled.
                if (answer.Blocked && ModuleMemoryReader.ReadInt32(state) is { } fixedKeys && fixedKeys != 0)
                {
                    WriteProcessMemory(CurrentProcess, state, new byte[4], 4, out _);
                }
                if (!handed.SequenceEqual(keys))
                {
                    // The count and the slots after it, in one write.
                    var written = new byte[SlotsOffset - CountOffset + GameKeyList.Slots];
                    BinaryPrimitives.WriteInt32LittleEndian(written, handed.Count);
                    GameKeyList.Write(handed).CopyTo(written, SlotsOffset - CountOffset);
                    WriteProcessMemory(CurrentProcess, state + CountOffset, written, (nuint)written.Length, out _);
                }
                if (log is not null)
                {
                    // On a name entry screen the held keys may spell the player's name (#585): counts only then.
                    var hide = nameEntryUp();
                    var text = string.Create(CultureInfo.InvariantCulture,
                        $"keys=0x{ModuleMemoryReader.ReadInt32(state) ?? 0:x8} held={Codes(keys, hide)} handed={Codes(handed, hide)} returned={result & 0xFF}{(answer.Enter ? " translated=enter" : "")}");
#if DEBUG
                    // The capture build (#930): on name entry, whether Enter's code is held, without the other keys.
                    if (hide)
                    {
                        text += " " + CaptureLines.Enter(keys);
                        CaptureRead(state, keys, answer.Enter);
                    }
                    else
                    {
                        lock (readCapture)
                        {
                            readCapture.Reset();
                        }
                    }
#endif
                    if (changes.Changed("keyboard", text))
                    {
                        log.InputChanged("keyboard", text);
                    }
                }
            }
        }
        catch (Exception)
        {
        }
        return result;
    }

#if DEBUG
    // The capture build (#1106): on name entry, the state read back after the mod's write, as the read returns it, with
    // the read's time and caller, for the lines KeyboardReadCapture picks. The caller is CallerAddress's first
    // candidate, which may come from its stack scan and be a stale return address: [NEEDS VERIFICATION].
    private readonly KeyboardReadCapture readCapture = new();
    private readonly CallerAddress caller = new();

    private void CaptureRead(nint state, IReadOnlyList<int> before, bool injected)
    {
        var slots = new byte[GameKeyList.Slots];
        var after = ModuleMemoryReader.ReadInt32(state + CountOffset) is { } count &&
            ModuleMemoryReader.ReadBytes(state + SlotsOffset, slots)
                ? GameKeyList.Read(count, slots)
                : [];
        var trace = caller.Find();
        var from = trace.Candidates.Count > 0
            ? string.Create(CultureInfo.InvariantCulture, $"0x{trace.Candidates[0].ReturnRva:x}")
            : "?";
        var sample = new KeyboardReadSample(before, injected, ModuleMemoryReader.ReadInt32(state) ?? 0, after, from);
        var microseconds = System.Diagnostics.Stopwatch.GetElapsedTime(0).Ticks / TimeSpan.TicksPerMicrosecond;
        IReadOnlyList<string> lines;
        lock (readCapture)
        {
            lines = readCapture.Read(microseconds, sample);
        }
        foreach (var line in lines)
        {
            log!.Capture(line);
        }
    }
#endif

    private static string Codes(IReadOnlyList<int> keys, bool countOnly) =>
        keys.Count == 0 ? "-"
        : countOnly ? string.Create(CultureInfo.InvariantCulture, $"{keys.Count}keys")
        : string.Join(',', keys.Select(key => key.ToString("x2", CultureInfo.InvariantCulture)));
}

/// <summary>The game window's procedure: <c>(HWND, 32-bit message, WPARAM, LPARAM) → LRESULT</c>, the Win32 window
/// procedure. Typed text reaches the game here, as the character messages <c>TranslateMessage</c> posts, not through
/// the keyboard read (#1086, docs/findings/window-proc-typed-text.md). While the settings menu keeps the keys, a
/// character message returns 0, the value a window that takes it returns, without reaching the original; every other
/// message, and every one while the menu is closed, goes on to it unchanged. Nothing is read or written.</summary>
[GameHook(GameBuilds.Steam18330018)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class GameWindowProcHook : IGameHook, IChangesBehaviour
{
    // Every argument pointer-sized (rule 9): the message's upper half is undefined, so the frame reads its low 32 bits.
    private delegate nint Function(nint window, nint message, nint wParam, nint lParam);

    private readonly InputFrame frame;
    private readonly Function callback;
    private IHook<Function>? hook;

    public GameWindowProcHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        frame = GameInputReads.Frame(services);
        callback = OnCall;
    }

    public string SignatureName => "GameWindowProc";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    private nint OnCall(nint window, nint message, nint wParam, nint lParam)
    {
        bool passes;
        try
        {
            passes = frame.PassesWindowMessage(message);
        }
        catch (Exception)
        {
            passes = true;
        }
        return passes ? hook!.OriginalFunction(window, message, wParam, lParam) : 0;
    }
}
