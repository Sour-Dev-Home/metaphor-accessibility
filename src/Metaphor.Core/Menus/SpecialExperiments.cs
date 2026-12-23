using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Menus;

/// <summary>Where the Akademeia's Special Experiments screens, which make masks and vessels, keep their rows (#2124).
/// Our reading of game build 548ddc95… (Steam build 18330018) with Iced 1.21.0, 2026-12-21
/// (docs/findings/special-experiments-rows-and-recipes-static.md). The screens open in later chapters and no session has
/// logged them, so every offset here is <c>[NEEDS VERIFICATION]</c> live; the speech is a testing setting and says the
/// position alone when a value doesn't fit.</summary>
public static class SpecialExperiments
{
    /// <summary>The top menu, by its run-time type name.</summary>
    public const string TopClass = "AcademiaShopTopChoice@ope@ui@app";

    /// <summary>The mask recipes' list.</summary>
    public const string MaskClass = "AcademiaShopChoicePersona@ope@ui@app";

    /// <summary>The vessel recipes' list.</summary>
    public const string VesselClass = "AcademiaShopChoiceSummon@ope@ui@app";

    /// <summary>The confirm after the mask list.</summary>
    public const string MaskConfirmClass = "AcademiaShopConfirmChoicePersona@ope@ui@app";

    /// <summary>The confirm after the vessel list.</summary>
    public const string VesselConfirmClass = "AcademiaShopConfirmChoiceSummon@ope@ui@app";

    /// <summary>How many of a mask to make.</summary>
    public const string CountClass = "AcademiaPurchaseNumSelectChoicePersona@ope@ui@app";

    /// <summary>The count step's recipe number (<c>int</c>).</summary>
    public const int CountRecipeOffset = 0x3e0;

    /// <summary>The count step's shown count (<c>int</c>), 1 as it opens.</summary>
    public const int CountOffset = 0x3e4;

    /// <summary>The most that can be made (<c>int</c>).</summary>
    public const int MostOffset = 0x3e8;

    /// <summary>The highest count taken as real: <c>0xe5c090</c> starts the most from 99.</summary>
    public const int Highest = 99;

    /// <summary>The count step's recipe number, once the most that can be made reads as a count.</summary>
    public static RowIntRead CountRecipe { get; } =
        new(MostOffset, (row, most) => most is >= 1 and <= Highest && row >= 0 && row < most ? CountRecipeOffset : null);

    /// <summary>The top menu's entry of the masks.</summary>
    public const int MaskEntry = 0;

    /// <summary>The top menu's entry of the vessels, added once their flags are set (<c>0xf35f50</c>).</summary>
    public const int VesselEntry = 1;

    /// <summary>The top menu's row's entry: a <c>StaticArray</c> of 2 <c>int</c>s at <c>+0x3e0</c>, count
    /// <c>+0x3e8</c>.</summary>
    public static RowIntRead TopEntry { get; } =
        new ChoiceIdRows(TopClass, 0x3e8, 0x3f0, 2).RowRead;

    // A list's recipe numbers: at +0x3e8, count +0x3f0, room for 52 before the rows' records at +0x4c8.
    private const int MaxRows = 52;

    /// <summary>A list's row's recipe number (<see cref="ExperimentTable.Of"/>).</summary>
    public static RowIntRead Recipe { get; } = new ChoiceIdRows(MaskClass, 0x3f0, 0x3f8, MaxRows).RowRead;

    // The rows' 16-byte records: count +0x4d0, from +0x4d8, the flag byte at +8 in each.
    private const int RecordCountOffset = 0x4d0;
    private const int RecordsOffset = 0x4d8;
    private const int RecordSize = 0x10;
    private const int CanMakeAt = 8;

    /// <summary>A list's row's flag: its low byte is 1 when the recipe can be made now, 0 when it can't.</summary>
    public static RowIntRead CanMake { get; } = new(RecordCountOffset, (row, count) =>
        count is { } rows && rows > 0 && rows <= MaxRows && row >= 0 && row < rows
            ? RecordsOffset + row * RecordSize + CanMakeAt : null);
}

/// <summary>Hears Special Experiments' how many to make after each press (#2124), from the hook layer.</summary>
public interface IExperimentCountObserver
{
    /// <summary>The step now shows <paramref name="count"/> of recipe <paramref name="recipe"/>, up to
    /// <paramref name="most"/>, each -1 when unreadable; heard on a game thread.</summary>
    void Stepped(int recipe, int count, int most);
}

/// <summary>A recipe of Special Experiments: the item it makes and the items used.</summary>
public sealed record Experiment(int Item, IReadOnlyList<NeededItem> Needs);

/// <summary>The game's recipes for masks and vessels, <c>Experiment.bin</c> (#2124). On build 548ddc95… it is the name
/// <c>EXPLST</c> in 8 bytes, a record count, then from <c>+0x10</c> that many 20-byte records of <c>u16</c>s: a story
/// flag, the kind, the item made, up to three needed items each with its count, and <c>0xffff</c>
/// (docs/findings/special-experiments-rows-and-recipes-static.md).</summary>
public sealed class ExperimentTable
{
    /// <summary>The table's path in <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/growth/source/bin/Experiment.bin";

    /// <summary>More than the file holds (1216 bytes on build 548ddc95).</summary>
    public const int MaxSize = 0x4000;

    private const int Start = 0x10;
    private const int RecordSize = 20;
    private const int MostNeeds = 3;
    private const int NoItem = 0xffff;

    private readonly IReadOnlyList<Experiment?> recipes;

    private ExperimentTable(IReadOnlyList<Experiment?> recipes) => this.recipes = recipes;

    /// <summary>The table, or null when the bytes aren't its name, count and that many records.</summary>
    public static ExperimentTable? Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length <= Start || !bytes.AsSpan().StartsWith("EXPLST\0\0"u8)
            || (bytes.Length - Start) % RecordSize != 0
            || BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8)) != (bytes.Length - Start) / RecordSize)
        {
            return null;
        }
        var read = new List<Experiment?>();
        for (var at = Start; at < bytes.Length; at += RecordSize)
        {
            int Value(int index) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(at + index * 2));
            var needs = Enumerable.Range(0, MostNeeds)
                .Select(need => new NeededItem(Value(3 + need * 2), Value(4 + need * 2)))
                .Where(need => need.Item is not (0 or NoItem) && need.Count > 0).ToList();
            // The table's unused records make no item.
            read.Add(Value(2) == 0 ? null : new Experiment(Value(2), needs));
        }
        return new ExperimentTable(read);
    }

    /// <summary>The recipe numbered <paramref name="number"/> (its record's place), or null.</summary>
    public Experiment? Of(int number) => number >= 0 && number < recipes.Count ? recipes[number] : null;

    /// <summary>What was read, for the log.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{recipes.Count(recipe => recipe is not null)} recipes");
}
