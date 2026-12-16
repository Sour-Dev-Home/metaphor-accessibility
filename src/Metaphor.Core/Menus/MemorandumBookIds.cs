using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Menus;

/// <summary>Which title each Memorandum entry number names (#1087), from the game's <c>BookIDTable.bin</c>: entry n's
/// row holds the MD5 of its title's label in <c>Memorandum_Title.msg</c>. The number isn't the title's position: on
/// 2026-12-05 the position read the wrong title on every row heard.</summary>
/// <remarks>On game build 548ddc95 (Steam build 18330018) the file is the magic <c>BOOKIDTABLEC</c>, a 32-bit row count
/// at <c>+0x10</c> (269), then from <c>+0x18</c> one <see cref="RowSize"/>-byte row per entry: its number
/// (<c>u16</c>) and 16 bytes that are the MD5 of a title's UTF-8 label, all 269 matching one
/// (docs/findings/memorandum-book-id-table-label-hashes.md).</remarks>
public sealed class MemorandumBookIds
{
    /// <summary>The table's path in <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/ui/Memorandum/BookIDTable.bin";

    /// <summary>More than the file holds (4866 bytes on build 548ddc95).</summary>
    public const int MaxSize = 0x4000;

    /// <summary>Where the rows start.</summary>
    public const int Start = 0x18;

    /// <summary>A row's size: the entry number and the label's hash.</summary>
    public const int RowSize = 18;

    private static ReadOnlySpan<byte> Magic => "BOOKIDTABLEC"u8;

    private readonly byte[][] hashes;

    private MemorandumBookIds(byte[][] hashes) => this.hashes = hashes;

    /// <summary>How many entries the table names.</summary>
    public int Count => hashes.Length;

    /// <summary>The table, or null when the bytes don't start with its magic, aren't its count of rows, or a row's number
    /// isn't its place.</summary>
    public static MemorandumBookIds? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Start || !bytes.StartsWith(Magic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[0x10..]);
        if (count > (MaxSize - Start) / RowSize || bytes.Length != Start + ((int)count * RowSize))
        {
            return null;
        }
        var read = new byte[count][];
        for (var entry = 0; entry < read.Length; entry++)
        {
            var row = bytes.Slice(Start + (entry * RowSize), RowSize);
            if (BinaryPrimitives.ReadUInt16LittleEndian(row) != entry)
            {
                return null;
            }
            read[entry] = row[2..].ToArray();
        }
        return new MemorandumBookIds(read);
    }

    /// <summary>Whether <paramref name="entry"/>'s row is the hash of <paramref name="label"/>; false for an entry the
    /// table hasn't.</summary>
    [SuppressMessage("Security", "CA5351", Justification = "Matches the game's own label hashes; no security use.")]
    public bool Names(int entry, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (entry < 0 || entry >= hashes.Length)
        {
            return false;
        }
        return MD5.HashData(Encoding.UTF8.GetBytes(label)).AsSpan().SequenceEqual(hashes[entry]);
    }

    /// <summary>The table read from the game's archive, or null when the archive hasn't it or it doesn't parse.</summary>
    public static MemorandumBookIds? FromArchive(Stream archive) =>
        CpkArchive.ReadFile(archive, ArchivePath, MaxSize) is { } bytes ? Parse(bytes) : null;
}

/// <summary>The Memorandum's entry table once it has loaded (#1087), read from the player's own archive off the game's
/// thread, as the level table is (<see cref="LevelExpSource"/>). Null until then, and when it couldn't be read.</summary>
public sealed class MemorandumBookIdSource
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile MemorandumBookIds? table;
    private int started;

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called,
    /// telling <paramref name="log"/> what came of it: a line naming no folder.</summary>
    public MemorandumBookIdSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>The table, or null while it loads or when it couldn't be read.</summary>
    public MemorandumBookIds? Table => table;

    /// <summary>Starts the read on the thread pool, the first time only; returns it, or a finished task after.</summary>
    public Task Start() =>
        Interlocked.Exchange(ref started, 1) == 0 ? BackgroundLoad.Run(background, Load) : Task.CompletedTask;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the titles unsaid; it must not reach the game.")]
    private void Load()
    {
        var timer = StepTimer.Start();
        try
        {
            using var archive = open();
            table = MemorandumBookIds.FromArchive(archive);
            log(table is { } read
                ? $"memorandum table: {read.Count} entries {StepTimer.Took(timer)}"
                : $"memorandum table: no readable {Path.GetFileName(MemorandumBookIds.ArchivePath)} in the archive");
        }
        catch (Exception e)
        {
            log($"memorandum table: can't read the archive: {e.GetType().Name}");
        }
    }
}
