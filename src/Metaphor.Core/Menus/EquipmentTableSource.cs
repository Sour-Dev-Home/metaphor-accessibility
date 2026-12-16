using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Menus;

/// <summary>The equipment tables once they have loaded (#923, #932), read from the player's own archive off the game's
/// thread, as the skill costs are (<see cref="Battle.SkillCostSource"/>). Null until then, and when they couldn't be
/// read.</summary>
public sealed class EquipmentTableSource : IEquipmentItems
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile EquipmentTables? tables;
    private int started;

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called,
    /// telling <paramref name="log"/> what came of it: a line naming no folder.</summary>
    public EquipmentTableSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>The tables, or null while they load or when they couldn't be read.</summary>
    public EquipmentTables? Tables => tables;

    /// <inheritdoc/>
    public EquipmentItem? ById(int id) => tables?.ById(id);

    /// <inheritdoc/>
    public EquipmentItem? ByName(string labelHash) => tables?.ByName(labelHash);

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
            var files = EquipmentTables.Paths.Select(path => CpkArchive.Lookup(archive, path, EquipmentTables.MaxSize)).ToList();
            if (files is not [{ Bytes: { } weapons }, { Bytes: { } armour }, { Bytes: { } gear }, { Bytes: { } accessories }])
            {
                log("equipment tables: " + string.Join(", ", EquipmentTables.Paths.Select(
                    (path, at) => $"{Path.GetFileName(path)} {files[at].Status}")));
                return;
            }
            if (EquipmentTables.Parse(weapons, armour, gear, accessories) is not { } read)
            {
                log("equipment tables: a table isn't its count of whole records");
                return;
            }
            tables = read;
            log($"{read.Describe()} {StepTimer.Took(timer)}");
        }
        catch (Exception e)
        {
            log($"equipment tables: can't read the archive: {e.GetType().Name}");
        }
    }
}
