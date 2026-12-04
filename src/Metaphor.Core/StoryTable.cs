using System.Buffers.Binary;

namespace Metaphor.Core;

/// <summary>The game's story table, <c>COMMON/ui/story/StoryID.bin</c> (#1454): for each System &gt; Story entry, the
/// labels of its title and pages, by MD5, as a <see cref="TutorialEntry"/> since the pop-up is spoken the same way.
/// Layout on game build 548ddc95… (Steam build 18330018), read offline (docs/findings/story-list-titles-static.md):
/// <c>STORY</c>, the entry count at <c>+0x8</c>, then <c>0x60</c>-byte entries from <c>+0x10</c>, each a 32-bit field,
/// the title's label hash at <c>+0x8</c> and four <c>0x12</c>-byte page slots from <c>+0x18</c> whose first 16 bytes
/// are the page's label hash, the MD5 of an empty label when the slot is unused.</summary>
public sealed class StoryTable
{
    /// <summary>Where the game keeps the table in its archive.</summary>
    public const string ArchivePath = "COMMON/ui/story/StoryID.bin";

    /// <summary>The largest table read: the game's is 4,432 bytes.</summary>
    public const int MaxSize = 64 * 1024;

    private const int EntriesStart = 0x10;
    private const int EntrySize = 0x60;
    private const int TitleAt = 0x8;
    private const int SlotsStart = 0x18;
    private const int SlotSize = 0x12;
    private const int SlotCount = 4;
    private const int HashSize = 16;
    private static readonly byte[] EmptyLabel = Convert.FromHexString(Messages.MessageLibrary.LabelHash(""));

    private readonly IReadOnlyList<(uint Field, TutorialEntry Entry)> entries;

    private StoryTable(IReadOnlyList<(uint Field, TutorialEntry Entry)> entries) => this.entries = entries;

    /// <summary>How many entries the table has.</summary>
    public int Count => entries.Count;

    /// <summary>The table in <paramref name="bytes"/>, or null when they don't start with its magic or are shorter than
    /// its count says.</summary>
    public static StoryTable? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < EntriesStart || !bytes.StartsWith("STORY"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        if (count < 0 || count > (bytes.Length - EntriesStart) / EntrySize)
        {
            return null;
        }
        var entries = new (uint, TutorialEntry)[count];
        for (var i = 0; i < count; i++)
        {
            var entry = bytes.Slice(EntriesStart + i * EntrySize, EntrySize);
            var pages = new List<string>();
            for (var slot = 0; slot < SlotCount; slot++)
            {
                var hash = entry.Slice(SlotsStart + slot * SlotSize, HashSize);
                if (!hash.SequenceEqual(EmptyLabel) && hash.ContainsAnyExcept((byte)0))
                {
                    pages.Add(Convert.ToHexString(hash));
                }
            }
            entries[i] = (BinaryPrimitives.ReadUInt32LittleEndian(entry),
                new(Convert.ToHexString(entry.Slice(TitleAt, HashSize)), pages));
        }
        return new(entries);
    }

    /// <summary>The entry the story window's id names, or null when none does. The id is the list's choice, which is
    /// either the entry's position or its first field <c>[NEEDS VERIFICATION]</c>
    /// (docs/findings/story-popup-window-static.md); on this build the two never overlap (positions below 46, fields
    /// from <c>0x1165</c>), so a position is tried first, then a field.</summary>
    public TutorialEntry? Entry(int id)
    {
        if (id >= 0 && id < entries.Count)
        {
            return entries[id].Entry;
        }
        foreach (var (field, entry) in entries)
        {
            if (field == unchecked((uint)id))
            {
                return entry;
            }
        }
        return null;
    }

    /// <summary>The table read from the game's archive, or null when the archive hasn't it or it doesn't parse.</summary>
    public static StoryTable? FromArchive(Stream archive) =>
        CpkArchive.ReadFile(archive, ArchivePath, MaxSize) is { } bytes ? Parse(bytes) : null;
}
