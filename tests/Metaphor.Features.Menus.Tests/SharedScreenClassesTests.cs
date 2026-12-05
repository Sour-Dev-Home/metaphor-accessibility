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
}
