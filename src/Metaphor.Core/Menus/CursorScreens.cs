namespace Metaphor.Core.Menus;

// Issue #725 (docs/contributors/explanation/codebase-review-2026-11-22.md, finding 7): which screen a cursor input is
// on, and so which of its owner's fields the cursor hook reads, decided here from the two raw facts the hook reads (the
// owner's screen class and the manager's class), with each screen's rule declared once in CursorScreens.Rules. The hook
// layer names no screen: it runs the reads a CursorScreen lists, so a new screen with a known kind of read is a Core
// change, outside the security-review scope.

/// <summary>A screen the cursor hook reads something particular on; <see cref="Other"/> for every other screen.</summary>
public enum CursorScreenId
{
    Other,
    SettingsPage,
    KeyConfig,
    TutorialList,
    EquipSwapMembers,
    EquipItems,
    BattleItems,
    CampItems,
    LevelUp,
    Shop,

    /// <summary>The shop's top menu, Buy, Sell and so on (<see cref="CursorScreens.ShopMenuClass"/>): no reads.</summary>
    ShopMenu,

    ShopQuantity,
    Calendar,
    Title,
    ArchetypeDetails,
    Brightness,
    MemorandumList,
    MemorandumEntry,

    /// <summary>The barracks' bounty counter (<see cref="CursorScreens.BountyCounterClass"/>): dev mode logs its page and
    /// row array.</summary>
    BountyCounter,

    /// <summary>The load screen's slot list, a mod-made name (<see cref="SlotScreens.LoadClass"/>): no reads.</summary>
    LoadSlots,

    /// <summary>The save screen's slot list (<see cref="SlotScreens.SaveClass"/>): no reads.</summary>
    SaveSlots,

    /// <summary>The new-skill view's skill list (<see cref="SkillGetScreens.ScreenClass"/>): no reads.</summary>
    SkillGet,

    /// <summary>The Followers screen's ability list (<see cref="ChoiceIdRows.FollowerAbilities"/>, #1917): each row's
    /// ability ID and the follower.</summary>
    FollowerAbilities,

    /// <summary>The Akademeia's top menu (<see cref="ChoiceIdRows.AkademeiaMenu"/>, #1917): each row's menu value.</summary>
    AkademeiaMenu,

    /// <summary>Battle's Order, Party, Synthesis view (<see cref="ChoiceIdRows.PartySynthesis"/>, #1917): each row's
    /// Synthesis ID and the member.</summary>
    PartySynthesis,

    /// <summary>The Item menu's archetype pick (<see cref="ChoiceIdRows.ItemArchetypes"/>, #1917): each row's class ID
    /// and the character.</summary>
    ItemArchetypes,

    /// <summary>The prep screen before setting out (<see cref="CursorScreens.PrepClass"/>, #1917): dev mode logs its row
    /// values.</summary>
    Prep,

    /// <summary>The recruitment menu (<see cref="CursorScreens.RecruitmentClass"/>, #1917): dev mode logs its row values.
    /// </summary>
    Recruitment,

    /// <summary>The base's cooking list (<see cref="CursorScreens.CookingClass"/>, #1917): dev mode logs its dish rows.
    /// </summary>
    Cooking,

    /// <summary>The Equipment menu's archetype list (<see cref="EquipArchetypeRows"/>): each row's class ID and the
    /// character.</summary>
    EquipArchetypes,

    /// <summary>The shop's Appraise list (<see cref="ShopAppraisalRows"/>, #1917): each row's item and fee.</summary>
    ShopAppraisal,

    /// <summary>The shop's pick of who equips its gear (<see cref="ShopEquipPick"/>, #1917): each row's character and
    /// the gear.</summary>
    ShopEquipPick,

    /// <summary>A choice in the dialogue window, scripted or not (<see cref="ChoiceIdRows.TalkChoice"/>, #2041): each
    /// row's line in the choice's message.</summary>
    TalkChoice,

    /// <summary>The yes/no dialog's screen, which also shows the game's other system choices, such as the one after a
    /// lost battle (<see cref="ChoiceIdRows.SystemChoice"/>, #2098): each row's line in the choice's message.</summary>
    SystemChoice,

    /// <summary>Skill inheritance's member pick (<see cref="SkillInherit.Characters"/>, #2124): each row's character.
    /// </summary>
    InheritCharacters,

    /// <summary>Skill inheritance's slot pick (<see cref="SkillInherit.SlotClass"/>, #2124): each row's skill.</summary>
    InheritSlots,

    /// <summary>Skill inheritance's skill pick (<see cref="SkillInherit.SkillClass"/>, #2124): each row's skill as its
    /// number, and whether the archetype has it in the item ID's place.</summary>
    InheritSkills,

    /// <summary>The shop's Purify list (<see cref="ShopPurify.ScreenClass"/>, #2124): each row's fee and item.</summary>
    ShopPurify,

    /// <summary>The results after an appraisal (<see cref="ShopPurify.ResultClass"/>, #2124): each row's item.</summary>
    ShopResults,

    /// <summary>The cooking quantity step (<see cref="Menus.CookingQuantity"/>, #2124): the dish and the count.</summary>
    CookingQuantity,

    /// <summary>Special Experiments' top menu (<see cref="SpecialExperiments.TopClass"/>, #2124): each row's entry.
    /// </summary>
    ExperimentTop,

    /// <summary>Special Experiments' two recipe lists (<see cref="SpecialExperiments"/>, #2124): each row's recipe, and
    /// whether it can be made in the item ID's place.</summary>
    ExperimentRecipes,

    /// <summary>Special Experiments' how many to make (<see cref="SpecialExperiments.CountClass"/>, #2124): the recipe
    /// and the count.</summary>
    ExperimentCount,
}

/// <summary>The fixed-shape reads and dev-mode logs the cursor hook runs on an input, beside the row reads
/// (<see cref="RowIntRead"/>). Each names the hook's read of the same name and the <see cref="CursorInput"/> field it
/// fills.</summary>
[Flags]
public enum CursorReads
{
    None = 0,

    /// <summary>The grid cursor's own fields (<see cref="GridCursor"/>, #563): on every input of a grid cursor.</summary>
    GridCell = 1 << 0,

    /// <summary>A settings page's working copy (<see cref="SettingsPages.WorkingCopyOffset"/>, #96, #560).</summary>
    SettingsCopy = 1 << 1,

    /// <summary>Whether Key Configuration's OK button has the focus (<see cref="SettingsPages.KeyConfigOnButton"/>, #589).</summary>
    KeyConfigButton = 1 << 2,

    /// <summary>Key Configuration's focused cell (<see cref="KeyConfigTable"/>, #589).</summary>
    KeyConfigCell = 1 << 3,

    /// <summary>When the log is on (dev mode): Key Configuration's choice fields when they change (#564, #589), and its
    /// choice kept for the capture poll.</summary>
    KeyConfigLog = 1 << 4,

    /// <summary>The level-up point screen's fields (<see cref="LevelUpPoints"/>, #624).</summary>
    LevelUp = 1 << 5,

    /// <summary>A shop list's focused row's record (<see cref="ShopRows"/>, #197).</summary>
    ShopRow = 1 << 6,

    /// <summary>The shop quantity box's count and unit price (<see cref="ShopRows.QuantityClass"/>, #197).</summary>
    ShopQuantity = 1 << 7,

    /// <summary>The month the Calendar shows (<see cref="CalendarMonth"/>, #193).</summary>
    CalendarMonth = 1 << 8,

    /// <summary>Dev mode only: battle's item list's rows when they change (#937's probe).</summary>
    BattleItemsLog = 1 << 9,

    /// <summary>The Memorandum list's shown tabs (<see cref="MemorandumTabs"/>, #1726).</summary>
    MemorandumTabs = 1 << 10,

    /// <summary>Whether the game holds the cursor (<see cref="ScreenModes.CursorHeld"/>, #1997), from the manager's own
    /// field: on a shared cursor with no screen class, as the Archetype details views' is.</summary>
    CursorHeld = 1 << 11,
}

/// <summary>A focused row's <c>int</c> in the screen's owner: the rows' count at <paramref name="CountOffset"/>, then
/// the <c>int</c> at <paramref name="Offset"/>(row, count), which is null unless the count holds the row, so no row past
/// the count is read.</summary>
public sealed record RowIntRead(int CountOffset, Func<int, int?, int?> Offset);

/// <summary>One screen's rule: its classes, what the hook reads on it (<paramref name="GridReads"/> on the grid cursor,
/// <paramref name="Reads"/> when null), the focused row's number (<see cref="CursorInput.RowId"/>), never read on the
/// grid cursor, the focused row's item ID (<see cref="CursorInput.RowItemId"/>), the owner's mode field
/// (<see cref="ScreenModes"/>, <see cref="CursorInput.Mode"/>), the owner's <c>int</c> the screen shows of its own
/// (<see cref="ShownValues"/>, <see cref="CursorInput.Shown"/>) and the owner's fields dev mode logs
/// (<see cref="Menus.OwnerStates"/>), each on any cursor.</summary>
public sealed record CursorScreenRule(
    CursorScreenId Id, IReadOnlyList<string> Classes, CursorReads Reads = CursorReads.None,
    CursorReads? GridReads = null, RowIntRead? RowId = null, RowIntRead? RowItemId = null, int? ModeOffset = null,
    IReadOnlyList<OwnerStateSpan>? OwnerStates = null, int? ShownOffset = null);

/// <summary>What the cursor hook reads on one input: the screen, its fixed-shape reads, its row reads, its mode
/// field's offset and its shown value's, each null when the screen has none, and the owner's fields dev mode logs,
/// empty when none.</summary>
public readonly record struct CursorScreen(
    CursorScreenId Id, CursorReads Reads, RowIntRead? RowId, RowIntRead? RowItemId, int? ModeOffset,
    IReadOnlyList<OwnerStateSpan> OwnerStates, int? ShownOffset = null)
{
    /// <summary>Whether the hook runs <paramref name="read"/> on this input.</summary>
    public bool Has(CursorReads read) => (Reads & read) == read;
}

/// <summary>The cursor hook's screen catalogue (#725): each screen's rule, and the screen a cursor input is on from its
/// screen class and its manager's class (<see cref="CursorInput.ScreenClass"/>, <see cref="CursorInput.ClassRva"/>).
/// Classes and offsets are each screen's own type's, on game build 548ddc95… (Steam 18330018).</summary>
/// <remarks>This is one of two screen catalogues, by decision (#1397, option A, 2026-12-09): this one says what the hook
/// reads, and the Menus feature's <c>KnownScreens</c> says which screens features speak, each a value-equal
/// <c>Screen</c> the focus owns. A test (<c>SharedScreenClassesTests.EachKnownScreenIsOnItsRuleOrOnNone</c>) fails when
/// they disagree. A feature compares a screen from here with <see cref="IdOf"/>, never a class string.</remarks>
public static class CursorScreens
{
    /// <summary>The brightness screen opened from the Graphics page, on build 548ddc95
    /// (docs/raw-sources/settings-confirm-dialogs-session-2026-11-21.md).</summary>
    public const string BrightnessClass = "ConfigBrightnessChoice@ope@ui@app";

    /// <summary>The first-launch brightness screen, on build 548ddc95 (vtable 0x21d5968,
    /// docs/findings/settings-screens-inventory-static.md); it shares <see cref="BrightnessClass"/>'s base
    /// (docs/findings/settings-brightness-level-static.md).</summary>
    public const string TitleBrightnessClass = "TitleConfigBrightnessChoice@ope@ui@app";

    /// <summary>The yes/no dialog's class on build 548ddc95 (docs/raw-sources/key-config-restore-defaults-session-2026-11-21.md,
    /// docs/findings/difficulty-select-shared-cursor.md).</summary>
    public const string YesNoDialogClass = "YesNoChoiceSample@ope@ui@app";

    /// <summary>The Equipment screen's change-equipment yes/no on build 548ddc95 (#1452, 2026-12-03 by-ear session
    /// cursor log); spoken like <see cref="YesNoDialogClass"/>.</summary>
    public const string EquipClassChangeConfirmClass = "EquipMenuClassChangeConfirm@ope@ui@app";

    /// <summary>The shop's top menu's choice class on build 548ddc95 (docs/findings/screen-routes-audit-static.md).</summary>
    public const string ShopMenuClass = "ItemShopMenuChoice@ope@ui@app";

    /// <summary>The title menu's choice class on build 548ddc95, from its run-time type information
    /// (docs/raw-sources/screen-class-session-2026-11-17.md).</summary>
    public const string TitleClass = "TitleChoice@ope@ui@app";

    /// <summary>The Archetype Tree's details screen, one of <see cref="CursorScreenId.ArchetypeDetails"/>'s classes, on
    /// build 548ddc95 (docs/findings/follower-and-archetype-tree-screen-classes-static.md).</summary>
    public const string AcademiaDetailsClass = "AcademiaClassDetailChoice@ope@ui@app";

    /// <summary>The barracks' bounty counter on build 548ddc95, from its run-time type information
    /// (docs/findings/bounty-counter-rows-and-tables-static.md).</summary>
    public const string BountyCounterClass = "BountyCounterChoice@ope@ui@app";

    /// <summary>The prep screen a quest's details lead to, on build 548ddc95: three fixed rows, <c>SORTIE_MENU</c> 0 to 2
    /// (docs/findings/prep-screen-rows-static.md).</summary>
    public const string PrepClass = "SortieMenuChoice@ope@ui@app";

    /// <summary>The recruitment menu, on build 548ddc95: two fixed rows, values 0 and 1 handed to its layout as
    /// <c>MenuID</c> (docs/findings/recruitment-menu-rows-static.md).</summary>
    public const string RecruitmentClass = "RecruitmentPlaceChoice@ope@ui@app";

    /// <summary>The base's cooking list, on build 548ddc95: its rows are 8-byte <c>datItemContents_tag</c>s, item ID
    /// first (docs/findings/cooking-list-and-confirm-rows-static.md).</summary>
    public const string CookingClass = "CookingChoice@ope@ui@app";

    /// <summary>The cooking confirm after the list, on build 548ddc95: two rows, <c>CookingFlag</c> 0 and 1 (same note).
    /// </summary>
    public const string CookingConfirmClass = "CookingComfirmChoice@ope@ui@app";

    /// <summary>Every screen's rule, one per screen; no class is in two.</summary>
    public static IReadOnlyList<CursorScreenRule> Rules { get; } =
    [
        new(CursorScreenId.SettingsPage, SettingsPages.Classes, CursorReads.SettingsCopy),
        new(CursorScreenId.KeyConfig, [SettingsPages.KeyConfigClass], CursorReads.KeyConfigLog,
            GridReads: CursorReads.KeyConfigLog | CursorReads.KeyConfigButton | CursorReads.KeyConfigCell),
        new(CursorScreenId.TutorialList, [TutorialList.ScreenClass, TutorialList.QuickScreenClass],
            RowId: new(TutorialList.CountOffset, TutorialList.NumberOffset), OwnerStates: Menus.OwnerStates.Tutorials),
        new(CursorScreenId.EquipSwapMembers, [EquipSwapMembers.ScreenClass],
            RowId: new(EquipSwapMembers.CountOffset, EquipSwapMembers.IdOffset),
            OwnerStates: Menus.OwnerStates.EquipSwap),
        new(CursorScreenId.EquipItems, [EquipMenuItems.ScreenClass],
            RowId: new(EquipMenuItems.CountOffset, EquipMenuItems.IdOffset),
            ModeOffset: ScreenModes.EquipItemSortOffset, OwnerStates: Menus.OwnerStates.EquipItems),
        new(CursorScreenId.BattleItems, [BattleItemRows.ScreenClass], CursorReads.BattleItemsLog,
            RowId: new(CaptureLines.BattleItemCountOffset, BattleItemRows.SecondOffset),
            RowItemId: new(CaptureLines.BattleItemCountOffset, BattleItemRows.IdOffset),
            ModeOffset: ScreenModes.BattleItemTabOffset, OwnerStates: Menus.OwnerStates.BattleItems),
        new(CursorScreenId.CampItems, [CampItemRows.ScreenClass],
            RowId: new(CampItemRows.CountOffset, CampItemRows.SecondOffset)),
        new(CursorScreenId.LevelUp, [LevelUpPoints.ScreenClass, LevelUpPoints.StatusScreenClass], CursorReads.LevelUp,
            OwnerStates: Menus.OwnerStates.LevelUp),
        new(CursorScreenId.EquipArchetypes, [EquipArchetypeRows.ScreenClass],
            RowId: new(EquipArchetypeRows.CountOffset, EquipArchetypeRows.IdOffset),
            OwnerStates: Menus.OwnerStates.EquipArchetypes, ShownOffset: EquipArchetypeRows.CharacterOffset),
        new(CursorScreenId.Shop, [ShopRows.ScreenClass], CursorReads.ShopRow),
        new(CursorScreenId.ShopMenu, [ShopMenuClass]),
        new(CursorScreenId.ShopQuantity, [ShopRows.QuantityClass], CursorReads.ShopQuantity),
        // #1917: three choices that keep their rows as an array of IDs, read by the generic row read.
        new(CursorScreenId.FollowerAbilities, [ChoiceIdRows.FollowerAbilities.ScreenClass],
            RowId: ChoiceIdRows.FollowerAbilities.RowRead, OwnerStates: Menus.OwnerStates.FollowerAbilities,
            ShownOffset: ChoiceIdRows.FollowerAbilitiesFollowerOffset),
        new(CursorScreenId.AkademeiaMenu, [ChoiceIdRows.AkademeiaMenu.ScreenClass],
            RowId: ChoiceIdRows.AkademeiaMenu.RowRead, OwnerStates: Menus.OwnerStates.AkademeiaMenu),
        new(CursorScreenId.PartySynthesis, [ChoiceIdRows.PartySynthesis.ScreenClass],
            RowId: ChoiceIdRows.PartySynthesis.RowRead, OwnerStates: Menus.OwnerStates.PartySynthesis,
            ShownOffset: ChoiceIdRows.PartySynthesisMemberOffset),
        new(CursorScreenId.ItemArchetypes, [ChoiceIdRows.ItemArchetypes.ScreenClass],
            RowId: ChoiceIdRows.ItemArchetypes.RowRead, OwnerStates: Menus.OwnerStates.ItemArchetypes,
            ShownOffset: ChoiceIdRows.ItemArchetypesCharacterOffset),
        new(CursorScreenId.TalkChoice, [ChoiceIdRows.TalkChoice.ScreenClass],
            RowId: ChoiceIdRows.TalkChoice.RowRead, OwnerStates: Menus.OwnerStates.TalkChoice),
        new(CursorScreenId.SystemChoice, [ChoiceIdRows.SystemChoice.ScreenClass],
            RowId: ChoiceIdRows.SystemChoice.RowRead, OwnerStates: Menus.OwnerStates.TalkChoice),
        // The row's fee as its number and its item as its item ID (#1917).
        new(CursorScreenId.ShopAppraisal, [ShopAppraisalRows.ScreenClass],
            RowId: new(ShopAppraisalRows.CountOffset, ShopAppraisalRows.FeeAt),
            RowItemId: new(ShopAppraisalRows.CountOffset, ShopAppraisalRows.ItemAt),
            OwnerStates: Menus.OwnerStates.ShopAppraisal),
        // The row's character ID, and the gear's item ID as the screen's shown value (#1917).
        new(CursorScreenId.ShopEquipPick, [ShopEquipPick.ScreenClass],
            RowId: new(EquipSwapMembers.CountOffset, EquipSwapMembers.IdOffset),
            OwnerStates: Menus.OwnerStates.ShopEquipPick, ShownOffset: ShopEquipPick.ItemOffset),
        new(CursorScreenId.Calendar, [CalendarMonth.ScreenClass], CursorReads.CalendarMonth,
            OwnerStates: Menus.OwnerStates.Calendar),
        new(CursorScreenId.Title, [TitleClass], ModeOffset: ScreenModes.TitleChoiceModeOffset),
        new(CursorScreenId.ArchetypeDetails,
            ["EquipClassDetailChoice@ope@ui@app", "StatusMenuClassDetailChoice@ope@ui@app", AcademiaDetailsClass],
            OwnerStates: Menus.OwnerStates.ArchetypeDetails),
        new(CursorScreenId.Brightness, [BrightnessClass, TitleBrightnessClass], OwnerStates: Menus.OwnerStates.Brightness,
            ShownOffset: ShownValues.BrightnessLevelOffset),
        new(CursorScreenId.MemorandumList, [MemorandumList.ScreenClass], CursorReads.MemorandumTabs,
            RowId: new(MemorandumList.CountOffset, MemorandumList.EntryOffset), OwnerStates: Menus.OwnerStates.Memorandum),
        new(CursorScreenId.MemorandumEntry, [ShownValues.MemorandumEntryClass],
            OwnerStates: Menus.OwnerStates.MemorandumEntry, ShownOffset: ShownValues.MemorandumPageOffset),
        new(CursorScreenId.BountyCounter, [BountyCounterClass], OwnerStates: Menus.OwnerStates.BountyCounter),
        new(CursorScreenId.Prep, [PrepClass], OwnerStates: Menus.OwnerStates.Prep),
        new(CursorScreenId.Recruitment, [RecruitmentClass], OwnerStates: Menus.OwnerStates.Recruitment),
        new(CursorScreenId.Cooking, [CookingClass], OwnerStates: Menus.OwnerStates.Cooking),
        // #2124: screens no session has opened yet, read from static reading only.
        new(CursorScreenId.InheritCharacters, [SkillInherit.Characters.ScreenClass],
            RowId: SkillInherit.Characters.RowRead, OwnerStates: Menus.OwnerStates.InheritCharacters),
        new(CursorScreenId.InheritSlots, [SkillInherit.SlotClass],
            RowId: SkillInherit.SlotSkill, OwnerStates: Menus.OwnerStates.InheritSlots),
        new(CursorScreenId.InheritSkills, [SkillInherit.SkillClass],
            RowId: SkillInherit.SkillId, RowItemId: SkillInherit.SkillHeld,
            OwnerStates: Menus.OwnerStates.InheritSkills),
        new(CursorScreenId.ShopPurify, [ShopPurify.ScreenClass],
            RowId: ShopPurify.Fee, RowItemId: ShopPurify.Item, OwnerStates: Menus.OwnerStates.ShopPurify),
        new(CursorScreenId.ShopResults, [ShopPurify.ResultClass],
            RowItemId: ShopPurify.ResultItem, OwnerStates: Menus.OwnerStates.ShopResults),
        new(CursorScreenId.CookingQuantity, [CookingQuantity.ScreenClass],
            RowItemId: CookingQuantity.Dish, OwnerStates: Menus.OwnerStates.CookingQuantity,
            ShownOffset: CookingQuantity.CountOffset),
        new(CursorScreenId.ExperimentTop, [SpecialExperiments.TopClass],
            RowId: SpecialExperiments.TopEntry, OwnerStates: Menus.OwnerStates.ExperimentTop),
        new(CursorScreenId.ExperimentRecipes, [SpecialExperiments.MaskClass, SpecialExperiments.VesselClass],
            RowId: SpecialExperiments.Recipe, RowItemId: SpecialExperiments.CanMake,
            OwnerStates: Menus.OwnerStates.ExperimentRecipes),
        new(CursorScreenId.ExperimentCount, [SpecialExperiments.CountClass],
            RowItemId: SpecialExperiments.CountRecipe, OwnerStates: Menus.OwnerStates.ExperimentCount,
            ShownOffset: SpecialExperiments.CountOffset),
        // The mod's own names (#1397): the decorators SlotScreens and SkillGetScreens stamp them on inputs after the
        // hook's reads, so the rules read nothing and the hook never looks up these classes.
        new(CursorScreenId.LoadSlots, [SlotScreens.LoadClass]),
        new(CursorScreenId.SaveSlots, [SlotScreens.SaveClass]),
        new(CursorScreenId.SkillGet, [SkillGetScreens.ScreenClass]),
    ];

    // Throws at first use if a class is in two rules, which the catalogue test also checks.
    private static readonly Dictionary<string, CursorScreenRule> ByClass =
        Rules.SelectMany(rule => rule.Classes, (rule, screenClass) => (rule, screenClass))
            .ToDictionary(pair => pair.screenClass, pair => pair.rule, StringComparer.Ordinal);

    /// <summary>The screen of <paramref name="screenClass"/> (null when unknown), <see cref="CursorScreenId.Other"/> when
    /// no rule names it: for a check of which screen is shown, on any cursor.</summary>
    public static CursorScreenId IdOf(string? screenClass) =>
        screenClass is not null && ByClass.TryGetValue(screenClass, out var rule) ? rule.Id : CursorScreenId.Other;

    /// <summary>The screen an input is on and what the hook reads on it, from the owner's
    /// <paramref name="screenClass"/> (null when unknown) and the manager's <paramref name="classRva"/> (its vtable as a
    /// module offset, null when unreadable). A grid cursor (<see cref="GridCursor.ClassRva"/>) always has its cell read,
    /// and never its row's number.</summary>
    public static CursorScreen Of(string? screenClass, long? classRva)
    {
        var grid = classRva == GridCursor.ClassRva;
        var gridReads = grid ? CursorReads.GridCell : CursorReads.None;
        if (screenClass is null || !ByClass.TryGetValue(screenClass, out var rule))
        {
            var held = screenClass is null && classRva == SkillGetScreens.SharedCursorClass
                ? CursorReads.CursorHeld : CursorReads.None;
            return new(CursorScreenId.Other, gridReads | held, null, null, null, []);
        }
        var reads = grid ? rule.GridReads ?? rule.Reads : rule.Reads;
        return new(
            rule.Id, gridReads | reads, grid ? null : rule.RowId, rule.RowItemId, rule.ModeOffset, rule.OwnerStates ?? [],
            rule.ShownOffset);
    }
}
