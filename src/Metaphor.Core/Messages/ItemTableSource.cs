using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Messages;

/// <summary>The item tables once they have loaded (#83, #108), read from the player's own archive off the game's
/// thread, as the equipment tables are (<see cref="EquipmentTableSource"/>). No label until then, nor when they
/// couldn't be read.</summary>
public sealed class ItemTableSource
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile ItemTables? tables;
    private int started;

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called,
    /// telling <paramref name="log"/> what came of it: a line naming no folder.</summary>
    public ItemTableSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>Item <paramref name="id"/>'s name label hash, or null while the tables load or when there's none.
    /// </summary>
    public string? LabelHashOf(int id) => tables?.LabelHashOf(id);

    /// <summary>Starts the read on the thread pool, the first time only; returns it, or a finished task after.</summary>
    public Task Start() =>
        Interlocked.Exchange(ref started, 1) == 0 ? BackgroundLoad.Run(background, Load) : Task.CompletedTask;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the tables empty; it must not reach the game.")]
    private void Load()
    {
        var timer = StepTimer.Start();
        try
        {
            using var archive = open();
            var files = ItemTables.Paths.Select(path => CpkArchive.Lookup(archive, path, EquipmentTables.MaxSize)).ToList();
            if (files is not [{ Bytes: { } weapons }, { Bytes: { } armour }, { Bytes: { } gear }, { Bytes: { } accessories },
                { Bytes: { } consumables }, { Bytes: { } events }])
            {
                log("item tables: " + string.Join(", ", ItemTables.Paths.Select(
                    (path, at) => $"{Path.GetFileName(path)} {files[at].Status}")));
                return;
            }
            if (EquipmentTables.Parse(weapons, armour, gear, accessories) is not { } equipment
                || ItemTables.Parse(equipment, consumables, events) is not { } read)
            {
                log("item tables: a table isn't its count of whole records");
                return;
            }
            tables = read;
            log($"{read.Describe()} {StepTimer.Took(timer)}");
        }
        catch (Exception e)
        {
            log($"item tables: can't read the archive: {e.GetType().Name}");
        }
    }
}
