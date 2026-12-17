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
        ShopRows.ScreenClass, ShopRows.QuantityClass, CalendarMonth.ScreenClass, "TitleChoice@ope@ui@app",
        "EquipClassDetailChoice@ope@ui@app", "StatusMenuClassDetailChoice@ope@ui@app",
        "AcademiaClassDetailChoice@ope@ui@app", "ConfigBrightnessChoice@ope@ui@app",
        MemorandumList.ScreenClass, ShownValues.MemorandumEntryClass, "", null,
    ];

    // ScreenModes.FieldOffset before #1397, which ScreenClassLookup.ModeOf read the owner's mode at.
    private static int? LegacyModeOffset(string? screenClass) => screenClass switch
    {
        "TitleChoice@ope@ui@app" => ScreenModes.TitleChoiceModeOffset,
        "BTL_ItemSelect@ope@ui@app" => ScreenModes.BattleItemTabOffset,
        // Added after #1397: the Equipment item list's sort position (#1368).
        "EquipMenuItemList@ope@ui@app" => ScreenModes.EquipItemSortOffset,
        _ => null,
    };

    // OwnerStates.Of before #1397, the spans MenuCursorHook.LogOwnerStates read.
    private static IReadOnlyList<OwnerStateSpan> LegacyOwnerStates(string? screenClass) => screenClass switch
    {
        "SystemTutorialChoice@ope@ui@app" => [new(0x1478, 0x110), new(0x17c0, 0x50)],
        LevelUpPoints.ScreenClass => [new(0x3e0, 0xb8)],
        "EquipClassDetailChoice@ope@ui@app" or "StatusMenuClassDetailChoice@ope@ui@app"
            or "AcademiaClassDetailChoice@ope@ui@app" => [new(0x1700, 0x70)],
        "BTL_ItemSelect@ope@ui@app" => [new(0x4440, 0x80)],
        EquipSwapMembers.ScreenClass => [new(0x498, 0x60)],
        EquipMenuItems.ScreenClass => [new(0x2458, 0x120), new(0x3f0, 0x34)],
        "ConfigBrightnessChoice@ope@ui@app" => [new(0x3d8, 0x20)],
        CalendarMonth.ScreenClass => [new(0x970, 0x20)],
        MemorandumList.ScreenClass => [new(0x968, 0x28), new(0x990, 0x120)],
        // Added after #1397: a Memorandum entry's book and page (#1087).
        ShownValues.MemorandumEntryClass => [new(0x3d8, 0x28)],
        _ => [],
    };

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
        Add(screenClass == MemorandumList.ScreenClass, CursorReads.MemorandumTabs);
        RowIntRead? rowId = grid ? null
            : screenClass == TutorialList.ScreenClass ? new(TutorialList.CountOffset, TutorialList.NumberOffset)
            : screenClass == EquipSwapMembers.ScreenClass ? new(EquipSwapMembers.CountOffset, EquipSwapMembers.IdOffset)
            : screenClass == EquipMenuItems.ScreenClass ? new(EquipMenuItems.CountOffset, EquipMenuItems.IdOffset)
            : screenClass == BattleItemRows.ScreenClass
                ? new(CaptureLines.BattleItemCountOffset, BattleItemRows.SecondOffset)
            : screenClass == CampItemRows.ScreenClass ? new(CampItemRows.CountOffset, CampItemRows.SecondOffset)
            : screenClass == MemorandumList.ScreenClass ? new(MemorandumList.CountOffset, MemorandumList.EntryOffset)
            : null;
        RowIntRead? rowItemId = screenClass == BattleItemRows.ScreenClass
            ? new(CaptureLines.BattleItemCountOffset, BattleItemRows.IdOffset)
            : null;
        return new(
            CursorScreenId.Other, reads, rowId, rowItemId, LegacyModeOffset(screenClass), LegacyOwnerStates(screenClass));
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
        Assert.Equal(legacy.ModeOffset, screen.ModeOffset);
        Assert.Equal(legacy.OwnerStates, screen.OwnerStates);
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
    [InlineData(LevelUpPoints.StatusScreenClass, CursorScreenId.LevelUp)]
    [InlineData(EquipArchetypeRows.ScreenClass, CursorScreenId.EquipArchetypes)]
    [InlineData(ShopRows.ScreenClass, CursorScreenId.Shop)]
    [InlineData(ShopRows.QuantityClass, CursorScreenId.ShopQuantity)]
    [InlineData("CooperationSkillMenuChoice@ope@ui@app", CursorScreenId.FollowerAbilities)]
    [InlineData("AcademiaTopChoice@ope@ui@app", CursorScreenId.AkademeiaMenu)]
    [InlineData("CommonTalkChoice@ope@ui@app", CursorScreenId.TalkChoice)]
    [InlineData("YesNoChoiceSample@ope@ui@app", CursorScreenId.SystemChoice)]
    [InlineData("BTL_OrderPartyChgSynthesis@ope@ui@app", CursorScreenId.PartySynthesis)]
    [InlineData("ItemMenuClassSelectChoice@ope@ui@app", CursorScreenId.ItemArchetypes)]
    [InlineData("ItemShopAppraisalChoice@ope@ui@app", CursorScreenId.ShopAppraisal)]
    [InlineData("ShopCharaSelChoice@ope@ui@app", CursorScreenId.ShopEquipPick)]
    [InlineData(CalendarMonth.ScreenClass, CursorScreenId.Calendar)]
    [InlineData("TitleChoice@ope@ui@app", CursorScreenId.Title)]
    [InlineData("EquipClassDetailChoice@ope@ui@app", CursorScreenId.ArchetypeDetails)]
    [InlineData("StatusMenuClassDetailChoice@ope@ui@app", CursorScreenId.ArchetypeDetails)]
    [InlineData("AcademiaClassDetailChoice@ope@ui@app", CursorScreenId.ArchetypeDetails)]
    [InlineData("ConfigBrightnessChoice@ope@ui@app", CursorScreenId.Brightness)]
    [InlineData("TitleConfigBrightnessChoice@ope@ui@app", CursorScreenId.Brightness)]
    [InlineData(MemorandumList.ScreenClass, CursorScreenId.MemorandumList)]
    [InlineData(ShownValues.MemorandumEntryClass, CursorScreenId.MemorandumEntry)]
    [InlineData(CursorScreens.BountyCounterClass, CursorScreenId.BountyCounter)]
    [InlineData("SortieMenuChoice@ope@ui@app", CursorScreenId.Prep)]
    [InlineData("RecruitmentPlaceChoice@ope@ui@app", CursorScreenId.Recruitment)]
    [InlineData("CookingChoice@ope@ui@app", CursorScreenId.Cooking)]
    [InlineData("CookingComfirmChoice@ope@ui@app", CursorScreenId.Other)]
    [InlineData("AcademiaCustomSkillCharaSel@ope@ui@app", CursorScreenId.InheritCharacters)]
    [InlineData("AcademiaSelectCustomSlot@ope@ui@app", CursorScreenId.InheritSlots)]
    [InlineData("AcademiaCustomSkillChoice@ope@ui@app", CursorScreenId.InheritSkills)]
    [InlineData("ItemShopDispelChoice@ope@ui@app", CursorScreenId.ShopPurify)]
    [InlineData("ShopItemShopResultAppr@ope@ui@app", CursorScreenId.ShopResults)]
    [InlineData("CookingNumberSelectChoice@ope@ui@app", CursorScreenId.CookingQuantity)]
    [InlineData("RootMenuChoice@ope@ui@app", CursorScreenId.Other)]
    [InlineData(null, CursorScreenId.Other)]
    public void AClassNamesItsScreenOnAnyCursor(string? screenClass, CursorScreenId id)
    {
        Assert.Equal(id, CursorScreens.Of(screenClass, OtherRva).Id);
        Assert.Equal(id, CursorScreens.Of(screenClass, GridCursor.ClassRva).Id);
    }

    // #1917: choices whose rows are 32-bit IDs in their own arrays, read by the generic row read.
    [Theory]
    [InlineData("CooperationSkillMenuChoice@ope@ui@app", 0x460, 0x468, 21, 0x3e0)]
    [InlineData("AcademiaTopChoice@ope@ui@app", 0x468, 0x470, 7, null)]
    [InlineData("CommonTalkChoice@ope@ui@app", 0x4f8, 0x500, 15, null)]
    [InlineData("YesNoChoiceSample@ope@ui@app", 0x4f8, 0x500, 15, null)]
    [InlineData("BTL_OrderPartyChgSynthesis@ope@ui@app", 0xa30, 0xa38, 196, 0xd48)]
    [InlineData("ItemMenuClassSelectChoice@ope@ui@app", 0x7a8, 0x7b0, 58, 0x3e4)]
    [InlineData("AcademiaCustomSkillCharaSel@ope@ui@app", 0x448, 0x450, 19, null)]
    public void AnIdArrayChoiceReadsEachRowsIdUpToItsCount(
        string screenClass, int countOffset, int idsOffset, int maxRows, int? shownOffset)
    {
        var screen = CursorScreens.Of(screenClass, OtherRva);

        Assert.Equal(countOffset, screen.RowId!.CountOffset);
        Assert.Equal(idsOffset + 8, screen.RowId.Offset(2, 3));
        Assert.Null(screen.RowId.Offset(3, 3));
        Assert.Null(screen.RowId.Offset(0, maxRows + 1));
        Assert.Null(screen.RowId.Offset(0, null));
        Assert.Equal(shownOffset, screen.ShownOffset);
        Assert.Equal(CursorReads.None, screen.Reads);
        Assert.NotEmpty(screen.OwnerStates);
    }

    // #1917: the Appraise list's records are the Buy list's 0x68-byte ones from +0x400, the fee at +0x8.
    [Fact]
    public void TheAppraiseListReadsEachRowsItemAndFeeFromItsRecord()
    {
        var screen = CursorScreens.Of("ItemShopAppraisalChoice@ope@ui@app", OtherRva);

        Assert.Equal(0x3f8, screen.RowId!.CountOffset);
        Assert.Equal(0x3f8, screen.RowItemId!.CountOffset);
        Assert.Equal(0x400 + 2 * 0x68, screen.RowItemId.Offset(2, 3));
        Assert.Equal(0x400 + 2 * 0x68 + 8, screen.RowId.Offset(2, 3));
        Assert.Null(screen.RowId.Offset(3, 3));
        Assert.Null(screen.RowItemId.Offset(ShopAppraisalRows.MaxRows, 1536));
        Assert.Equal(CursorReads.None, screen.Reads);
    }

    // #1917: the equip pick's rows are character IDs where the Equipment swap keeps them, and its gear's ID is shown.
    [Fact]
    public void TheShopEquipPickReadsCharacterIdsAndTheGear()
    {
        var screen = CursorScreens.Of("ShopCharaSelChoice@ope@ui@app", OtherRva);

        Assert.Equal(EquipSwapMembers.CountOffset, screen.RowId!.CountOffset);
        Assert.Equal(EquipSwapMembers.IdsOffset + 4, screen.RowId.Offset(1, 2));
        Assert.Equal(0x638, screen.ShownOffset);
    }

    [Fact]
    public void IdOfNamesTheScreenFromItsClassAlone()
    {
        foreach (var screenClass in CursorScreens.Rules.SelectMany(rule => rule.Classes))
        {
            Assert.Equal(CursorScreens.Of(screenClass, null).Id, CursorScreens.IdOf(screenClass));
        }
        Assert.Equal(CursorScreenId.Other, CursorScreens.IdOf("RootMenuChoice@ope@ui@app"));
        Assert.Equal(CursorScreenId.Other, CursorScreens.IdOf(null));
    }

    [Theory]
    [InlineData(SlotScreens.LoadClass, CursorScreenId.LoadSlots)]
    [InlineData(SlotScreens.SaveClass, CursorScreenId.SaveSlots)]
    [InlineData(SkillGetScreens.ScreenClass, CursorScreenId.SkillGet)]
    public void AMadeUpScreenNameIsOnARuleWithNoReads(string screenClass, CursorScreenId id)
    {
        Assert.Equal(id, CursorScreens.IdOf(screenClass));
        var rule = CursorScreens.Rules.Single(r => r.Id == id);
        Assert.Equal(CursorReads.None, rule.Reads);
        Assert.Null(rule.GridReads);
        Assert.Null(rule.RowId);
        Assert.Null(rule.RowItemId);
        Assert.Null(rule.ModeOffset);
        Assert.Null(rule.OwnerStates);
        Assert.Null(rule.ShownOffset);
        // Not an RTTI class (`Name@ope@ui@app`), so the hook's owner lookup can't return it.
        Assert.DoesNotContain("@", screenClass, StringComparison.Ordinal);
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
    [InlineData(MemorandumList.ScreenClass, MemorandumList.CountOffset)]
    [InlineData(EquipArchetypeRows.ScreenClass, EquipArchetypeRows.CountOffset)]
    public void AListReadsItsRowNumberOffTheGridOnly(string screenClass, int countOffset)
    {
        Assert.Equal(countOffset, CursorScreens.Of(screenClass, OtherRva).RowId?.CountOffset);
        Assert.Null(CursorScreens.Of(screenClass, GridCursor.ClassRva).RowId);
    }

    // The quick menu's Tutorials list keeps its rows as the System list does (#1702).
    [Fact]
    public void TheQuickMenusTutorialListIsReadAsTheSystemListIs()
    {
        Assert.Equal(CursorScreenId.TutorialList, CursorScreens.IdOf(TutorialList.QuickScreenClass));
        Assert.Equal(
            CursorScreens.Of(TutorialList.ScreenClass, OtherRva), CursorScreens.Of(TutorialList.QuickScreenClass, OtherRva));
    }

    [Fact]
    public void TheTutorialListsRowNumberIsItsTutorialNumber() =>
        Assert.Equal(TutorialList.NumberOffset(3, 33), CursorScreens.Of(TutorialList.ScreenClass, null).RowId!.Offset(3, 33));

    // #1917's census: the Status menu's point screen has the level-up screen's fields; the Equipment archetype list
    // reads each row's class ID 8 bytes apart, and its character as the shown value.
    [Fact]
    public void TheStatusPointScreenReadsAsTheLevelUpScreenAndTheArchetypeListItsClassesAndCharacter()
    {
        Assert.Equal(
            CursorScreens.Of(LevelUpPoints.ScreenClass, OtherRva), CursorScreens.Of(LevelUpPoints.StatusScreenClass, OtherRva));
        var list = CursorScreens.Of(EquipArchetypeRows.ScreenClass, OtherRva);
        Assert.Equal(0x3f8, list.RowId!.Offset(0, 3));
        Assert.Equal(0x408, list.RowId.Offset(2, 3));
        Assert.Null(list.RowId.Offset(3, 3));
        Assert.Null(list.RowId.Offset(0, 59));
        Assert.Equal(0x5d4, list.ShownOffset);
        Assert.Equal(0x3e8, list.OwnerStates[0].Offset);
    }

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

    // One test per branch moved out of ScreenModes.FieldOffset and OwnerStates.Of (#1397).

    [Theory]
    [InlineData("TitleChoice@ope@ui@app", ScreenModes.TitleChoiceModeOffset)]
    [InlineData(BattleItemRows.ScreenClass, ScreenModes.BattleItemTabOffset)]
    [InlineData(EquipMenuItems.ScreenClass, ScreenModes.EquipItemSortOffset)]
    public void AModeFieldIsOnItsScreenAloneOnAnyCursor(string screenClass, int offset)
    {
        foreach (var rva in FactRvas)
        {
            Assert.Equal(offset, CursorScreens.Of(screenClass, rva).ModeOffset);
        }
        Assert.DoesNotContain(FactClasses.Where(other => other != screenClass),
            other => CursorScreens.Of(other, OtherRva).ModeOffset == offset);
    }

    [Theory]
    [InlineData(TutorialList.ScreenClass, 0x1478)]
    [InlineData(LevelUpPoints.ScreenClass, 0x3e0)]
    [InlineData("EquipClassDetailChoice@ope@ui@app", 0x1700)]
    [InlineData(BattleItemRows.ScreenClass, 0x4440)]
    [InlineData(EquipSwapMembers.ScreenClass, 0x498)]
    [InlineData(EquipMenuItems.ScreenClass, 0x2458)]
    [InlineData("ConfigBrightnessChoice@ope@ui@app", 0x3d8)]
    [InlineData(CalendarMonth.ScreenClass, 0x970)]
    [InlineData(MemorandumList.ScreenClass, 0x968)]
    [InlineData(ShownValues.MemorandumEntryClass, 0x3d8)]
    public void EachOwnerStateBranchLogsItsSpansOnAnyCursor(string screenClass, int first)
    {
        foreach (var rva in FactRvas)
        {
            Assert.Equal(LegacyOwnerStates(screenClass), CursorScreens.Of(screenClass, rva).OwnerStates);
            Assert.Equal(first, CursorScreens.Of(screenClass, rva).OwnerStates[0].Offset);
        }
    }

    // #1997: the Archetype details' cursor comes with no screen class, and the study page's is held.
    [Fact]
    public void OnlyTheSharedCursorWithNoScreenClassIsAskedWhetherItIsHeld()
    {
        Assert.True(CursorScreens.Of(null, SkillGetScreens.SharedCursorClass).Has(CursorReads.CursorHeld));
        Assert.False(CursorScreens.Of(null, GridCursor.ClassRva).Has(CursorReads.CursorHeld));
        Assert.False(CursorScreens.Of(null, null).Has(CursorReads.CursorHeld));
        Assert.False(CursorScreens.Of("", SkillGetScreens.SharedCursorClass).Has(CursorReads.CursorHeld));
        Assert.All(CursorScreens.Rules.SelectMany(rule => rule.Classes), screenClass =>
            Assert.False(CursorScreens.Of(screenClass, SkillGetScreens.SharedCursorClass).Has(CursorReads.CursorHeld)));
    }
}
