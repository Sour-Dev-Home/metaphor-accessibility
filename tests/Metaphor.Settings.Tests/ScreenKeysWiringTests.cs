using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The screen keys key (#1029) composed as the mod composes it: the shop registers after it, so the key finds
/// the shop's Sell or Buy mode at each press.</summary>
[Trait("Category", "Unit")]
public sealed class ScreenKeysWiringTests
{
    private const int F11 = 0x7A;

    private readonly RecordingAnnouncer announcer = new();

    // The tips are heard already: saying one writes the settings file, which these tests have none of.
    private (ComposedMod Composed, InputFrame Frame) Compose()
    {
        var tips = string.Join(", ", new[] { "menu-keys", TravelMapList.TipId, WorldMapTip.Id }.Select(id => $"\"{id}\""));
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{ \"tipsHeard\": [" + tips + "], \"speech\": { \"screenKeysOnOpen\": false } }");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(), new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(),
            settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Screens.MenusRead(open: true);
        return (composed, new InputFrame(new Game(), composed.Screens, [.. composed.Context.Controls], null, null, null));
    }

    private static void Row(ComposedMod composed, string screenClass, int index, long manager) =>
        composed.Cursors.Handled(new CursorInput(manager, ClassRva: 0x100, 0x1, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, Count: 4));

    private string SaidForF11(InputFrame frame)
    {
        Assert.Empty(frame.Keys([F11]).Keys);
        frame.Keys([]);
        return announcer.Said[^1].Text;
    }

    // The top menu's second row is Sell: its list says Select; from Buy, the first row, it doesn't.
    [Fact]
    public void TheShopsListSaysTheSellListsKeysOnlyWhenOpenedFromSell()
    {
        var (composed, frame) = Compose();

        Row(composed, CursorScreens.ShopMenuClass, 1, 0xa0);
        Row(composed, ShopRows.ScreenClass, 0, 0xb0);
        Assert.StartsWith("Game keys on the shop's Sell list.", SaidForF11(frame));

        Row(composed, CursorScreens.ShopMenuClass, 0, 0xa0);
        Row(composed, ShopRows.ScreenClass, 0, 0xc0);
        Assert.StartsWith("Game keys on the shop's list.", SaidForF11(frame));
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => true;
    }
}
