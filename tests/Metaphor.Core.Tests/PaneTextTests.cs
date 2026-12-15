using System.Buffers.Binary;
using System.Text;

namespace Metaphor.Core.Tests;

/// <summary>A UI text pane's text (#1975), in the layout of docs/findings/ui-text-pane-text-static.md: the element's
/// string object is at +0xf0 and starts with a vector of UTF-32LE units. The memory and the texts are made up.</summary>
[Trait("Category", "Unit")]
public sealed class PaneTextTests
{
    private const long ModuleBase = 0x140000000;
    private const long Element = 0x50000;
    private const long StringData = 0x60000;
    private const long Units = 0x70000;

    private readonly Dictionary<long, byte[]> memory = [];

    private string? Read() => PaneText.Read(Element, ModuleBase, (address, length) =>
        memory.TryGetValue(address, out var bytes) && bytes.Length >= length ? bytes[..length] : null);

    private void Put(byte[] units, long vtable = ModuleBase + 0x23622b8)
    {
        var element = new byte[0x118];
        BinaryPrimitives.WriteInt64LittleEndian(element, vtable);
        // The glyph records, where the old probe looked: they start with a pointer whose low bytes read as text.
        BinaryPrimitives.WriteInt64LittleEndian(element.AsSpan(0x98), 0x8000);
        BinaryPrimitives.WriteInt64LittleEndian(element.AsSpan(0xf0), StringData);
        memory[Element] = element;
        memory[0x8000] = [0xE0, 0x74, 0xC1, 0x6A, 0x41, 0, 0, 0];
        var text = new byte[0x80];
        BinaryPrimitives.WriteInt64LittleEndian(text, Units);
        BinaryPrimitives.WriteInt64LittleEndian(text.AsSpan(8), Units + units.Length);
        memory[StringData] = text;
        memory[Units] = units;
    }

    [Fact]
    public void TheTextIsTheElementsStringNotItsGlyphRecords()
    {
        Put(Encoding.UTF32.GetBytes("6,900 MAG"));

        Assert.Equal("6,900 MAG", Read());
    }

    // The game keeps line breaks as units of their own, and the diff takes a pane's text line by line.
    [Fact]
    public void LineBreaksAreKeptAndOtherSpacesAreOne()
    {
        Put(Encoding.UTF32.GetBytes("\nBrawler \t rank\u00A020 \r\n \n Café\u3000𝄞 \n"));

        Assert.Equal("Brawler rank 20\nCafé 𝄞", Read());
    }

    // The game's glyph loop passes over a zero and goes on, unlike a C string.
    [Fact]
    public void AZeroUnitIsPassedOver()
    {
        Put(Encoding.UTF32.GetBytes("Two\0 parts\0"));

        Assert.Equal("Two parts", Read());
    }

    [Fact]
    public void IconsAndInvalidUnitsAreLeftOut()
    {
        Put([.. Encoding.UTF32.GetBytes("Press \uE000"), 0, 0, 0x11, 0, 0, 0xD8, 0, 0, .. Encoding.UTF32.GetBytes("now")]);

        Assert.Equal("Press now", Read());
    }

    [Fact]
    public void AnElementOfAnotherClassHasNoText()
    {
        Put(Encoding.UTF32.GetBytes("6900"), vtable: ModuleBase + 0x23622c0);

        Assert.Null(Read());
    }

    [Theory]
    [InlineData(Element)]
    [InlineData(StringData)]
    [InlineData(Units)]
    public void UnreadableMemoryIsNoText(long gone)
    {
        Put(Encoding.UTF32.GetBytes("6900"));
        memory.Remove(gone);

        Assert.Null(Read());
    }

    [Fact]
    public void AnEmptyStringIsNoText()
    {
        Put([]);

        Assert.Null(Read());
    }

    [Fact]
    public void NoElementIsNoTextAndReadsNothing() =>
        Assert.Null(PaneText.Read(0, ModuleBase, (_, _) => throw new InvalidOperationException("read")));
}
