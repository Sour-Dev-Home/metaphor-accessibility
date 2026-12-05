using System.Buffers.Binary;
using System.Text;

namespace Metaphor.Core;

/// <summary>Finds MSVC <c>std::string</c> objects in a block copied from an object whose layout is unknown (#544): a
/// 16-byte buffer that holds the text up to <see cref="SmallCapacity"/> bytes and otherwise points at it, the size at
/// <c>+0x10</c> and the capacity at <c>+0x18</c>. The game builds strings with a pointer, a size and a capacity
/// (size <c>0x24</c>, capacity <c>0x2f</c> in <c>app::dat::Memorandom::vf0</c>, <c>0x3c3a00</c>, game build
/// 548ddc95…, Steam build 18330018, Ghidra 12.2; docs/findings/new-entry-notice-vf5-probe-silent.md); that its fields
/// sit at these offsets is <c>[NEEDS VERIFICATION]</c>. A guess to find
/// a layout with, for a local development log only; the text is the game's and is never committed.</summary>
public static class StdStringScan
{
    /// <summary>The most bytes an MSVC string holds in its own buffer.</summary>
    public const int SmallCapacity = 15;

    /// <summary>The longest text taken; a notice line is far shorter.</summary>
    public const int MaxLength = 256;

    private const int HeaderLength = 0x20;
    private const int SizeOffset = 0x10;
    private const int CapacityOffset = 0x18;

    // Larger capacities belong to buffers, not notice lines.
    private const long MaxCapacity = 0x1000;

    /// <summary>Up to <paramref name="limit"/> strings in <paramref name="block"/>, each with its offset, checking each
    /// 8-byte-aligned offset. <paramref name="readUtf8"/> reads <c>length</c> bytes at an address as UTF-8 (null when
    /// unreadable). Text with a control character or no letter is skipped.</summary>
    public static IReadOnlyList<(int Offset, string Text)> Find(
        ReadOnlySpan<byte> block, Func<long, int, string?> readUtf8, int limit)
    {
        ArgumentNullException.ThrowIfNull(readUtf8);
        var found = new List<(int, string)>();
        var at = 0;
        while (at + HeaderLength <= block.Length && found.Count < limit)
        {
            if (Read(block, at, readUtf8) is { } text)
            {
                found.Add((at, text));
                at += HeaderLength;
            }
            else
            {
                at += sizeof(long);
            }
        }
        return found;
    }

    private static string? Read(ReadOnlySpan<byte> block, int at, Func<long, int, string?> readUtf8)
    {
        var size = BinaryPrimitives.ReadInt64LittleEndian(block[(at + SizeOffset)..]);
        var capacity = BinaryPrimitives.ReadInt64LittleEndian(block[(at + CapacityOffset)..]);
        if (size is <= 0 or > MaxLength || capacity < SmallCapacity || capacity > MaxCapacity || size > capacity)
        {
            return null;
        }
        string? text;
        if (capacity == SmallCapacity)
        {
            // An inline string keeps its terminating NUL inside the buffer.
            if (block[at + (int)size] != 0)
            {
                return null;
            }
            text = Encoding.UTF8.GetString(block.Slice(at, (int)size));
        }
        else
        {
            text = readUtf8(BinaryPrimitives.ReadInt64LittleEndian(block[at..]), (int)size);
        }
        return text is not null && !text.Any(char.IsControl) && text.Any(char.IsLetter) ? text : null;
    }
}
