using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Menus;

/// <summary>One small table once it has loaded, read from the player's own archive off the game's thread, as the
/// equipment tables are (<see cref="EquipmentTableSource"/>). Null until then, and when it couldn't be read.</summary>
public sealed class ArchiveTableSource<T> where T : class
{
    private readonly string path;
    private readonly int maxSize;
    private readonly Func<byte[], T?> parse;
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile T? table;
    private int started;

    /// <summary>Reads <paramref name="path"/>, of at most <paramref name="maxSize"/> bytes, from the archive
    /// <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called; <paramref name="parse"/> gives null
    /// for bytes that aren't the table. <paramref name="log"/> is told what came of it: a line naming no folder.</summary>
    public ArchiveTableSource(
        string path, int maxSize, Func<byte[], T?> parse, Func<Stream> open, Action<string> log,
        TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(parse);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.path = path;
        this.maxSize = maxSize;
        this.parse = parse;
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>The table, or null while it loads or when it couldn't be read.</summary>
    public T? Table => table;

    /// <summary>Starts the read on the thread pool, the first time only; returns it, or a finished task after.</summary>
    public Task Start() =>
        Interlocked.Exchange(ref started, 1) == 0 ? BackgroundLoad.Run(background, Load) : Task.CompletedTask;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the table empty; it must not reach the game.")]
    private void Load()
    {
        var timer = StepTimer.Start();
        var name = Path.GetFileName(path);
        try
        {
            using var archive = open();
            var file = CpkArchive.Lookup(archive, path, maxSize);
            if (file.Bytes is not { } bytes)
            {
                log($"{name}: {file.Status}");
                return;
            }
            if (parse(bytes) is not { } read)
            {
                log($"{name}: not the table the mod knows");
                return;
            }
            table = read;
            log($"{name}: {read} {StepTimer.Took(timer)}");
        }
        catch (Exception e)
        {
            log($"{name}: can't read the archive: {e.GetType().Name}");
        }
    }
}
