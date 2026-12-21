using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>The screens the mod knows (spec #211), for the menu-screens module: each named by the feature that speaks
/// it, or left to another feature's speech.</summary>
public static class KnownScreens
{
    /// <summary>
    /// The title menu, the main menu, a yes/no dialog, the warning box, New Game's difficulty list, a dialogue's reply choice, the
    /// Settings list and pages, the field's quick menu, battle's skill, item and Synthesis lists, its Order menu and
    /// Party screen, and the save and load screens' slot lists.
    /// </summary>
    public static IReadOnlyList<Screen> All { get; } =
    [
        TitleMenuFocus.Screen,
        MainMenuFocus.Screen,
        YesNoDialogFocus.Screen,
        YesNoDialogFocus.ClassChange,
        WarningBoxFocus.Screen,
        DifficultyFocus.Screen,
        UnknownScreenFocus.DialogueChoice,
        .. QuestFocus.Screens,
        BountyCounterFocus.Screen,
        FollowerFocus.List,
        FollowerAbilityFocus.Screen,
        FollowerDetailFocus.Screen,
        AkademeiaMenuFocus.Screen,
        PrepScreenFocus.Screen,
        RecruitmentMenuFocus.Screen,
        CookingFocus.Screen,
        CookingConfirmFocus.Screen,
        CookingQuantityFocus.Screen,
        .. SkillInheritFocus.Screens,
        .. SpecialExperimentsFocus.Screens,
        ExperimentCountFocus.Screen,
        ArchetypeTreeFocus.CharacterPick,
        ArchetypeChangeFocus.Screen,
        LevelUpFocus.Screen,
        StatusPointsFocus.Screen,
        EquipArchetypeFocus.Screen,
        ItemArchetypeFocus.Screen,
        SystemMenuFocus.Screen,
        TutorialListFocus.Screen,
        TutorialListFocus.QuickScreen,
        StoryListFocus.Screen,
        StoryListFocus.QuickScreen,
        MemorandumListFocus.Screen,
        MemorandumEntryFocus.Screen,
        .. ShopFocus.Screens,
        ShopAppraisalFocus.Screen,
        ShopEquipPickFocus.Screen,
        ShopPurifyFocus.Screen,
        ShopResultsFocus.Screen,
        .. SettingsFocus.Screens,
        QuickMenuFocus.Screen,
        .. ItemFocus.Screens,
        CalendarFocus.Screen,
        .. EquipmentFocus.Screens,
        .. SkillFocus.Screens,
        NewSkillFocus.Screen,
        .. PartyFocus.Screens,
        BattleListFocus.SkillList,
        BattleListFocus.ItemList,
        BattleListFocus.SynthesisList,
        BattleListFocus.PartySynthesisList,
        BattleAnalyzeFocus.Screen,
        .. BattleOrderFocus.Screens,
        BattleMoveFocus.Screen,
        // Spoken by the battle project's party screen (#258).
        BattleScreens.Party,
        BattleScreens.Reserve,
        .. BattleConfirmFocus.Screens,
        SaveSlotFocus.Load,
        SaveSlotFocus.Save,
    ];
}
