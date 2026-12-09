using System.Collections.Concurrent;
using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Input;

namespace Metaphor.Hooks;

// The hooks' capture lines (ADR 0034): each made only in dev mode, with a message log, by its own For, so a hook holds
// null in a player's run and logs and reads nothing for it. Rules.DevModeTypes lists them; the architecture tests
// check each is made only where dev mode is read.

/// <summary>The keyboard read's capture on name entry (#930, #1106): whether Enter's code is held, without the other
/// keys, and the state read back after the mod's write, with the read's time and caller, for the lines
/// <see cref="KeyboardReadCapture"/> picks. The caller is <see cref="CallerAddress"/>'s first candidate, which may come
/// from its stack scan and be a stale return address: [NEEDS VERIFICATION].</summary>
internal sealed class KeyboardCapture
{
    private readonly MessageLog log;
    private readonly KeyboardReadCapture readCapture = new();
    private readonly CallerAddress caller = new();

    private KeyboardCapture(MessageLog log) => this.log = log;

    /// <summary>The capture in dev mode with a message log; null otherwise.</summary>
    public static KeyboardCapture? For(HookServices services) =>
        services.DevMode.IsOn && services.Log is { } log ? new KeyboardCapture(log) : null;

    /// <summary>On name entry, logs the read-back lines and returns Enter's text for the keyboard line, with its
    /// leading space; elsewhere starts the read capture over and returns "".</summary>
    public string Read(bool nameEntry, nint state, IReadOnlyList<int> before, bool injected)
    {
        if (!nameEntry)
        {
            lock (readCapture)
            {
                readCapture.Reset();
            }
            return "";
        }
        var slots = new byte[GameKeyList.Slots];
        var after = ModuleMemoryReader.ReadInt32(state + KeyboardReadHook.CountOffset) is { } count &&
            ModuleMemoryReader.ReadBytes(state + KeyboardReadHook.SlotsOffset, slots)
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
            log.Capture(line);
        }
        return " " + CaptureLines.Enter(before);
    }
}

/// <summary>The pad read's capture (#809, #263, #257, #262): a named line for each watched button's press, as the game
/// read it, and with the playthrough probes' opt-in the pad-bits line on each mask change (#1737).</summary>
internal sealed class PadCapture
{
    // The pad number comes from the game's caller, so only pads 0 to 7 are kept.
    private const int MaxCapturedPad = 7;

    private readonly MessageLog log;
    private readonly bool padBits;
    // Each pad's buttons at its last read, for the press lines.
    private readonly ConcurrentDictionary<int, int> lastButtons = new();

    private PadCapture(MessageLog log, bool padBits)
    {
        this.log = log;
        this.padBits = padBits;
    }

    /// <summary>The capture in dev mode with a message log; null otherwise.</summary>
    public static PadCapture? For(HookServices services)
    {
        if (!services.DevMode.IsOn || services.Log is not { } log)
        {
            return null;
        }
        var folder = services.ModFolder;
        return new PadCapture(log, HookOptIn.Decide(devOnly: true, PlaythroughProbeMemory.OptInFile, services.DevMode,
            name => File.Exists(Path.Combine(folder, name))) == HookInclusion.Included);
    }

    public void Read(int pad, int buttons)
    {
        if (pad is < 0 or > MaxCapturedPad)
        {
            return;
        }
        var before = lastButtons.TryGetValue(pad, out var last) ? last : 0;
        lastButtons[pad] = buttons;
        if (CaptureLines.Presses(pad, before, buttons) is { } pressed)
        {
            log.Capture(pressed);
        }
        if (padBits && CaptureLines.PadBits(pad, before, buttons) is { } bits)
        {
            log.Capture(bits);
        }
    }
}

/// <summary>The window procedure's capture (#1106, #930): while name entry is up, Enter, Backspace, Tab and Esc as key
/// or character messages, and IME compositions without their text, so a session can line a real Enter up with the
/// screen's state line. The game's text input handler takes WM_CHAR 0x0D as the end of typing
/// (docs/findings/name-entry-enter-is-a-window-character.md). Logged only; the message goes on unchanged.</summary>
internal sealed class WindowKeyCapture
{
    private readonly MessageLog log;
    private readonly Func<bool> nameEntryUp;

    private WindowKeyCapture(MessageLog log, Func<bool> nameEntryUp)
    {
        this.log = log;
        this.nameEntryUp = nameEntryUp;
    }

    /// <summary>The capture in dev mode with a message log; null otherwise.</summary>
    public static WindowKeyCapture? For(HookServices services) =>
        services.DevMode.IsOn && services.Log is { } log ? new WindowKeyCapture(log, services.NameEntryUp) : null;

    public void Read(nint message, nint wParam)
    {
        if (nameEntryUp() && CaptureLines.NameEntryWindowKey((uint)(message & 0xFFFF_FFFF), wParam) is { } line)
        {
            log.Capture(line);
        }
    }
}

/// <summary>The name entry screen's capture (#930, #1106): the keyboard object's event bits at +0xa0, which the typing
/// state reads through vf20 (0xe8c7e0; docs/findings/name-entry-static.md), logged when they change, so a session can
/// line a real Enter press up with the bit it sets; and the screen's own state at +0x18, which fclNameEntry::vf2
/// (0x4ff900) switches on: 2 while typing, 3 once typing ended
/// (docs/findings/name-entry-enter-is-a-window-character.md).</summary>
internal sealed class NameEntryCapture
{
    private const int EventBitsOffset = 0xa0;
    private const int StateOffset = 0x18;

    private readonly MessageLog log;
    private readonly InputStateChanges events = new();

    private NameEntryCapture(MessageLog log) => this.log = log;

    /// <summary>The capture in dev mode with a message log; null otherwise.</summary>
    public static NameEntryCapture? For(HookServices services) =>
        services.DevMode.IsOn && services.Log is { } log ? new NameEntryCapture(log) : null;

    public void Read(nint entry, int keyboardOffset)
    {
        var state = CaptureLines.NameEntryState(ModuleMemoryReader.ReadInt32(entry + StateOffset));
        if (events.Changed("name-entry-state", state))
        {
            log.Capture(state);
        }
        if (ModuleMemoryReader.ReadPointer(entry + keyboardOffset) is not { } keyboard || keyboard == 0)
        {
            return;
        }
        var line = CaptureLines.NameEntryEvents(keyboard, ModuleMemoryReader.ReadInt32(keyboard + EventBitsOffset));
        if (events.Changed("name-entry", line))
        {
            log.Capture(line);
        }
    }
}

/// <summary>Battle's item list's capture (#937's session probe): on each input, the rows of the choice's +0x23e8 array
/// and the focused one, logged when that changed, so a session matches each row's second int with the count on screen
/// (<see cref="CaptureReads.BattleItems"/>). The reads go through the reader the cursor hook hands it.</summary>
internal sealed class BattleItemsCapture
{
    private readonly MessageLog log;
    private readonly InputStateChanges rows = new();

    private BattleItemsCapture(MessageLog log) => this.log = log;

    /// <summary>The capture in dev mode with a message log; null otherwise.</summary>
    public static BattleItemsCapture? For(HookServices services) =>
        services.DevMode.IsOn && services.Log is { } log ? new BattleItemsCapture(log) : null;

    public void Read(long owner, int focus, Func<long, byte[], bool> readBytes)
    {
        if (CaptureReads.BattleItems(owner, focus, readBytes) is { } line && rows.Changed("battle-items", line))
        {
            log.Capture(line);
        }
    }
}

/// <summary>The field enemies' AI state and HP (#649), added to an enemy's identify line to settle #649's and #696's
/// leads in a session.</summary>
internal sealed class FieldEnemyCapture
{
    private FieldEnemyCapture()
    {
    }

    /// <summary>The capture in dev mode; null otherwise.</summary>
    public static FieldEnemyCapture? For(DevMode devMode) => devMode.IsOn ? new FieldEnemyCapture() : null;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822",
        Justification = "An instance method, so only a capture made in dev mode can call it.")]
    public string Describe(nint unit) => FieldEnemyState.Describe(unit,
        address => ModuleMemoryReader.ReadPointer((nint)address), address => ModuleMemoryReader.ReadInt32((nint)address));
}
