using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Metaphor.Core;

/// <summary>The 4-byte words that changed between two snapshots of one object, for dev-mode probes that look for the
/// field following a game event (the target cursor, #253).</summary>
public static class WordDiff
{
    /// <summary>"+0x4:2>7 +0xc:-1>0": each changed little-endian word as offset, old and new value, in offset order,
    /// the first <paramref name="cap"/> only and then "(+n more)"; empty when none changed. Only the whole words both
    /// snapshots hold are compared.</summary>
    public static string Describe(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after, int cap)
    {
        var words = Math.Min(before.Length, after.Length) / sizeof(int);
        var text = new StringBuilder();
        var shown = 0;
        var more = 0;
        for (var i = 0; i < words; i++)
        {
            var old = BinaryPrimitives.ReadInt32LittleEndian(before[(i * sizeof(int))..]);
            var now = BinaryPrimitives.ReadInt32LittleEndian(after[(i * sizeof(int))..]);
            if (old == now)
            {
                continue;
            }
            if (shown == cap)
            {
                more++;
                continue;
            }
            if (shown > 0)
            {
                text.Append(' ');
            }
            text.Append(CultureInfo.InvariantCulture, $"+0x{i * sizeof(int):x}:{old}>{now}");
            shown++;
        }
        if (more > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $" (+{more} more)");
        }
        return text.ToString();
    }
}
