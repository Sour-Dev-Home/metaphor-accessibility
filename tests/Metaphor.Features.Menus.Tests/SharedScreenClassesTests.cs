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
}
