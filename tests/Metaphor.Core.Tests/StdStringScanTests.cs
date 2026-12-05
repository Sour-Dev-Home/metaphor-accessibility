using System.Buffers.Binary;
using System.Text;

namespace Metaphor.Core.Tests;

/// <summary>The #544 reward-stack probe's string finder: MSVC <c>std::string</c> headers in a block of an object whose
/// layout is unknown. Made-up objects and text only.</summary>
[Trait("Category", "Unit")]
public sealed class StdStringScanTests
{
    private const long HeapText = 0x2_0000_1000;

    // An MSVC std::string: a 16-byte buffer (or a pointer to the text), the size at +0x10, the capacity at +0x18.
    private static void Inline(byte[] block, int at, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        bytes.CopyTo(block, at);
        block[at + bytes.Length] = 0;
        BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(at + 0x10), bytes.Length);
        BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(at + 0x18), StdStringScan.SmallCapacity);
    }

    private static void OnHeap(byte[] block, int at, long pointer, int size, int capacity)
    {
        BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(at), pointer);
        BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(at + 0x10), size);
        BinaryPrimitives.WriteInt64LittleEndian(block.AsSpan(at + 0x18), capacity);
    }

    private static string? NoHeap(long address, int length) => null;

    [Fact]
    public void FindsAShortStringHeldInline()
    {
        var block = new byte[0x80];
        Inline(block, 0x28, "New: Note");

        var found = StdStringScan.Find(block, NoHeap, 8);

        Assert.Equal([(0x28, "New: Note")], found);
    }

    [Fact]
    public void ReadsALongStringThroughItsPointerForItsSize()
    {
        var block = new byte[0x40];
        const string text = "A made-up entry title";
        OnHeap(block, 0x8, HeapText, text.Length, 0x1f);
        (long, int)? asked = null;

        var found = StdStringScan.Find(block, (address, length) =>
        {
            asked = (address, length);
            return text;
        }, 8);

        Assert.Equal((HeapText, text.Length), asked);
        Assert.Equal([(0x8, text)], found);
    }

    [Theory]
    [InlineData(20, 15)] // size above capacity
    [InlineData(4, 7)] // capacity below the small-string buffer
    [InlineData(0, 15)] // empty
    [InlineData(300, 300)] // longer than a notice line
    public void SkipsHeadersNoStringHas(int size, int capacity)
    {
        var block = new byte[0x40];
        OnHeap(block, 0, HeapText, size, capacity);

        Assert.Empty(StdStringScan.Find(block, (_, length) => new string('a', length), 8));
    }

    [Fact]
    public void SkipsTextWithControlCharactersOrNoLetter()
    {
        var block = new byte[0x80];
        Inline(block, 0, "1234");
        OnHeap(block, 0x40, HeapText, 20, 31);

        Assert.Empty(StdStringScan.Find(block, (_, length) => "bad\u0001" + new string('x', length - 4), 8));
    }

    [Fact]
    public void SkipsAnInlineStringWithoutItsNul()
    {
        var block = new byte[0x40];
        Inline(block, 0, "Note");
        block[4] = (byte)'s';

        Assert.Empty(StdStringScan.Find(block, NoHeap, 8));
    }

    [Fact]
    public void SkipsABufferLargerThanANoticeLine()
    {
        var block = new byte[0x40];
        OnHeap(block, 0, HeapText, 20, 0x2000);

        Assert.Empty(StdStringScan.Find(block, (_, length) => new string('a', length), 8));
    }

    [Theory]
    [InlineData(RewardStackLayout.PartClass, 0xc40, true)]
    [InlineData(RewardStackLayout.PartClass, 0xc41, false)]
    [InlineData("AutoSavingLayout@ui@app", 0xc40, false)]
    [InlineData(null, null, false)]
    public void TheProbeStartsOnlyWhenTheStackOpens(string? layout, int? animation, bool opens) =>
        Assert.Equal(opens, RewardStackLayout.Opens(layout, animation));

    [Fact]
    public void TheStackSitsBeforeItsBackgroundPart() =>
        Assert.Equal(0x1000, RewardStackLayout.StackOf(0x1030));

    [Fact]
    public void StopsAtTheLimit()
    {
        var block = new byte[0x100];
        for (var at = 0; at + 0x20 <= block.Length; at += 0x20)
        {
            Inline(block, at, "Line");
        }

        Assert.Equal(3, StdStringScan.Find(block, NoHeap, 3).Count);
    }
}
