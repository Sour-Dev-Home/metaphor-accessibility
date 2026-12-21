using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The classes the menus screens and Core's cursor catalogue both name come from one constant (#1397).</summary>
[Trait("Category", "Unit")]
public sealed class SharedScreenClassesTests
{
    [Fact]
    public void TheYesNoDialogScreenUsesTheCataloguesClass() =>
        Assert.Equal(CursorScreens.YesNoDialogClass, YesNoDialogFocus.Screen.ScreenClass);

    [Fact]
    public void TheBrightnessScreenUsesTheCataloguesClassAndRule()
    {
        Assert.Contains(SettingsFocus.Screens, screen => screen.ScreenClass == CursorScreens.BrightnessClass);
        Assert.Equal(CursorScreenId.Brightness, CursorScreens.Of(CursorScreens.BrightnessClass, null).Id);
    }

    // Each spoken screen the catalogue has a rule for, and that rule (#1397's survey, item 1).
    public static TheoryData<string, CursorScreenId> CatalogueScreens => new()
    {
        { TitleMenuFocus.Screen.ScreenClass, CursorScreenId.Title },
        { ItemFocus.List.ScreenClass, CursorScreenId.CampItems },
        { CalendarFocus.Screen.ScreenClass, CursorScreenId.Calendar },
        { EquipmentFocus.Items.ScreenClass, CursorScreenId.EquipItems },
        { EquipmentFocus.Swap.ScreenClass, CursorScreenId.EquipSwapMembers },
        { ShopFocus.List.ScreenClass, CursorScreenId.Shop },
        { BattleListFocus.ItemList.ScreenClass, CursorScreenId.BattleItems },
    };

    [Theory]
    [MemberData(nameof(CatalogueScreens))]
    public void ASpokenScreenWithARuleIsOnThatRule(string screenClass, CursorScreenId id) =>
        Assert.Equal(id, CursorScreens.Of(screenClass, null).Id);

    // Every known screen the catalogue has a rule for, by class: the mapping the focuses' CursorScreenId checks rely on
    // (#1397). A rule added or dropped for a known screen fails here first.
    private static readonly Dictionary<string, CursorScreenId> KnownWithRules = new(StringComparer.Ordinal)
    {
        [TitleMenuFocus.Screen.ScreenClass] = CursorScreenId.Title,
        [TutorialListFocus.Screen.ScreenClass] = CursorScreenId.TutorialList,
        [TutorialListFocus.QuickScreen.ScreenClass] = CursorScreenId.TutorialList,
        [MemorandumListFocus.Screen.ScreenClass] = CursorScreenId.MemorandumList,
        [MemorandumEntryFocus.Screen.ScreenClass] = CursorScreenId.MemorandumEntry,
        [BountyCounterFocus.Screen.ScreenClass] = CursorScreenId.BountyCounter,
        [LevelUpFocus.Screen.ScreenClass] = CursorScreenId.LevelUp,
        [StatusPointsFocus.Screen.ScreenClass] = CursorScreenId.LevelUp,
        [EquipArchetypeFocus.Screen.ScreenClass] = CursorScreenId.EquipArchetypes,
        [ItemArchetypeFocus.Screen.ScreenClass] = CursorScreenId.ItemArchetypes,
        [ShopFocus.List.ScreenClass] = CursorScreenId.Shop,
        [FollowerAbilityFocus.Screen.ScreenClass] = CursorScreenId.FollowerAbilities,
        [AkademeiaMenuFocus.Screen.ScreenClass] = CursorScreenId.AkademeiaMenu,
        [UnknownScreenFocus.DialogueChoice.ScreenClass] = CursorScreenId.TalkChoice,
        [YesNoDialogFocus.Screen.ScreenClass] = CursorScreenId.SystemChoice,
        [PrepScreenFocus.Screen.ScreenClass] = CursorScreenId.Prep,
        [RecruitmentMenuFocus.Screen.ScreenClass] = CursorScreenId.Recruitment,
        [CookingFocus.Screen.ScreenClass] = CursorScreenId.Cooking,
        [BattleListFocus.PartySynthesisList.ScreenClass] = CursorScreenId.PartySynthesis,
        [ShopAppraisalFocus.Screen.ScreenClass] = CursorScreenId.ShopAppraisal,
        [ShopEquipPickFocus.Screen.ScreenClass] = CursorScreenId.ShopEquipPick,
        [SkillInheritFocus.Characters.ScreenClass] = CursorScreenId.InheritCharacters,
        [SkillInheritFocus.Slots.ScreenClass] = CursorScreenId.InheritSlots,
        [SkillInheritFocus.Skills.ScreenClass] = CursorScreenId.InheritSkills,
        [ShopPurifyFocus.Screen.ScreenClass] = CursorScreenId.ShopPurify,
        [ShopResultsFocus.Screen.ScreenClass] = CursorScreenId.ShopResults,
        [CookingQuantityFocus.Screen.ScreenClass] = CursorScreenId.CookingQuantity,
        [SettingsPages.SystemPage.Screen.ScreenClass] = CursorScreenId.SettingsPage,
        [SettingsPages.SoundPage.Screen.ScreenClass] = CursorScreenId.SettingsPage,
        [SettingsPages.GraphicsPage.Screen.ScreenClass] = CursorScreenId.SettingsPage,
        [SettingsPages.DisplayPage.Screen.ScreenClass] = CursorScreenId.SettingsPage,
        [SettingsPages.KeyConfigClass] = CursorScreenId.KeyConfig,
        [CursorScreens.BrightnessClass] = CursorScreenId.Brightness,
        [CursorScreens.TitleBrightnessClass] = CursorScreenId.Brightness,
        [ItemFocus.List.ScreenClass] = CursorScreenId.CampItems,
        [CalendarFocus.Screen.ScreenClass] = CursorScreenId.Calendar,
        [EquipmentFocus.Items.ScreenClass] = CursorScreenId.EquipItems,
        [EquipmentFocus.Swap.ScreenClass] = CursorScreenId.EquipSwapMembers,
        [BattleListFocus.ItemList.ScreenClass] = CursorScreenId.BattleItems,
        // No reads: the field asks whether a talk opened the shop (#1969).
        [ShopFocus.Top.ScreenClass] = CursorScreenId.ShopMenu,
        // The mod's own names (#1397, decision 1), rules with no reads.
        [SaveSlotFocus.Load.ScreenClass] = CursorScreenId.LoadSlots,
        [SaveSlotFocus.Save.ScreenClass] = CursorScreenId.SaveSlots,
        [NewSkillFocus.Screen.ScreenClass] = CursorScreenId.SkillGet,
        [SpecialExperimentsFocus.Top.ScreenClass] = CursorScreenId.ExperimentTop,
        [SpecialExperimentsFocus.Masks.ScreenClass] = CursorScreenId.ExperimentRecipes,
        [SpecialExperimentsFocus.Vessels.ScreenClass] = CursorScreenId.ExperimentRecipes,
        [ExperimentCountFocus.Screen.ScreenClass] = CursorScreenId.ExperimentCount,
    };

    [Fact]
    public void EachKnownScreenIsOnItsRuleOrOnNone()
    {
        var onRules = KnownScreens.All
            .Select(screen => (screen.ScreenClass, Id: CursorScreens.IdOf(screen.ScreenClass)))
            .Where(known => known.Id != CursorScreenId.Other)
            .Distinct()
            .ToDictionary(known => known.ScreenClass, known => known.Id, StringComparer.Ordinal);

        Assert.Equal(KnownWithRules.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            onRules.OrderBy(pair => pair.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void TheShopQuantityBoxAndTheArchetypeDetailsAreOnTheirRules()
    {
        Assert.Equal(CursorScreenId.ShopQuantity, CursorScreens.IdOf(ShopRows.QuantityClass));
        Assert.Equal(CursorScreenId.ArchetypeDetails, CursorScreens.IdOf(CursorScreens.AcademiaDetailsClass));
    }
}
