using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Battle;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Menus;

/// <summary>The archetype tables once they have loaded (#160, #933), read from the player's own archive off the game's
/// thread, as the equipment tables are (<see cref="EquipmentTableSource"/>). Unknown until then, and when they couldn't
/// be read.</summary>
public sealed class ArchetypeTableSource : IArchetypeTables
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile ArchetypeTables? tables;
    private int started;

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called,
    /// telling <paramref name="log"/> what came of it: a line naming no folder.</summary>
    public ArchetypeTableSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <inheritdoc/>
    public IReadOnlyList<AffinityEntry>? Affinities(int classId) => tables?.Affinities(classId);

    /// <inheritdoc/>
    public int? NeededRank(int classId, int prerequisite) => tables?.NeededRank(classId, prerequisite);

    /// <inheritdoc/>
    public IReadOnlyList<ArchetypePrerequisite> Prerequisites(int classId) => tables?.Prerequisites(classId) ?? [];

    /// <inheritdoc/>
    public int? StudyCost(int classId) => tables?.StudyCost(classId);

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
            var affinity = CpkArchive.Lookup(archive, ArchetypeTables.AffinityPath, ArchetypeTables.MaxSize);
            var study = CpkArchive.Lookup(archive, ArchetypeTables.StudyPath, ArchetypeTables.MaxSize);
            if (affinity.Bytes is not { } affinityBytes || study.Bytes is not { } studyBytes)
            {
                log($"archetype tables: ClassAffinity.TBL {affinity.Status}, ACADEMIA.bin {study.Status}");
                return;
            }
            if (ArchetypeTables.Parse(affinityBytes, studyBytes) is not { } read)
            {
                log("archetype tables: a table isn't its layout");
                return;
            }
            tables = read;
            log($"{read.Describe()} {StepTimer.Took(timer)}");
        }
        catch (Exception e)
        {
            log($"archetype tables: can't read the archive: {e.GetType().Name}");
        }
    }
}
