using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Metaphor.Core;

/// <summary>The capture build's diff of the game data block (#255, #1092; Debug builds only, <c>Rules.DebugOnlyTypes</c>
/// in the architecture tests): each read's aligned <c>int</c>s that changed since the read before, as
/// <c>data +0x22c58 704489>704933</c>. A word that has changed <see cref="MostChangesSaid"/> times is left out after,
/// as clocks and battle state would fill the log; a one-off write, as a found affinity or awarded EXP may be, is said.
/// Where the game keeps either is <c>[NEEDS VERIFICATION]</c> (docs/findings/battle-results-rewards-static.md); a
/// session's lines beside its F8 marks are the lead. Not thread-safe: one poll calls it.</summary>
public sealed class DataBlockChanges
{
    /// <summary>How many times a word's changes are said before it is left out.</summary>
    public const int MostChangesSaid = 8;

    /// <summary>The most words one line names; the rest are counted.</summary>
    public const int MostWordsPerLine = 64;

    private byte[]? last;
    private byte[] counts = [];

    /// <summary>The changes since the last read of <paramref name="block"/>, or null when none is said or this read is
    /// the first of its length.</summary>
    public string? Next(ReadOnlySpan<byte> block)
    {
        if (last is null || last.Length != block.Length)
        {
            last = block.ToArray();
            counts = new byte[block.Length / 4];
            return null;
        }
        var line = new StringBuilder("data");
        var named = 0;
        var more = 0;
        for (var word = 0; word < counts.Length; word++)
        {
            var at = word * 4;
            var before = BinaryPrimitives.ReadInt32LittleEndian(last.AsSpan(at));
            var after = BinaryPrimitives.ReadInt32LittleEndian(block[at..]);
            if (before == after || counts[word] >= MostChangesSaid)
            {
                continue;
            }
            counts[word]++;
            if (named < MostWordsPerLine)
            {
                line.Append(CultureInfo.InvariantCulture, $" +0x{at:x} {before}>{after}");
                named++;
            }
            else
            {
                more++;
            }
        }
        block.CopyTo(last);
        if (named == 0)
        {
            return null;
        }
        if (more > 0)
        {
            line.Append(CultureInfo.InvariantCulture, $" +{more} more");
        }
        return line.ToString();
    }
}
