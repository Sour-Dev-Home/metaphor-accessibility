using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The cursor hook's screen catalogue (#725): each raw fact set (screen class, manager class) gives the screen
/// and the reads the hook ran on it before the catalogue, when <c>MenuCursorHook.Observe</c> branched on each class
/// itself. <see cref="Legacy"/> is those branches, transcribed from main before #725, as the oracle.</summary>
[Trait("Category", "Unit")]
public sealed class CursorScreensTests
{
    private const long OtherRva = 0x1234;

    // Every class the old branches named, a class none named, and an unknown owner.
    private static readonly string?[] FactClasses =
    [
        .. SettingsPages.Classes, SettingsPages.KeyConfigClass, TutorialList.ScreenClass, EquipSwapMembers.ScreenClass,
        EquipMenuItems.ScreenClass, "BTL_ItemSelect@ope@ui@app", CampItemRows.ScreenClass, LevelUpPoints.ScreenClass,
        ShopRows.ScreenClass, ShopRows.QuantityClass, CalendarMonth.ScreenClass, "TitleChoice@ope@ui@app", "", null,
    ];

    private static readonly long?[] FactRvas = [GridCursor.ClassRva, OtherRva, null];

    public static TheoryData<string?, long?> Facts()
    {
        var data = new TheoryData<string?, long?>();
        foreach (var screenClass in FactClasses)
        {
            foreach (var rva in FactRvas)
            {
                data.Add(screenClass, rva);
            }
        }
        return data;
    }

    // What MenuCursorHook.Observe read before #725, from its own conditions.
    private static CursorScreen Legacy(string? screenClass, long? classRva)
    {
        var grid = classRva == GridCursor.ClassRva;
        var keyConfig = grid && screenClass == SettingsPages.KeyConfigClass;
        var reads = CursorReads.None;
        void Add(bool when, CursorReads read) => reads |= when ? read : CursorReads.None;
        Add(grid, CursorReads.GridCell);
        Add(SettingsPages.IsPage(screenClass), CursorReads.SettingsCopy);
        Add(keyConfig, CursorReads.KeyConfigButton);
        Add(keyConfig, CursorReads.KeyConfigCell);
        Add(screenClass == SettingsPages.KeyConfigClass, CursorReads.KeyConfigLog);
        Add(screenClass == LevelUpPoints.ScreenClass, CursorReads.LevelUp);
        Add(screenClass == ShopRows.ScreenClass, CursorReads.ShopRow);
        Add(screenClass == ShopRows.QuantityClass, CursorReads.ShopQuantity);
        Add(screenClass == CalendarMonth.ScreenClass, CursorReads.CalendarMonth);
        Add(screenClass == "BTL_ItemSelect@ope@ui@app", CursorReads.BattleItemsLog);
        RowIntRead? rowId = grid ? null
            : screenClass == TutorialList.ScreenClass ? new(TutorialList.CountOffset, TutorialList.NumberOffset)
            : screenClass == EquipSwapMembers.ScreenClass ? new(EquipSwapMembers.CountOffset, EquipSwapMembers.IdOffset)
            : screenClass == EquipMenuItems.ScreenClass ? new(EquipMenuItems.CountOffset, EquipMenuItems.IdOffset)
            : screenClass == BattleItemRows.ScreenClass
                ? new(CaptureLines.BattleItemCountOffset, BattleItemRows.SecondOffset)
            : screenClass == CampItemRows.ScreenClass ? new(CampItemRows.CountOffset, CampItemRows.SecondOffset)
            : null;
        RowIntRead? rowItemId = screenClass == BattleItemRows.ScreenClass
            ? new(CaptureLines.BattleItemCountOffset, BattleItemRows.IdOffset)
            : null;
        return new(CursorScreenId.Other, reads, rowId, rowItemId);
    }

    [Theory]
    [MemberData(nameof(Facts))]
    public void EachFactSetReadsWhatTheHookReadBefore(string? screenClass, long? classRva)
    {
        var screen = CursorScreens.Of(screenClass, classRva);

        var legacy = Legacy(screenClass, classRva);
        Assert.Equal(legacy.Reads, screen.Reads);
        Assert.Equal(legacy.RowId, screen.RowId);
        Assert.Equal(legacy.RowItemId, screen.RowItemId);
    }

    [Theory]
    [InlineData("?$ConfigMenuChoicePcT@$0HG@@ope@ui@app", CursorScreenId.SettingsPage)]
    [InlineData("?$ConfigMenuChoicePcT@$0HJ@@ope@ui@app", CursorScreenId.SettingsPage)]
    [InlineData(SettingsPages.KeyConfigClass, CursorScreenId.KeyConfig)]
    [InlineData(TutorialList.ScreenClass, CursorScreenId.TutorialList)]
    [InlineData(EquipSwapMembers.ScreenClass, CursorScreenId.EquipSwapMembers)]
    [InlineData(EquipMenuItems.ScreenClass, CursorScreenId.EquipItems)]
    [InlineData(BattleItemRows.ScreenClass, CursorScreenId.BattleItems)]
    [InlineData(CampItemRows.ScreenClass, CursorScreenId.CampItems)]
    [InlineData(LevelUpPoints.ScreenClass, CursorScreenId.LevelUp)]
    [InlineData(ShopRows.ScreenClass, CursorScreenId.Shop)]
    [InlineData(ShopRows.QuantityClass, CursorScreenId.ShopQuantity)]
    [InlineData(CalendarMonth.ScreenClass, CursorScreenId.Calendar)]
    [InlineData("TitleChoice@ope@ui@app", CursorScreenId.Other)]
    [InlineData(null, CursorScreenId.Other)]
    public void AClassNamesItsScreenOnAnyCursor(string? screenClass, CursorScreenId id)
    {
        Assert.Equal(id, CursorScreens.Of(screenClass, OtherRva).Id);
        Assert.Equal(id, CursorScreens.Of(screenClass, GridCursor.ClassRva).Id);
    }

    [Fact]
    public void NoClassIsInTwoRulesAndNoScreenHasTwo()
    {
        var classes = CursorScreens.Rules.SelectMany(rule => rule.Classes).ToList();
        Assert.Equal(classes.Count, classes.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(CursorScreens.Rules.Count, CursorScreens.Rules.Select(rule => rule.Id).Distinct().Count());
        Assert.DoesNotContain(CursorScreens.Rules, rule => rule.Id == CursorScreenId.Other);
    }

    // One test per branch moved out of MenuCursorHook.Observe (#725).

    [Fact]
    public void AGridCursorHasItsCellReadOnAnyScreen()
    {
        Assert.True(CursorScreens.Of(null, GridCursor.ClassRva).Has(CursorReads.GridCell));
        Assert.False(CursorScreens.Of(null, OtherRva).Has(CursorReads.GridCell));
        Assert.False(CursorScreens.Of(null, null).Has(CursorReads.GridCell));
    }

    [Fact]
    public void KeyConfigReadsItsButtonAndCellOnlyOnTheGridButLogsOnAnyCursor()
    {
        var onGrid = CursorScreens.Of(SettingsPages.KeyConfigClass, GridCursor.ClassRva);
        var offGrid = CursorScreens.Of(SettingsPages.KeyConfigClass, OtherRva);

        Assert.True(onGrid.Has(CursorReads.KeyConfigButton | CursorReads.KeyConfigCell | CursorReads.KeyConfigLog));
        Assert.Equal(CursorReads.KeyConfigLog, offGrid.Reads);
    }

    [Fact]
    public void ASettingsPageReadsItsWorkingCopyOnAnyCursor()
    {
        foreach (var page in SettingsPages.Classes)
        {
            Assert.True(CursorScreens.Of(page, OtherRva).Has(CursorReads.SettingsCopy));
            Assert.True(CursorScreens.Of(page, GridCursor.ClassRva).Has(CursorReads.SettingsCopy));
        }
    }

    [Theory]
    [InlineData(TutorialList.ScreenClass, TutorialList.CountOffset)]
    [InlineData(EquipSwapMembers.ScreenClass, EquipSwapMembers.CountOffset)]
    [InlineData(EquipMenuItems.ScreenClass, EquipMenuItems.CountOffset)]
    [InlineData(BattleItemRows.ScreenClass, CaptureLines.BattleItemCountOffset)]
    [InlineData(CampItemRows.ScreenClass, CampItemRows.CountOffset)]
    public void AListReadsItsRowNumberOffTheGridOnly(string screenClass, int countOffset)
    {
        Assert.Equal(countOffset, CursorScreens.Of(screenClass, OtherRva).RowId?.CountOffset);
        Assert.Null(CursorScreens.Of(screenClass, GridCursor.ClassRva).RowId);
    }

    [Fact]
    public void TheTutorialListsRowNumberIsItsTutorialNumber() =>
        Assert.Equal(TutorialList.NumberOffset(3, 33), CursorScreens.Of(TutorialList.ScreenClass, null).RowId!.Offset(3, 33));

    [Fact]
    public void BattleItemsReadsItsItemIdAndLogsOnAnyCursor()
    {
        foreach (var rva in FactRvas)
        {
            var screen = CursorScreens.Of(BattleItemRows.ScreenClass, rva);
            Assert.Equal(new RowIntRead(CaptureLines.BattleItemCountOffset, BattleItemRows.IdOffset), screen.RowItemId);
            Assert.True(screen.Has(CursorReads.BattleItemsLog));
        }
        Assert.Null(CursorScreens.Of(CampItemRows.ScreenClass, null).RowItemId);
    }

    [Theory]
    [InlineData(LevelUpPoints.ScreenClass, CursorReads.LevelUp)]
    [InlineData(ShopRows.ScreenClass, CursorReads.ShopRow)]
    [InlineData(ShopRows.QuantityClass, CursorReads.ShopQuantity)]
    [InlineData(CalendarMonth.ScreenClass, CursorReads.CalendarMonth)]
    public void AnOwnerReadIsOnItsScreenAloneOnAnyCursor(string screenClass, CursorReads read)
    {
        foreach (var rva in FactRvas)
        {
            Assert.True(CursorScreens.Of(screenClass, rva).Has(read));
        }
        Assert.DoesNotContain(FactClasses.Where(other => other != screenClass),
            other => CursorScreens.Of(other, OtherRva).Has(read));
    }
}
