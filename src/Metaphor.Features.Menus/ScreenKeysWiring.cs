using Metaphor.Core.Features;

namespace Metaphor.Features.Menus;

/// <summary>Wires the screen keys key and its on-open line (#1029) beside the help key, whose places and mod keys they
/// use. The name entry, the travel map and the shop register after this, so each is found when the key is pressed.
/// </summary>
internal static class ScreenKeysWiring
{
    internal static void Register(FeatureContext context, KeyHelp help, SettingsMenu settingsMenu)
    {
        var settings = context.Settings;
        var screens = context.Screens;
        var entries = ScreenKeys.ChapterOne(
            context.Find<NameEntrySpeech>, context.Find<TravelMapList>, () => screens.CurrentClass,
            context.Cursors.CalledRecently, () => context.Find<ArchetypeTreeList>()?.TakesInput == true,
            () => context.Find<ShopFocus>()?.Selling == true);
        var screenKeys = new ScreenKeys(
            help, entries, context.BoundKeys, context.Output(MenusFeature.ScreenKeys).Now,
            () => MenuKeys.ScreenKeysKey.From(settings.Current), () => MenuKeys.ChordButtons.From(settings.Current),
            () => MenuKeys.ScreenKeysButton.From(settings.Current),
            () => MenuKeys.ScreenKeysSecondKey.From(settings.Current));
        // As the help key, it leaves each read to the menu while a key row waits (#1166), so F11 can be bound.
        context.AddControls(settings.Input(
            MenusFeature.ScreenKeys, new RebindingPause(screenKeys, () => settingsMenu.TakesEveryKey)));
        screens.Observe(new ScreenKeysOnOpen(
            () => screenKeys.GameTip(context.LastDevice.Known),
            context.Output(MenusFeature.ScreenKeysOnOpen).Through(context.Reader),
            () => screens.MenusOpen, TitleMenuFocus.Screen, context.Tips,
            // Nothing leaves a screen shown outside the menus, such as a yes/no dialog: its cursor going quiet tells it
            // closed, as far as we know (CursorEvents.CalledRecently, #247).
            shown => screens.CurrentClass == shown.ScreenClass
                && !(shown.Screen?.OutsideMenus == true && context.Cursors.WentQuiet(shown.ScreenClass))));
    }
}
