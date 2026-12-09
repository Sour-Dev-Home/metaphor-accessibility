using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

// #1397, finding 8: the settings pages are named, each owning its row, class and screen, not picked by position.
public class SettingsPagesTests
{
    [Theory]
    [InlineData("?$ConfigMenuChoicePcT@$0HG@@ope@ui@app", 0, "System settings")]
    [InlineData("?$ConfigMenuChoicePcT@$0HH@@ope@ui@app", 1, "Sound settings")]
    [InlineData("?$ConfigMenuChoicePcT@$0HI@@ope@ui@app", 2, "Graphics settings")]
    [InlineData("?$ConfigMenuChoicePcT@$0HJ@@ope@ui@app", 3, "Display settings")]
    public void APageClassNamesItsRowAndScreen(string screenClass, int row, string name)
    {
        var page = SettingsPages.Of(screenClass);

        Assert.NotNull(page);
        Assert.Equal(row, page.Row);
        Assert.Equal(new Screen(name, screenClass), page.Screen);
        Assert.Same(page, SettingsPages.Of(page.Screen));
    }

    [Fact]
    public void TheNamedPagesAreTheListsFirstFourRowsInOrder()
    {
        Assert.Equal(
            [SettingsPages.SystemPage, SettingsPages.SoundPage, SettingsPages.GraphicsPage, SettingsPages.DisplayPage],
            SettingsPages.All);
        Assert.Equal([0, 1, 2, 3], SettingsPages.All.Select(page => page.Row));
        Assert.Equal(SettingsPages.All.Select(page => page.Screen.ScreenClass), SettingsPages.Classes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(SettingsPages.KeyConfigClass)]
    [InlineData("TitleChoice@ope@ui@app")]
    public void AnotherClassIsNoPage(string? screenClass)
    {
        Assert.Null(SettingsPages.Of(screenClass));
        Assert.False(SettingsPages.IsPage(screenClass));
    }

    [Fact]
    public void AScreenOfAnotherNameOnAPageClassIsNoPage()
    {
        Assert.Null(SettingsPages.Of(new Screen("Something else", SettingsPages.SystemPage.Screen.ScreenClass)));
    }
}
