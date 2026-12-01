using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Metaphor.Core;
using Metaphor.Core.Input;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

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
