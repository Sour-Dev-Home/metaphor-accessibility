using Metaphor.Core;
using Metaphor.Core.Menus;
using static System.FormattableString;

namespace Metaphor.Hooks;

/// <summary>Reads a Calendar day's event labels from the game's calendar data (#193): the pointer <c>C</c> at the global
/// the <c>.ecode</c> panel fill <c>CalendarDayEvents</c> (<c>0xf2be40</c>) loads with <c>mov rdi,[rip+disp32]</c>
/// (7 bytes) at <c>+0x30</c>. Day <c>d</c>'s label <c>i</c> is the string at <c>[C+0x50] + d × 0x260 + 8 + i × 0x80</c>
/// (<c>0x72a1f0</c>), <c>d</c> from <see cref="CalendarEvents.DayIndex"/>
/// (docs/findings/calendar-day-events-static.md). Game build 548ddc95… (Steam build 18330018). Only read, through
/// <see cref="ModuleMemoryReader"/>; nothing is hooked, called or written. [NEEDS VERIFICATION] in memory.</summary>
internal sealed class CalendarTableRead : IReadsGlobal
{
    private const int DayTable = 0x50;

    private static readonly GlobalSpec Spec = new(
        "calendar data", [GameBuilds.Steam18330018], "CalendarDayEvents",
        LoadOffset: 0x30, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the Calendar's events");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => global = address;

    /// <summary>The day's labels and what the read found, as numbers, for a dev-mode line; null labels when unknown.
    /// </summary>
    public (IReadOnlyList<string>? Labels, string State) Labels(int month, int day)
    {
        if (CalendarEvents.DayIndex(month, day) is not { } index)
        {
            return (null, Invariant($"month={month} day={day} no plain record"));
        }
        if (global == 0 || ModuleMemoryReader.ReadPointer(global) is not { } data || data == 0 ||
            ModuleMemoryReader.ReadPointer(data + DayTable) is not { } table || table == 0)
        {
            return (null, "calendar data not loaded");
        }
        var fields = new byte[CalendarEvents.PerDay * CalendarEvents.LabelSize];
        if (!ModuleMemoryReader.ReadBytes(
            table + index * CalendarEvents.DaySize + CalendarEvents.FirstLabel, fields))
        {
            return (null, Invariant($"index={index} unreadable"));
        }
        var labels = CalendarEvents.Labels(fields);
        return (labels, labels is null
            ? Invariant($"index={index} not labels")
            : Invariant($"index={index} labels={string.Join('|', labels)}"));
    }
}

/// <summary>Reads the main-quest calendar's gate (#193): the pointer <c>Q</c> at the global the <c>.ecode</c> label check
/// <c>CalendarEventGate</c> (<c>0x3bdf10</c>) loads with <c>mov rcx,[rip+disp32]</c> (7 bytes) at <c>+0x17</c>. Its rows
/// are <c>L = [[Q+0x18]+0x40]</c>: the count at <c>L+8</c>, rows of 18 bytes from <c>L+0x10</c>
/// (<see cref="CalendarEvents.Gate"/>; docs/findings/calendar-day-events-static.md). Game build 548ddc95… (Steam build
/// 18330018). Only read, through <see cref="ModuleMemoryReader"/>; nothing is hooked, called or written.
/// [NEEDS VERIFICATION] in memory.</summary>
internal sealed class CalendarGateRead : IReadsGlobal
{
    private const int Holder = 0x18;
    private const int Rows = 0x40;
    private const int Count = 8;
    private const int FirstRow = 0x10;

    private static readonly GlobalSpec Spec = new(
        "main-quest calendar", [GameBuilds.Steam18330018], "CalendarEventGate",
        LoadOffset: 0x17, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the Calendar's events");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => global = address;

    /// <summary>The gate's rows and what the read found, for a dev-mode line; a null gate when unknown.</summary>
    public (IReadOnlyDictionary<string, int>? Gate, string State) Gate()
    {
        if (global == 0 || ModuleMemoryReader.ReadPointer(global) is not { } quests || quests == 0 ||
            ModuleMemoryReader.ReadPointer(quests + Holder) is not { } holder || holder == 0 ||
            ModuleMemoryReader.ReadPointer(holder + Rows) is not { } rows || rows == 0)
        {
            return (null, "gate not loaded");
        }
        if (ModuleMemoryReader.ReadInt32(rows + Count) is not { } count || count is < 0 or > CalendarEvents.MaxGateRows)
        {
            return (null, "gate count unexpected");
        }
        var bytes = new byte[count * CalendarEvents.GateRowSize];
        if (!ModuleMemoryReader.ReadBytes(rows + FirstRow, bytes))
        {
            return (null, Invariant($"gate count={count} unreadable"));
        }
        var gate = CalendarEvents.Gate(bytes);
        return (gate, Invariant($"gate count={count} flagged={gate?.Count}"));
    }
}

/// <summary>The labels the Calendar's day panel shows (#193): the day's labels from <see cref="CalendarTableRead"/>, less
/// those <see cref="CalendarGateRead"/> locks behind an unset story flag. Dev mode logs each change in what a read
/// found, the probe a by-ear session checks.</summary>
internal sealed class CalendarEventLabels(
    CalendarTableRead table, CalendarGateRead gate, Func<int, bool?> storyFlag, Action<string>? log = null)
{
    private readonly Lock sync = new();
    private string? lastState;

    /// <summary>The shown labels for <paramref name="month"/> and <paramref name="day"/>, or null when unknown.</summary>
    public IReadOnlyList<string>? Shown(int month, int day)
    {
        var (labels, labelState) = table.Labels(month, day);
        var (rows, gateState) = labels is { Count: > 0 } ? gate.Gate() : (new Dictionary<string, int>(), "not asked");
        var shown = CalendarEvents.Shown(labels, rows, storyFlag);
        if (log is not null)
        {
            var state = Invariant(
                $"calendar events month={month} day={day} {labelState} {gateState} shown={(shown is null ? "?" : string.Join('|', shown))}");
            lock (sync)
            {
                if (state == lastState)
                {
                    return shown;
                }
                lastState = state;
            }
            log(state);
        }
        return shown;
    }
}
