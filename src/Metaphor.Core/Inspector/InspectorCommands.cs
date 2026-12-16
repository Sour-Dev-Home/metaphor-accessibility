using System.Globalization;
using System.Text;

namespace Metaphor.Core.Inspector;

/// <summary>The live inspector's commands (#291): read-only questions about the running game's memory, each answered
/// through <see cref="MemoryText.ReadAddress"/>, so nothing here can write memory, call game code or hook. A request is
/// one line, a command name and its arguments separated by spaces; the response is one line, <c>ok ...</c> or
/// <c>err ...</c>. The commands are documented in docs/contributors/how-to/inspect-the-running-game.md. Not
/// thread-safe: one session asks at a time.</summary>
/// <param name="moduleBase">The game exe's address.</param>
/// <param name="moduleSize">The game exe's size in memory.</param>
/// <param name="read">Reads memory, failing instead of faulting.</param>
/// <param name="taskList">The address the engine's task list starts from (<see cref="TaskList"/>), or null when the
/// loader didn't locate it on this game build.</param>
public sealed class InspectorCommands(
    long moduleBase, long moduleSize, MemoryText.ReadAddress read, long? taskList = null)
{
    /// <summary>The most bytes one <c>read</c> returns.</summary>
    public const int MaxReadBytes = 4096;

    /// <summary>The most offsets one <c>follow</c> walks.</summary>
    public const int MaxPathSteps = 16;

    /// <summary>The most watches a session keeps.</summary>
    public const int MaxWatches = 64;

    /// <summary>The most bytes one watch covers.</summary>
    public const int MaxWatchBytes = 256;

    /// <summary>The most characters of task names one reply holds; the rest are counted.</summary>
    public const int MaxTaskText = 8192;

    /// <summary>Every command, in the order <c>help</c> lists them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["help", "base", "read", "follow", "rtti", "watch", "watches", "changes", "unwatch", "tasks", "taskchanges"];

    private const string Help =
        "ok help | base | read <addr> <count> | follow <addr> <offset>... | rtti <addr> | watch <addr> <count> | " +
        "watches | changes | unwatch <id> | tasks | taskchanges; <addr> is 0x<hex> or base+0x<hex>, <offset> 0x<hex> or -0x<hex>";

    private readonly SortedDictionary<int, Watch> watches = [];
    private int nextWatch = 1;
    private IReadOnlyList<GameTask>? lastTasks;

    /// <summary>The response line to the request <paramref name="line"/>, without a newline. Never throws on a bad
    /// request.</summary>
    public string Respond(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words is [] ? Unknown : words[0] switch
        {
            "help" when words.Length == 1 => Help,
            "base" when words.Length == 1 => $"ok {Hex(moduleBase)} {Hex(moduleSize)}",
            "read" => Read(words),
            "follow" => Follow(words),
            "rtti" => Rtti(words),
            "watch" => AddWatch(words),
            "watches" when words.Length == 1 => ListWatches(),
            "changes" when words.Length == 1 => Changes(),
            "unwatch" => Unwatch(words),
            "tasks" when words.Length == 1 => Tasks(),
            "taskchanges" when words.Length == 1 => TaskChanges(),
            _ => Unknown,
        };
    }

    private const string Unknown = "err unknown command; try help";

    private string Read(string[] words)
    {
        if (words.Length != 3 || Address(words[1]) is not { } address || Count(words[2]) is not { } count)
        {
            return "err usage: read <addr> <count>";
        }
        if (count is < 1 or > MaxReadBytes)
        {
            return $"err count must be 1 to {MaxReadBytes}";
        }
        var buffer = new byte[count];
        return read(address, buffer) ? "ok " + Convert.ToHexStringLower(buffer) : "err unreadable";
    }

    private string Follow(string[] words)
    {
        if (words.Length < 3 || Address(words[1]) is not { } address)
        {
            return "err usage: follow <addr> <offset>...";
        }
        if (words.Length - 2 > MaxPathSteps)
        {
            return $"err at most {MaxPathSteps} offsets";
        }
        var offsets = new long[words.Length - 2];
        for (var i = 0; i < offsets.Length; i++)
        {
            if (Offset(words[i + 2]) is not { } offset)
            {
                return "err usage: follow <addr> <offset>...";
            }
            offsets[i] = offset;
        }
        for (var step = 0; step < offsets.Length; step++)
        {
            if (ReadInt64(address) is not { } pointer)
            {
                return $"err unreadable at step {step + 1} ({Hex(address)})";
            }
            address = unchecked(pointer + offsets[step]);
        }
        return "ok " + Hex(address);
    }

    private string Rtti(string[] words)
    {
        if (words.Length != 2 || Address(words[1]) is not { } address)
        {
            return "err usage: rtti <addr>";
        }
        var name = RttiName.Of(
            address, moduleBase, moduleSize,
            ReadInt64,
            ReadInt32,
            at => MemoryText.ReadAnsi(read, at, 256));
        return name is null ? "err no class" : "ok " + name;
    }

    // Arrays rather than stackalloc: the architecture rules treat a span over a raw pointer as a memory write.
    private long? ReadInt64(long address)
    {
        var buffer = new byte[sizeof(long)];
        return read(address, buffer) ? BitConverter.ToInt64(buffer) : null;
    }

    private int? ReadInt32(long address)
    {
        var buffer = new byte[sizeof(int)];
        return read(address, buffer) ? BitConverter.ToInt32(buffer) : null;
    }

    private string AddWatch(string[] words)
    {
        if (words.Length != 3 || Address(words[1]) is not { } address || Count(words[2]) is not { } count)
        {
            return "err usage: watch <addr> <count>";
        }
        if (count is < 1 or > MaxWatchBytes)
        {
            return $"err count must be 1 to {MaxWatchBytes}";
        }
        if (watches.Count >= MaxWatches)
        {
            return $"err at most {MaxWatches} watches";
        }
        var id = nextWatch++;
        watches[id] = new Watch(address, count, Snapshot(address, count));
        return $"ok {id.ToString(CultureInfo.InvariantCulture)}";
    }

    private string ListWatches() =>
        Ok(watches.Select(pair => $"{Id(pair.Key)}={Hex(pair.Value.Address)}+{pair.Value.Count.ToString(CultureInfo.InvariantCulture)}"));

    private string Changes()
    {
        var changed = new List<string>();
        foreach (var (id, watch) in watches)
        {
            var now = Snapshot(watch.Address, watch.Count);
            if (now != watch.Last)
            {
                watch.Last = now;
                changed.Add($"{Id(id)}={now ?? "unreadable"}");
            }
        }
        return Ok(changed);
    }

    private string Unwatch(string[] words)
    {
        if (words.Length != 2 || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return "err usage: unwatch <id>";
        }
        return watches.Remove(id) ? "ok" : $"err no watch {Id(id)}";
    }

    /// <summary>Every running task's name, and remembers them for <see cref="TaskChanges"/>.</summary>
    private string Tasks()
    {
        if (ReadTasks(out var whyNot) is not { } tasks)
        {
            return whyNot;
        }
        lastTasks = tasks;
        return Ok(Named("", tasks).Prepend($"{Id(tasks.Count)} tasks:"));
    }

    /// <summary>The tasks that started (<c>+</c>) and ended (<c>-</c>) since the last list, which this one replaces. Told
    /// apart by address and the engine's own number, so a task that ended and started again under the same name shows as both.</summary>
    private string TaskChanges()
    {
        if (lastTasks is not { } before)
        {
            return "err no task list to compare; run tasks first";
        }
        if (ReadTasks(out var whyNot) is not { } tasks)
        {
            return whyNot;
        }
        lastTasks = tasks;
        var (then, now) = (before.Select(Key).ToHashSet(), tasks.Select(Key).ToHashSet());
        var started = tasks.Where(task => !then.Contains(Key(task)));
        var ended = before.Where(task => !now.Contains(Key(task)));
        // Concat, not spreads: a spread list compiles to a raw-memory call the architecture rules refuse.
        return Ok(Named("+", started).Concat(Named("-", ended)));

        static (long Address, long Uid) Key(GameTask task) => (task.Address, task.Uid);
    }

    private IReadOnlyList<GameTask>? ReadTasks(out string whyNot)
    {
        if (taskList is not { } start)
        {
            whyNot = "err the task list wasn't located on this game build";
            return null;
        }
        var (tasks, reason) = new TaskList(read, start).Read();
        whyNot = "err " + reason;
        return tasks;
    }

    /// <summary>The names in order, each once with how many tasks have it, up to half of <see cref="MaxTaskText"/> so
    /// what started and what ended both fit.</summary>
    private static List<string> Named(string sign, IEnumerable<GameTask> tasks)
    {
        var items = new List<string>();
        var length = 0;
        var left = 0;
        foreach (var name in tasks.GroupBy(task => task.Name).OrderBy(name => name.Key, StringComparer.Ordinal))
        {
            var item = $"{sign}\"{name.Key}\"{(name.Count() > 1 ? $" x{Id(name.Count())}" : "")}";
            if (left > 0 || length + item.Length + 1 > MaxTaskText / 2)
            {
                left++;
                continue;
            }
            length += item.Length + 1;
            items.Add(item);
        }
        if (left > 0)
        {
            items.Add($"{sign}({Id(left)} more names)");
        }
        return items;
    }

    /// <summary>The bytes at <paramref name="address"/> as hex, or null when they can't all be read.</summary>
    private string? Snapshot(long address, int count)
    {
        var buffer = new byte[count];
        return read(address, buffer) ? Convert.ToHexStringLower(buffer) : null;
    }

    private static string Ok(IEnumerable<string> items)
    {
        var text = new StringBuilder("ok");
        foreach (var item in items)
        {
            text.Append(' ').Append(item);
        }
        return text.ToString();
    }

    /// <summary><c>0x</c> and hex digits for an address, or <c>base+0x</c> and hex digits for one in the module.</summary>
    private long? Address(string word) =>
        word.StartsWith("base+", StringComparison.Ordinal)
            ? ParseHex(word["base+".Length..]) is { } rva ? unchecked(moduleBase + rva) : null
            : ParseHex(word);

    /// <summary><c>0x</c> and hex digits, with an optional leading minus.</summary>
    private static long? Offset(string word) =>
        word.StartsWith('-') ? ParseHex(word[1..]) is { } value ? -value : null : ParseHex(word);

    /// <summary>Decimal digits or <c>0x</c> and hex digits; a minus sign is accepted so the range check refuses it. A hex
    /// count past <see cref="int.MaxValue"/>, including one that wraps to a negative <c>long</c>, is refused rather than
    /// cut down to its low bits (#393).</summary>
    private static int? Count(string word) =>
        word.StartsWith("0x", StringComparison.Ordinal)
            ? ParseHex(word) is { } value && value is >= 0 and <= int.MaxValue ? (int)value : null
            : int.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var count) ? count : null;

    private static long? ParseHex(string word) =>
        word.StartsWith("0x", StringComparison.Ordinal) && word.Length is > 2 and <= 18 &&
        ulong.TryParse(word.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            ? unchecked((long)value)
            : null;

    private static string Hex(long value) => "0x" + value.ToString("x", CultureInfo.InvariantCulture);

    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);

    private sealed class Watch(long address, int count, string? last)
    {
        public long Address { get; } = address;
        public int Count { get; } = count;
        public string? Last { get; set; } = last;
    }
}
