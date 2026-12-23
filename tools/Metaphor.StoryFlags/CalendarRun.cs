using System.Globalization;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>A field script function's calendar condition (#2190): the script (<c>door/door_0011_001</c>, its path under
/// <c>field/source/script</c> without the extension), the function, and the condition.</summary>
public sealed record TimeGate(string Script, string Function, CalendarClause Clause);

/// <summary>The <c>--calendar</c> run (#2190): reads the extracted game files and writes the calendar data,
/// <c>schedule.json</c>, <c>time-gates.json</c> and <c>people-hours.json</c>, into <see cref="Folder"/>; with
/// <c>--check</c>, whether those files are current. Needs the extracted files, so it runs locally, never in CI.</summary>
public static class CalendarRun
{
    /// <summary>The calendar data's folder, from the repository root.</summary>
    public const string Folder = "data/calendar";

    /// <summary>The files' format.</summary>
    public const int Format = 2;

    /// <summary>The files, in the order the run writes them.</summary>
    public static readonly IReadOnlyList<string> Files = ["schedule.json", "time-gates.json", "people-hours.json", "door-hours.json"];

    /// <summary>The field scripts' folder under the extracted folder.</summary>
    public const string ScriptsFolder = "COMMON/field/source/script";

    /// <summary>The scripts every field script carries a copy of (<c>Field_KillTime_Check_General</c> and the rest);
    /// their functions are read once, from here.</summary>
    public const string LibraryFolder = "function";

    private const string Source = "tools/Metaphor.StoryFlags --calendar, docs/findings/calendar-schedule-and-time-gates-static.md";

    /// <summary>Writes (or with <c>--check</c> compares) the calendar data; 0 done or current, 1 stale, 2 a usage
    /// error or a missing folder.</summary>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string? root = null;
        var outDir = Folder;
        var check = false;
        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--check":
                    check = true;
                    break;
                case "--out" when i + 1 < args.Count:
                    outDir = args[++i];
                    break;
                case var a when a.StartsWith("--", StringComparison.Ordinal) || root is not null:
                    error.WriteLine(StoryFlagsCommand.Usage);
                    return 2;
                default:
                    root = args[i];
                    break;
            }
        }
        if (root is null)
        {
            error.WriteLine(StoryFlagsCommand.Usage);
            return 2;
        }
        if (!Directory.Exists(Path.Combine(root, CalendarSchedule.SchedulerFolder)) || !Directory.Exists(Path.Combine(root, ScriptsFolder)))
        {
            error.WriteLine($"no extracted scheduler or field scripts under {Path.GetFileName(Path.GetFullPath(root))}");
            return 2;
        }
        var schedule = ReadSchedule(root);
        var gates = ReadGates(root);
        var people = ReadPeople(root);
        var doors = ReadDoors(root, schedule);
        string[] texts = [ScheduleJson(schedule), GatesJson(gates), PeopleJson(people), DoorsJson(doors)];
        output.WriteLine($"played slots {schedule.Count}, day limits {schedule.Count(s => s.DayLimit is not null)}; " +
            $"calendar conditions {gates.Count} in {gates.Select(g => g.Script).Distinct().Count()} scripts; " +
            $"people rows {people.Count}; door hours {doors.Count(d => d.Opens is not null)} by time of day, " +
            $"{doors.Count(d => d.Date is not null)} by date");
        if (check)
        {
            var stale = Stale(outDir, texts);
            if (stale.Count > 0)
            {
                error.WriteLine($"stale: {string.Join(", ", stale)}; rerun without --check");
                return 1;
            }
            output.WriteLine("current");
            return 0;
        }
        Directory.CreateDirectory(outDir);
        for (var i = 0; i < Files.Count; i++)
        {
            File.WriteAllText(Path.Combine(outDir, Files[i]), texts[i], new UTF8Encoding(false));
        }
        output.WriteLine($"wrote {string.Join(", ", Files)}");
        return 0;
    }

    /// <summary>The files of <see cref="Files"/> under <paramref name="outDir"/> that are missing or differ from
    /// <paramref name="texts"/>, in the same order (line endings aside).</summary>
    public static IReadOnlyList<string> Stale(string outDir, IReadOnlyList<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return [.. Files.Where((f, i) => !File.Exists(Path.Combine(outDir, f)) ||
            File.ReadAllText(Path.Combine(outDir, f)).ReplaceLineEndings("\n") != texts[i])];
    }

    /// <summary>Every scheduler script's played slots, by script name.</summary>
    public static IReadOnlyList<ScheduleSlot> ReadSchedule(string root)
    {
        var slots = new List<ScheduleSlot>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, CalendarSchedule.SchedulerFolder), "*.cnut").Order(StringComparer.Ordinal))
        {
            if (SquirrelScript.Read(File.ReadAllBytes(file)) is { } functions)
            {
                slots.AddRange(CalendarSchedule.Read(Path.GetFileNameWithoutExtension(file), functions));
            }
        }
        return slots;
    }

    /// <summary>Every field script function's calendar conditions, the shared library's read once.</summary>
    public static IReadOnlyList<TimeGate> ReadGates(string root)
    {
        var (scripts, library) = ReadScripts(root);
        return Gates(scripts, library);
    }

    /// <summary>When each door refuses and what opens it (#2208), the calendar's flag days from
    /// <paramref name="schedule"/>.</summary>
    public static IReadOnlyList<DoorShut> ReadDoors(string root, IReadOnlyList<ScheduleSlot> schedule)
    {
        var (scripts, library) = ReadScripts(root);
        return DoorHours.Read(scripts, library, FlagDays(schedule, TurnedOn(scripts.SelectMany(s => s.Functions))));
    }

    /// <summary>The flags <paramref name="functions"/> turn on by a <c>BitOn</c> with a constant.</summary>
    public static IReadOnlySet<int> TurnedOn(IEnumerable<SquirrelFunction> functions) => functions
        .SelectMany(CalendarConditions.Calls).Where(c => c.Name == "BitOn" && c.Arguments is [int])
        .Select(c => (int)c.Arguments[0]!).ToHashSet();

    /// <summary>The flags the calendar turns on on one day only and no field script turns on, each with that day. Only
    /// year 1's scripts (<c>schedule_01_MM</c>) are read, whose number is the month
    /// (docs/findings/calendar-schedule-and-time-gates-static.md).</summary>
    public static IReadOnlyDictionary<int, DoorDate> FlagDays(IReadOnlyList<ScheduleSlot> schedule, IReadOnlySet<int> elsewhere)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(elsewhere);
        const string Year = "schedule_01_";
        return schedule.SelectMany(s => s.On.Select(flag => (Flag: flag, s.Script, s.Day)))
            .GroupBy(s => s.Flag)
            .Where(g => !elsewhere.Contains(g.Key) && g.Select(s => (s.Script, s.Day)).Distinct().Count() == 1 &&
                g.First().Script.StartsWith(Year, StringComparison.Ordinal))
            .ToDictionary(g => g.Key, g => new DoorDate(g.Key,
                int.Parse(g.First().Script[Year.Length..], CultureInfo.InvariantCulture), g.First().Day));
    }

    private static (IReadOnlyList<(string Name, IReadOnlyList<SquirrelFunction> Functions)> Scripts, IReadOnlySet<string> Library)
        ReadScripts(string root)
    {
        var folder = Path.Combine(root, ScriptsFolder);
        var scripts = Directory.EnumerateFiles(folder, "*.cnut", SearchOption.AllDirectories)
            .Select(f => (Name: Path.ChangeExtension(Path.GetRelativePath(folder, f), null).Replace('\\', '/'), Functions: SquirrelScript.Read(File.ReadAllBytes(f))))
            .Where(s => s.Functions is not null).OrderBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => (s.Name, (IReadOnlyList<SquirrelFunction>)s.Functions!)).ToList();
        var library = scripts.Where(s => IsLibrary(s.Name)).SelectMany(s => s.Item2).Select(f => f.Name)
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
        return (scripts, library);
    }

    /// <summary>The calendar conditions of <paramref name="scripts"/>' named functions, leaving out a function of the
    /// <paramref name="library"/> outside the library's own scripts.</summary>
    public static IReadOnlyList<TimeGate> Gates(IEnumerable<(string Name, IReadOnlyList<SquirrelFunction> Functions)> scripts,
        IReadOnlySet<string> library)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(library);
        var gates = new List<TimeGate>();
        foreach (var (name, functions) in scripts)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var f in functions)
            {
                if (f.Name is null || (!IsLibrary(name) && library.Contains(f.Name)) || !seen.Add(f.Name))
                {
                    continue;
                }
                gates.AddRange(CalendarConditions.Read(f).Select(c => new TimeGate(name, f.Name, c)));
            }
        }
        return gates;
    }

    /// <summary>Every people table's rows that name a person, by field.</summary>
    public static IReadOnlyList<PersonHours> ReadPeople(string root)
    {
        var folder = Path.Combine(root, CalendarSchedule.PeopleFolder);
        if (!Directory.Exists(folder))
        {
            return [];
        }
        return [.. Directory.EnumerateFiles(folder, "*.npctbl").Order(StringComparer.Ordinal)
            .SelectMany(f => CalendarSchedule.People(Path.GetFileNameWithoutExtension(f), File.ReadAllBytes(f)) ?? [])];
    }

    /// <summary><c>schedule.json</c>: a line per played slot.</summary>
    public static string ScheduleJson(IReadOnlyList<ScheduleSlot> slots) => Lines("slots", slots, s =>
        $"{{\"script\": {Str(s.Script)}, \"day\": {Int(s.Day)}, \"slot\": {Str(CalendarSlots.Name(s.Slot))}, " +
        $"\"events\": {Strs(s.Events)}, \"on\": {Flags(s.On)}, \"off\": {Flags(s.Off)}, " +
        $"\"dayLimit\": {(s.DayLimit is { } d ? Int(d) : "null")}, \"places\": {Strs(s.Places)}, \"calls\": {Strs(s.Calls)}, " +
        $"\"loadsField\": {(s.LoadsField ? "true" : "false")}}}");

    /// <summary><c>time-gates.json</c>: a line per calendar condition.</summary>
    public static string GatesJson(IReadOnlyList<TimeGate> gates) => Lines("gates", gates, g =>
        $"{{\"script\": {Str(g.Script)}, \"function\": {Str(g.Function)}, \"at\": {Int(g.Clause.At)}, " +
        $"\"tests\": {Strs(g.Clause.Tests)}, \"any\": {(g.Clause.Any ? "true" : "false")}}}");

    /// <summary><c>people-hours.json</c>: a line per people table row that names a person.</summary>
    public static string PeopleJson(IReadOnlyList<PersonHours> people) => Lines("people", people, p =>
        $"{{\"field\": {Str(p.Field)}, \"row\": {Int(p.Row)}, \"name\": {Str(p.Name)}, \"script\": {Str(p.Script)}, " +
        $"\"from\": {Hex(p.From)}, \"until\": {Hex(p.Until)}, \"dayNight\": {Str(p.DayNight)}, \"weekdays\": {Str(p.Weekdays)}, " +
        $"\"weather\": {Str(p.Weather)}}}");

    /// <summary><c>door-hours.json</c>: a line per door, slot and set of flags it refuses in.</summary>
    public static string DoorsJson(IReadOnlyList<DoorShut> doors) => Lines("doors", doors, d =>
        $"{{\"script\": {Str(d.Script)}, \"door\": {Str(d.Function)}, \"shut\": {Str(d.Slot)}, " +
        $"\"on\": {Flags(d.On)}, \"off\": {Flags(d.Off)}, \"opens\": {(d.Opens is { } o ? Str(o) : "null")}, " +
        $"\"date\": {(d.Date is { } date ? $"{{\"flag\": {Hex(date.Flag)}, \"month\": {Int(date.Month)}, \"day\": {Int(date.Day)}}}" : "null")}}}");

    private static bool IsLibrary(string script) => script.StartsWith(LibraryFolder + "/", StringComparison.Ordinal);

    private static string Lines<T>(string key, IReadOnlyList<T> items, Func<T, string> line)
    {
        var text = new StringBuilder("{\n");
        text.Append("  \"format\": ").Append(Int(Format)).Append(",\n");
        text.Append("  \"build\": ").Append(Str(RowWriter.Build)).Append(",\n");
        text.Append("  \"source\": ").Append(Str(Source)).Append(",\n");
        text.Append("  \"").Append(key).Append("\": [");
        for (var i = 0; i < items.Count; i++)
        {
            text.Append(i == 0 ? "\n    " : ",\n    ").Append(line(items[i]));
        }
        text.Append(items.Count == 0 ? "]\n}\n" : "\n  ]\n}\n");
        return text.ToString();
    }

    private static string Str(string s) => JsonSerializer.Serialize(s);

    private static string Int(int i) => i.ToString(CultureInfo.InvariantCulture);

    private static string Strs(IEnumerable<string> items) => "[" + string.Join(", ", items.Select(Str)) + "]";

    private static string Flags(IEnumerable<int> flags) => Strs(flags.Select(f => $"0x{f.ToString("x", CultureInfo.InvariantCulture)}"));

    private static string Hex(int? flag) => flag is { } f ? Str($"0x{f.ToString("x", CultureInfo.InvariantCulture)}") : "null";
}
