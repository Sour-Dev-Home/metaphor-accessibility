using System.Buffers.Binary;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The chapter 1 screens no session has opened yet (#2124): skill inheritance, the Purify list, the appraisal
/// results and the cooking quantity step. Hook events in, announcements out; made-up names and tables only.</summary>
[Trait("Category", "Unit")]
public sealed class UnseenScreensTests
{
    private const string CharacterClass = "AcademiaCustomSkillCharaSel@ope@ui@app";
    private const string SlotClass = "AcademiaSelectCustomSlot@ope@ui@app";
    private const string SkillClass = "AcademiaCustomSkillChoice@ope@ui@app";
    private const string PurifyClass = "ItemShopDispelChoice@ope@ui@app";
    private const string ResultClass = "ShopItemShopResultAppr@ope@ui@app";
    private const string CookingClass = "CookingNumberSelectChoice@ope@ui@app";

    private static readonly Dictionary<int, string> Items = new()
    {
        [0x49] = "Dull Blade",
        [0x4a] = "Bright Blade",
        [0x4076] = "Incense",
        [0x410a] = "Stew",
        [0x40dd] = "Flour",
        [0x40c9] = "Egg",
    };

    private static readonly Dictionary<int, string> SkillNames = new()
    {
        [10] = "Spark",
        [11] = "Gust",
    };

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly CookingQuantityFocus cooking;
    private int mag = 5000;
    private PurifyTable? purify = PurifyTable.Parse(PurifyFile([0x49, 1600, 0x4076, 2, 0, 0, 0, 0, 0x4a]));

    public UnseenScreensTests()
    {
        var screens = new MenuScreens(KnownScreens.All, _ => true);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new SkillInheritFocus(announcer)
        {
            ProtagonistName = () => "Will",
            MemberName = id => id == 2 ? "Strohl" : null,
            SkillName = id => SkillNames.GetValueOrDefault(id),
            Costs = () => SkillInheritCosts.Parse(CostFile((0, 0), (10, 500), (11, 2400))),
            Mag = () => mag,
        });
        screens.Observe(new ShopPurifyFocus(announcer) { ItemName = Name, Table = () => purify });
        screens.Observe(new ShopResultsFocus(announcer) { ItemName = Name });
        cooking = new CookingQuantityFocus(announcer)
        {
            ItemName = Name,
            Dishes = () => DishTable.Parse(DishFile([0x5064, 0x410a, 0x40dd, 2, 0x40c9, 1, 0, 0])),
        };
        screens.Observe(cooking);
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private static string? Name(int id) => Items.GetValueOrDefault(id);

    private void Cursor(
        string screenClass, int index, int count, int? rowId = null, int? item = null, int? shown = null) =>
        cursors.Handled(new CursorInput(0xa0 + screenClass.Length, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index,
            Row: 0, Flags: 0x47, screenClass, Count: count, RowId: rowId, RowItemId: item, Shown: shown));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    internal static byte[] CostFile(params (int Skill, int Cost)[] records)
    {
        var bytes = new byte[16 + records.Length * 8];
        "KEISYO"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), records.Length);
        for (var at = 0; at < records.Length; at++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16 + at * 8), records[at].Skill);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20 + at * 8), records[at].Cost);
        }
        return bytes;
    }

    internal static byte[] PurifyFile(params int[][] records)
    {
        var size = 2 + records.Length * 18;
        var bytes = new byte[size * 2 + size - 2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)size);
        var values = records.SelectMany(record => record).ToList();
        for (var at = 0; at < values.Count; at++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(size * 2 + at * 2), (ushort)values[at]);
        }
        return bytes;
    }

    // Each record: the recipe, the dish, then three ingredients with their counts.
    internal static byte[] DishFile(params int[][] records)
    {
        var bytes = new byte[24 + records.Length * 34];
        "COOKINGC"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), records.Length);
        for (var at = 0; at < records.Length; at++)
        {
            var record = bytes.AsSpan(24 + at * 34);
            BinaryPrimitives.WriteUInt16LittleEndian(record, (ushort)records[at][0]);
            for (var value = 1; value < records[at].Length; value++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(record[(18 + value * 2)..], (ushort)records[at][value]);
            }
        }
        return bytes;
    }

    [Fact]
    public void WhoInheritsIsSaidByName()
    {
        Cursor(CharacterClass, 0, 3, rowId: 1);
        Cursor(CharacterClass, 1, 3, rowId: 2);
        Cursor(CharacterClass, 2, 3, rowId: 70000);

        Assert.Equal(["Inherit skills, Will, 1 of 3", "Strohl, 2 of 3", "3 of 3"], Said());
    }

    [Fact]
    public void ASlotIsSaidByItsPlaceAmongTheSlotsAfterTheArchetypesOwnSkills()
    {
        Cursor(SlotClass, 13, 17, rowId: 10);
        Cursor(SlotClass, 14, 17, rowId: 0xffff);
        Cursor(SlotClass, 15, 17, rowId: 12345);
        Cursor(SlotClass, 12, 17, rowId: 11);
        Cursor(SlotClass, 16, 17, rowId: 0); // Zeroed memory, not the game's empty slot.

        Assert.Equal(
            ["Skill slot, Spark, slot 1 of 4", "empty, slot 2 of 4", "slot 3 of 4", "Gust, 13 of 17", "slot 4 of 4"],
            Said());
    }

    [Fact]
    public void ASkillSaysItsCostWhetherThePartyCanPayAndWhetherTheArchetypeHasIt()
    {
        Cursor(SkillClass, 0, 4, rowId: 10, item: 0);
        mag = 2000;
        Cursor(SkillClass, 1, 4, rowId: 11, item: 0);
        Cursor(SkillClass, 2, 4, rowId: 11, item: 1);

        Assert.Equal(
            [
                "Skill to inherit, Spark, 500 MAG, 1 of 4", "Gust, 2400 MAG, not enough MAG, 2 of 4",
                "Gust, already on this archetype, 3 of 4",
            ],
            Said());
    }

    // A row read at a wrong place gives a number the game's own tables don't hold.
    [Fact]
    public void AValueOutsideTheGamesTablesLeavesThePositionAlone()
    {
        Cursor(SkillClass, 0, 4, rowId: 999, item: 1);
        Cursor(PurifyClass, 0, 2, item: 0x4076);
        Cursor(ResultClass, 0, 2, item: 0x7777);

        Assert.Equal(["Skill to inherit, 1 of 4", "Purify, 1 of 2", "Items received, 1 of 2"], Said());
    }

    [Fact]
    public void APurifyRowSaysWhatItBecomesAndCosts()
    {
        Cursor(PurifyClass, 0, 1, item: 0x49);

        Assert.Equal(["Purify, Dull Blade, becomes Bright Blade, 1600 money, uses 2 Incense, 1 of 1"], Said());
    }

    [Fact]
    public void AnItemPurifiedSeveralWaysIsSettledByTheRowsFeeOrSaidByName()
    {
        purify = PurifyTable.Parse(PurifyFile([0x49, 1600, 0, 0, 0, 0, 0, 0, 0x4a], [0x49, 900, 0, 0, 0, 0, 0, 0, 0x4076]));

        Cursor(PurifyClass, 0, 2, rowId: 900, item: 0x49);
        Cursor(PurifyClass, 1, 2, rowId: 5, item: 0x49);

        Assert.Equal(["Purify, Dull Blade, becomes Incense, 900 money, 1 of 2", "Dull Blade, 2 of 2"], Said());
    }

    [Fact]
    public void AnEmptyPurifyListSaysSoAndOneWithNoTableSaysPositions()
    {
        Cursor(PurifyClass, 0, 0);
        purify = null;
        Cursor(PurifyClass, 1, 2, item: 0x49);

        Assert.Equal(["Purify, nothing to purify", "2 of 2"], Said());
    }

    [Fact]
    public void TheAppraisalResultsSayEachItem()
    {
        Cursor(ResultClass, 0, 2, item: 0x4a);
        Cursor(ResultClass, 1, 2, item: 0x4076);

        Assert.Equal(["Items received, Bright Blade, 1 of 2", "Incense, 2 of 2"], Said());
    }

    [Fact]
    public void TheCookingQuantitySaysTheDishThenEachCountAndWhatItUses()
    {
        Cursor(CookingClass, 0, 1, item: 0x410a, shown: 1);
        cooking.Stepped(0x410a, 1, 5);
        cooking.Stepped(0x410a, 2, 5);
        cooking.Stepped(0x410a, 2, 5);

        Assert.Equal(
            ["How many to cook, Stew, 1, uses 2 Flour, 1 Egg", "2, up to 5, uses 4 Flour, 2 Egg"], Said());
    }

    // That the step sends a cursor input as it opens isn't known, so the first press must name it without one; the
    // dish may be kept as its recipe.
    [Fact]
    public void WithNoCursorInputTheFirstPressNamesTheStepOnEachVisit()
    {
        cooking.Stepped(0x5064, 2, 3);
        Cursor(CursorScreens.CookingConfirmClass, 0, 2);
        cooking.Stepped(0x5064, 2, 3);

        Assert.Equal(
            [
                "How many to cook, Stew, 2, up to 3, uses 4 Flour, 2 Egg",
                "How many to cook, Stew, 2, up to 3, uses 4 Flour, 2 Egg",
            ],
            Said());
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(6, 5)]
    [InlineData(70000, 80000)]
    public void ACountTheStepCantHaveIsNotSaid(int count, int most)
    {
        cooking.Stepped(1234, count, most);
        cooking.Stepped(1234, count, most);

        Assert.Equal(["How many to cook"], Said());
    }
}
