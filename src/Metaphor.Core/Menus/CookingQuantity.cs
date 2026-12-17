using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Menus;

/// <summary>Where the cooking quantity step keeps its dish and counts (#2124): <c>CookingNumberSelectChoice</c>. Our
/// reading of game build 548ddc95… (Steam build 18330018) in Ghidra 12.2, 2026-12-16
/// (docs/findings/fourteen-unnamed-screens-static.md); <c>[NEEDS VERIFICATION]</c> live, so the speech is a testing
/// setting.</summary>
public static class CookingQuantity
{
    /// <summary>The step, by its run-time type name.</summary>
    public const string ScreenClass = "CookingNumberSelectChoice@ope@ui@app";

    /// <summary>The dish (<c>int</c>).</summary>
    public const int DishOffset = 0x3e0;

    /// <summary>The count shown (<c>int</c>), 1 as the step opens.</summary>
    public const int CountOffset = 0x3e4;

    /// <summary>The most that can be made (<c>int</c>).</summary>
    public const int MostOffset = 0x404;

    /// <summary>The highest count taken as real: the game holds no more than 99 of an item,
    /// <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int Highest = 99;

    /// <summary>The dish, the same on every row the step could have, once the most that can be made reads as a
    /// count.</summary>
    public static RowIntRead Dish { get; } =
        new(MostOffset, (row, most) => most is >= 1 and <= Highest && row >= 0 && row < most ? DishOffset : null);
}

/// <summary>Hears the cooking quantity step after each press (#2124), from the hook layer.</summary>
public interface ICookingQuantityObserver
{
    /// <summary>The step now shows <paramref name="count"/> of <paramref name="dish"/>, up to <paramref name="most"/>,
    /// each -1 when unreadable; heard on a game thread.</summary>
    void Stepped(int dish, int count, int most);
}

/// <summary>A dish and what one of it uses: its recipe's item ID, its own, and the ingredients.</summary>
public sealed record Dish(int Recipe, int Item, IReadOnlyList<NeededItem> Uses);

/// <summary>The game's dishes, <c>Cooking.bin</c> (#2124). On build 548ddc95… it is the 8-byte name <c>COOKINGC</c>,
/// 8 zero bytes, a record count, then from <c>+0x18</c> that many 34-byte records: the recipe's item (<c>u16</c>), 16
/// bytes not read, a <c>u16</c>, the dish's item (<c>u16</c>), then three ingredients, each an item and a count
/// (<c>u16</c>s) (docs/findings/fourteen-unnamed-screens-static.md).</summary>
public sealed class DishTable
{
    /// <summary>The table's path in <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/game/cooking/Cooking.bin";

    /// <summary>More than the file holds (738 bytes on build 548ddc95).</summary>
    public const int MaxSize = 0x4000;

    private const int CountAt = 0x10;
    private const int Start = 0x18;
    private const int RecordSize = 34;
    private const int DishAt = 20;
    private const int UsesAt = 22;
    private const int MostUses = 3;

    private readonly List<Dish> dishes;

    private DishTable(List<Dish> dishes) => this.dishes = dishes;

    /// <summary>The table, or null when the bytes aren't its name, count and that many records.</summary>
    public static DishTable? Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length <= Start || !bytes.AsSpan().StartsWith("COOKINGC"u8)
            || (bytes.Length - Start) % RecordSize != 0
            || BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(CountAt)) != (bytes.Length - Start) / RecordSize)
        {
            return null;
        }
        var read = new List<Dish>();
        for (var at = Start; at < bytes.Length; at += RecordSize)
        {
            int Value(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(at + offset));
            var uses = Enumerable.Range(0, MostUses)
                .Select(use => new NeededItem(Value(UsesAt + use * 4), Value(UsesAt + use * 4 + 2)))
                .Where(use => use is { Item: not 0, Count: > 0 }).ToList();
            read.Add(new Dish(Value(0), Value(DishAt), uses));
        }
        return new DishTable(read);
    }

    /// <summary>The dish whose own or recipe's item is <paramref name="id"/>, or null: which of the two the quantity
    /// step keeps is <c>[NEEDS VERIFICATION]</c>, and no ID is both.</summary>
    public Dish? Of(int id) => id == 0 ? null : dishes.FirstOrDefault(dish => dish.Item == id || dish.Recipe == id);

    /// <summary>What was read, for the log.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{dishes.Count} dishes");
}
