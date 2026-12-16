using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Menus;

/// <summary>Each quest's money reward, by quest number, from the game's <c>QuestID.bin</c>, so the bounty counter can say
/// a bounty's reward as data rather than drawn text.</summary>
/// <remarks>On game build 548ddc95 (Steam build 18330018) the file starts with <c>QUEST</c>, its record count at
/// <c>+0x8</c>, then one <see cref="RecordSize"/>-byte record per quest from <see cref="Start"/>, the quest's own number
/// at <c>+0x1a</c> and the reward at <see cref="RewardOffset"/> (docs/findings/bounty-counter-rows-and-tables-static.md;
/// the field's name, <c>QuestBountyReward</c>, is from
/// docs/raw-sources/metaphor-010-templates-shop-follower-quest-2026-11-19.md). That the counter draws this value is
/// <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
public sealed class QuestRewardTable
{
    /// <summary>The table's path in <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/init/data/QuestID.bin";

    /// <summary>More than the file holds (30256 bytes on build 548ddc95).</summary>
    public const int MaxSize = 0x10000;

    /// <summary>Where the records start.</summary>
    public const int Start = 0x10;

    /// <summary>A record's size.</summary>
    public const int RecordSize = 0xE0;

    /// <summary>The record's own quest number, a <c>u16</c>.</summary>
    public const int NumberOffset = 0x1a;

    /// <summary>The reward, a <c>u32</c>.</summary>
    public const int RewardOffset = 0x20;

    private static readonly byte[] Magic = "QUEST"u8.ToArray();

    private readonly int[] rewards;

    private QuestRewardTable(int[] rewards) => this.rewards = rewards;

    /// <summary>How many quests the table holds.</summary>
    public int Count => rewards.Length;

    /// <summary>The table, or null when the bytes don't start with <c>QUEST</c>, aren't its count of whole records, or a
    /// record that pays a reward carries another quest's number.</summary>
    public static QuestRewardTable? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Start || !bytes.StartsWith(Magic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
        if (count > (uint)((bytes.Length - Start) / RecordSize) || bytes.Length != Start + ((int)count * RecordSize))
        {
            return null;
        }
        var read = new int[count];
        for (var quest = 0; quest < read.Length; quest++)
        {
            var record = bytes.Slice(Start + (quest * RecordSize), RecordSize);
            var number = BinaryPrimitives.ReadUInt16LittleEndian(record[NumberOffset..]);
            var reward = BinaryPrimitives.ReadUInt32LittleEndian(record[RewardOffset..]);
            // Quest 0's record pays 0xffffffff, and three records that pay nothing carry another quest's number; a record
            // that pays must carry its own.
            if (reward is 0 or > int.MaxValue)
            {
                continue;
            }
            if (number != quest)
            {
                return null;
            }
            read[quest] = (int)reward;
        }
        return new QuestRewardTable(read);
    }

    /// <summary>Quest <paramref name="quest"/>'s reward, or null when the table has no such quest or it pays none.
    /// </summary>
    public int? Reward(int quest) => quest >= 0 && quest < rewards.Length && rewards[quest] > 0 ? rewards[quest] : null;

    /// <summary>The table read from the game's archive, or null when the archive hasn't it or it doesn't parse.</summary>
    public static QuestRewardTable? FromArchive(Stream archive) =>
        CpkArchive.ReadFile(archive, ArchivePath, MaxSize) is { } bytes ? Parse(bytes) : null;
}

/// <summary>The quest reward table once it has loaded, read from the player's own archive off the game's thread, as the
/// level table is (<see cref="LevelExpSource"/>). Null until then, and when it couldn't be read.</summary>
public sealed class QuestRewardSource
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile QuestRewardTable? table;
    private int started;

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called,
    /// telling <paramref name="log"/> what came of it: a line naming no folder.</summary>
    public QuestRewardSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>The table, or null while it loads or when it couldn't be read.</summary>
    public QuestRewardTable? Table => table;

    /// <summary>Starts the read on the thread pool, the first time only; returns it, or a finished task after.</summary>
    public Task Start() =>
        Interlocked.Exchange(ref started, 1) == 0 ? BackgroundLoad.Run(background, Load) : Task.CompletedTask;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves rewards unsaid; it must not reach the game.")]
    private void Load()
    {
        var timer = StepTimer.Start();
        try
        {
            using var archive = open();
            table = QuestRewardTable.FromArchive(archive);
            log(table is { } read
                ? $"quest rewards: {read.Count} quests {StepTimer.Took(timer)}"
                : $"quest rewards: no readable {Path.GetFileName(QuestRewardTable.ArchivePath)} in the archive");
        }
        catch (Exception e)
        {
            log($"quest rewards: can't read the archive: {e.GetType().Name}");
        }
    }
}
