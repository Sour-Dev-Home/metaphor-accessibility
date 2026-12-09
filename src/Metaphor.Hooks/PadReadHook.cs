using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Metaphor.Core;
using Metaphor.Core.Input;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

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
#if DEBUG
        var folder = services.ModFolder;
        padBits = HookOptIn.Decide(devOnly: true, PlaythroughProbeMemory.OptInFile, services.DevMode,
            name => File.Exists(Path.Combine(folder, name))) == HookInclusion.Included;
#endif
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
    // written back only when a control changed them or the settings menu's block set them at rest (#1483), so with no
    // stick control on and the menu closed nothing is written. A changed stick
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
        if (padBits && CaptureLines.PadBits(pad, before, buttons) is { } bits)
        {
            log!.Capture(bits);
        }
#endif
    }

#if DEBUG
    // #1737: the named pad-bits line on each mask change, with the playthrough probes' opt-in only.
    private readonly bool padBits;

    // Each pad's buttons at its last read, for the press lines. The pad number comes from the game's caller, so only
    // pads 0 to 7 are kept.
    private const int MaxCapturedPad = 7;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> lastButtons = new();
#endif
}
