using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Wires the key list (#2074) beside the help key. The screens and the field's reads it asks register after it,
/// so each is found when it is asked.</summary>
public static class KeyHelpListWiring
{
    /// <summary>The first-time tip for the list's own keys, on the keyboard.</summary>
    public const string KeyboardTipId = "key-list:keys";

    /// <summary>The same on the pad.</summary>
    public const string PadTipId = "key-list:pad";

    // The dungeon's kind of mission (FeatureContext.MissionKind).
    private const int DungeonMission = 2;

    internal static KeyHelpList Register(
        FeatureContext context, KeyHelp help, SettingsMenu settingsMenu, Func<SettingsMenuBindings> bindings)
    {
        var settings = context.Settings;
        var pages = new KeyListPages(
            context.Keys, () => settings.Current, help,
            () => context.Find<TravelMapList>()?.IsUp == true ? KeyListContext.TravelMap
                : context.Find<ArchetypeTreeList>()?.IsUp == true ? KeyListContext.ArchetypeTree
                : context.Find<NameEntrySpeech>()?.OnScreen() == true ? KeyListContext.NameEntry : null,
            () => context.MissionKind() == DungeonMission);
        var say = context.Output(MenusFeature.KeyHelpList).Now;
        // The player's own chords for the help key (#1188), which reach the list raw while it keeps the pad.
        var chords = new Lazy<PadChordAction?>(
            () => PadChords.Of(context.Keys).FirstOrDefault(action => action.Key == MenuKeys.Help));
        IReadOnlyList<int> Chords() => settings.Current.IsOn(SettingsMenuFeature.KeyRebinding)
            ? chords.Value?.Set(settings.Current) ?? [] : [];
        KeyHelpList? opened = null;
        var list = new KeyHelpList(
            pages.Page, () => Moment(context, help), say, bindings,
            () => settings.Current.IsOn(MenusFeature.KeyHelpList) && settings.Current.IsOn(MenusFeature.KeyHelp))
        {
            MillisecondsNow = context.Clock,
            // An own chord of a help key with no pad binding comes as the key (PadChordAliases). Only then is the last
            // device asked, as the game's own value for it can lag the press.
            Device = () => Chords().Count > 0 && chords.Value?.Pad(settings.Current) == 0
                ? context.LastDevice.Current : InputDevice.Keyboard,
            Cancel = () => context.BoundKeys.Pad(GameActions.Cancel),
            OwnChords = Chords,
            Positions = new PositionSpeech(() => settings.Current).Say,
            Opened = device =>
            {
                var (id, text) = Tip(device, context.BoundKeys.Pad(GameActions.Cancel));
                context.Tips.Say(id, text, say, fits: () => opened?.OpenNow != false);
            },
            Failed = kind => context.Report?.Note($"key list: closed on {kind}"),
        };
        opened = list;
        // As the help key, it leaves each read to the settings menu while a key row waits (#1166).
        context.AddControls(settings.Input(
            MenusFeature.KeyHelpList, new RebindingPause(list, () => settingsMenu.TakesEveryKey)));
        return list;
    }

    // The first-time tip for the list's own keys, one for each device.
    private static (string Id, string Text) Tip(InputDevice device, int cancel) => device == InputDevice.Keyboard
        ? (KeyboardTipId, "In the key list, Up and Down move one action at a time, and Escape closes it.")
        : (PadTipId, "In the key list, D-pad Up and Down move one action at a time, and " +
            $"{(cancel == 0 ? null : BindingNames.SpokenButtons(cancel)) ?? "B"} closes it.");

    private static KeyListMoment Moment(FeatureContext context, KeyHelp help)
    {
        var where = help.Where();
        if (where.HasFlag(KeyPlaces.Battle))
        {
            // A battle's own lists read as a menu for a moment after they close (ShoulderTaps.MenuOpen).
            where &= ~KeyPlaces.Menu;
        }
        var field = context.Find<FieldControlNow>();
        return new(
            where, context.Screens.CurrentClass, field?.InControl() == true, field?.MapId(),
            context.Find<TimedRunNow>()?.Read() == true);
    }
}
