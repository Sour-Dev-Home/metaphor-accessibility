using System.Buffers.Binary;
using System.Numerics;

namespace Metaphor.Core.Menus;

/// <summary>The Memorandum list's tabs (#1726). The game has five categories, 0 to 4, named by the messages
/// <c>System_Memorandum_Category_01</c> to <c>_05</c>; the list shows a tab for each category it finds an entry of, in
/// category order, and wraps. Read on game build 548ddc95… (Steam build 18330018), in
/// docs/findings/memorandum-tabs-static.md: <c>GlossaryListChoice::vf17</c> appends each shown category's number to an
/// <c>int</c> array at <c>+0x968</c> (count <c>+0x970</c>), whose elements sit inline from <c>+0x978</c> as a static
/// array's do (<c>[NEEDS VERIFICATION]</c> at run time); each category's entries are one run of the list's entry
/// numbers (<see cref="MemorandumList"/>), from <c>BookTable.bin</c>.</summary>
public static class MemorandumTabs
{
    /// <summary>How many categories the game has.</summary>
    public const int Categories = 5;

    /// <summary>The read's start in the choice: the shown tabs' count, 4 bytes, then their category numbers.</summary>
    public const int Offset = 0x970;

    /// <summary>The read's length: the count, 4 bytes, and room for every category.</summary>
    public const int Length = 8 + (4 * Categories);

    // Each category's run of entry numbers, first and last, by category, on build 548ddc95: Nature 46 to 80, Magic 0 to 45,
    // History 81 to 135, People 136 to 240, Culture 241 to 268 (docs/findings/memorandum-tabs-static.md).
    private static readonly (int First, int Last)[] Runs = [(46, 80), (0, 45), (81, 135), (136, 240), (241, 268)];

    /// <summary>The shown tabs as a mask, bit n for category n, from the bytes read at <see cref="Offset"/>; null when
    /// the count isn't 1 to 5, or a number isn't a category or comes twice.</summary>
    public static int? MaskOf(ReadOnlySpan<byte> bytes)
    {
        var count = bytes.Length < Length ? 0 : BinaryPrimitives.ReadInt32LittleEndian(bytes);
        if (count is < 1 or > Categories)
        {
            return null;
        }
        var mask = 0;
        for (var i = 0; i < count; i++)
        {
            var category = BinaryPrimitives.ReadInt32LittleEndian(bytes[(8 + (4 * i))..]);
            if (category is < 0 or >= Categories || (mask & (1 << category)) != 0)
            {
                return null;
            }
            mask |= 1 << category;
        }
        return mask;
    }

    /// <summary>The category of the list's entry number <paramref name="entry"/>, or null for a number past them.</summary>
    public static int? CategoryOf(int entry)
    {
        for (var category = 0; category < Categories; category++)
        {
            if (entry >= Runs[category].First && entry <= Runs[category].Last)
            {
                return category;
            }
        }
        return null;
    }

    /// <summary>The label of the message that names <paramref name="category"/>'s tab.</summary>
    public static string Label(int category) => $"System_Memorandum_Category_{category + 1:D2}";

    /// <summary>The tab of <paramref name="category"/>'s place among the shown tabs <paramref name="mask"/>, from 1, and
    /// how many there are; null when the mask doesn't hold it.</summary>
    public static (int Position, int Count)? PlaceOf(int category, int mask) =>
        category is >= 0 and < Categories && (mask & (1 << category)) != 0
            ? (BitOperations.PopCount((uint)(mask & ((1 << category) - 1))) + 1, BitOperations.PopCount((uint)mask))
            : null;
}
