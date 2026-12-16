using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Battle;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Menus;

/// <summary>The character EXP each level starts at, by character, from the game's <c>Growth_CHR.bin</c> (#1412), so
/// the Status page can say the EXP to the next level the screen shows.</summary>
/// <remarks>On game build 548ddc95 (Steam build 18330018) the file holds, from <see cref="Start"/>, one block of 99
/// <see cref="RowSize"/>-byte rows per character: the character ID (<c>u16</c>), the level (<c>u16</c>) and the
/// total EXP that level starts at (<c>u32</c> at <c>+0x4</c>), then the level's stat gains
/// (docs/raw-sources/growth-chr-template-2026-12-04.md; docs/findings/level-exp-table-growth-chr.md). The
/// protagonist's level 61 row, 365450, less the total of 349465 a level-60 save showed, is the 15985 the page drew.
/// That the game reads this table for the page is <c>[NEEDS VERIFICATION]</c>: <c>0x3c8630</c> gets the threshold from
/// <c>.text1</c>.</remarks>
public sealed class LevelExpTable
{
    /// <summary>The table's path in <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/growth/source/bin/Growth_CHR.bin";

    /// <summary>More than the file holds (73660 bytes on build 548ddc95).</summary>
    public const int MaxSize = 0x20000;

    /// <summary>Where the level rows start.</summary>
    public const int Start = 0xB9A4;

    /// <summary>A level row's size.</summary>
    public const int RowSize = 0x16;

    /// <summary>The highest level, and the rows per character.</summary>
    public const int MaxLevel = 99;

    private const int BlockSize = RowSize * MaxLevel;

    private readonly Dictionary<int, int[]> thresholds;

    private LevelExpTable(Dictionary<int, int[]> thresholds) => this.thresholds = thresholds;

    /// <summary>How many characters the table has rows for.</summary>
    public int Count => thresholds.Count;

    /// <summary>The table, or null when the bytes after <see cref="Start"/> aren't whole blocks of rows numbered 1 to
    /// 99 for one character each, with EXP that never falls.</summary>
    public static LevelExpTable? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length <= Start || (bytes.Length - Start) % BlockSize != 0)
        {
            return null;
        }
        var read = new Dictionary<int, int[]>();
        for (var block = bytes[Start..]; !block.IsEmpty; block = block[BlockSize..])
        {
            int character = BinaryPrimitives.ReadUInt16LittleEndian(block);
            var exp = new int[MaxLevel];
            for (var row = 0; row < MaxLevel; row++)
            {
                var at = block[(row * RowSize)..];
                var total = BinaryPrimitives.ReadUInt32LittleEndian(at[4..]);
                if (BinaryPrimitives.ReadUInt16LittleEndian(at) != character
                    || BinaryPrimitives.ReadUInt16LittleEndian(at[2..]) != row + 1
                    || total > int.MaxValue || (row > 0 && total < exp[row - 1]))
                {
                    return null;
                }
                exp[row] = (int)total;
            }
            read[character] = exp;
        }
        return new LevelExpTable(read);
    }

    /// <summary>The total EXP <paramref name="character"/> reaches <paramref name="level"/> at, or null when the table
    /// has no row for it.</summary>
    public int? Threshold(int character, int level) =>
        level is >= 1 and <= MaxLevel && thresholds.TryGetValue(character, out var exp) ? exp[level - 1] : null;

    /// <summary>The EXP <paramref name="member"/> still needs for their next level, as the Status page shows it: the next
    /// level's threshold less their EXP, by their unit number as the character ID (<c>0xf2eeb0</c> passes the one number
    /// to both; that it is the table's ID is <c>[NEEDS VERIFICATION]</c>, checked on the protagonist only). Null at level
    /// 99, where the page draws no gauge (<c>0xba9b50</c>, docs/findings/status-page-stats-with-equipment-static.md), and
    /// when it can't be known: no level, EXP or row, or EXP outside the level's range.</summary>
    public int? ToNext(PartyMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (member is not { Level: { } level and < MaxLevel, Exp: { } exp }
            || Threshold(member.Unit, level) is not { } from || Threshold(member.Unit, level + 1) is not { } next
            || exp < from || exp >= next)
        {
            return null;
        }
        return next - exp;
    }

    /// <summary>The table read from the game's archive, or null when the archive hasn't it or it doesn't parse.</summary>
    public static LevelExpTable? FromArchive(Stream archive) =>
        CpkArchive.ReadFile(archive, ArchivePath, MaxSize) is { } bytes ? Parse(bytes) : null;
}

/// <summary>The level table once it has loaded (#1412), read from the player's own archive off the game's thread, as
/// the equipment tables are (<see cref="EquipmentTableSource"/>). Null until then, and when it couldn't be read.</summary>
public sealed class LevelExpSource
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile LevelExpTable? table;
    private int started;

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called,
    /// telling <paramref name="log"/> what came of it: a line naming no folder.</summary>
    public LevelExpSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>The table, or null while it loads or when it couldn't be read.</summary>
    public LevelExpTable? Table => table;

    /// <summary>Starts the read on the thread pool, the first time only; returns it, or a finished task after.</summary>
    public Task Start() =>
        Interlocked.Exchange(ref started, 1) == 0 ? BackgroundLoad.Run(background, Load) : Task.CompletedTask;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves EXP to next unsaid; it must not reach the game.")]
    private void Load()
    {
        var timer = StepTimer.Start();
        try
        {
            using var archive = open();
            table = LevelExpTable.FromArchive(archive);
            log(table is { } read
                ? $"level table: {read.Count} characters {StepTimer.Took(timer)}"
                : $"level table: no readable {Path.GetFileName(LevelExpTable.ArchivePath)} in the archive");
        }
        catch (Exception e)
        {
            log($"level table: can't read the archive: {e.GetType().Name}");
        }
    }
}
