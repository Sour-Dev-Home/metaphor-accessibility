using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#1086: typed text reaches the game as character messages, past the keyboard read, so the settings menu
/// keeps them from the game while it is open, as it keeps every key.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsMenuTextInputTests
{
    private const int F2 = 0x71;
    private const int Escape = 0x1B;
    private const int W = 0x57;
    private const int WmChar = 0x102;

    private sealed class NoGame : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }

    [Fact]
    public void WithF2OpenOnTheNameEntryATypedCharacterDoesNotReachTheGame()
    {
        var settings = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
        var menu = new SettingsMenu(
            () => [.. PlayerSettings.GeneralSettings], () => settings.Current, (_, _) => true,
            new RecordingAnnouncer(), () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true,
            _ => true)
        {
            MillisecondsNow = () => Environment.TickCount64,
        };
        // The name entry is up: typing keys reach the game, not the controls (#807).
        var frame = new InputFrame(new NoGame(), new MenuScreens([]), [menu], null, null, null, () => true, block: menu);
        Assert.True(frame.PassesWindowMessage(WmChar));

        frame.Keys([F2]);
        frame.Keys([]);

        Assert.True(menu.IsOpen);
        Assert.False(frame.PassesWindowMessage(WmChar));
        Assert.Empty(frame.Keys([W]).Keys);
        frame.Keys([]);
        frame.Keys([Escape]);
        frame.Keys([]);
        Assert.False(menu.IsOpen);
        Assert.True(frame.PassesWindowMessage(WmChar));
    }
}
