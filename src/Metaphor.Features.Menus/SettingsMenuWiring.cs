using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Wires the mod's settings menu, the help key and the first-launch setup for <see cref="MenusModule"/>.</summary>
internal static class SettingsMenuWiring
{
    /// <summary>Whether F2 lists the read-only key rows. Off (#1174, decision 7): "Hear the key list" says them instead,
    /// until F2 can change keys (#1166). Set it to true to show them again.</summary>
    private const bool ShowKeyRows = false;

    // The mod's settings menu (#754) and the help key (#868), while tested, after the mark key: the help first, so it
    // answers in the menu too, then the menu, which keeps each read from every later control and, through the input
    // block, from the game while it's open. Both speak straight to speech, not through the reader switch, so they
    // work with the reader off. Their chord's triggers are held back while either is on (#754). The first-launch
    // setup (#876) takes each read before both, while tested, so any key that reaches it and isn't an answer skips it
    // (the mark key, added earlier, still works while it asks); its row in the
    // menu runs it again. Returns the help, which the menus' keys on opening say from (#1029), and the first-time tips'
    // store, whose "Replay tips" row is in the menu (#1109).
    internal static (KeyHelp Help, TipStore Tips) Register(FeatureContext context)
    {
        var settings = context.Settings;
        context.AddKeys(MenuKeys.All);
        var menuKeys = settings.Live(SettingsMenuBindings.From);
        var editor = new SettingsEditor(context.SettingsStore, settings);
        var tips = context.Tips;
        // A tip is heard once spoken in full where the backend can tell (#1109), polled on each input read.
        context.AddControls(new TipTicks(tips));
        var tipRow = new ReplayTipsRow(tips, context.Output(MenusFeature.SettingsMenu).Now);
        // Read when the row runs, so the keys the menu hides (#1174) are said all the same.
        var keyRows = SettingsMenu.KeyRows(context.Keys);
        var keyListRow = new KeyListRow(keyRows, () => settings.Current, context.Output(MenusFeature.SettingsMenu).Now);
        var setup = new FirstLaunchSetup(
            TitleMenuFocus.Screen, () => settings.Current, editor.Set,
            context.Output(MenusFeature.FirstLaunchSetup).Now,
            () => settings.Current.IsOn(MenusFeature.FirstLaunchSetup));
        context.Screens.Observe(setup);
        IReadOnlyList<PlayerSetting> setupRows = [setup.Row()];
        SoundBank? loadedBank = null;
        var soundLibrary = new SoundLibrary(
            context.Output(MenusFeature.SoundLibrary).Cues,
            () => loadedBank ??= SoundBank.Load(
                Path.Combine(context.ModFolder, "data", "sounds"),
                problem => context.Log?.MenuNote("sound library: " + problem)));
        var libraryRows = soundLibrary.Rows();
        var settingsMenu = new SettingsMenu(
            () =>
            {
                var rows = PlayerSettings.Rows(
                    settings.Catalogue, ShowKeyRows ? keyRows : [], feature => feature is MenusFeature.SettingsMenu);
                // The Preset row reads the rows, so it is made from them (#1174).
                return [.. rows, tipRow, keyListRow, new PresetRow(rows)];
            },
            () => settings.Current, editor.Set, context.Output(MenusFeature.SettingsMenu).Now,
            menuKeys, settings.Live(now => MenuBindings.From(now, 0, 0)),
            () => settings.Current.IsOn(MenusFeature.SettingsMenu),
            // Opening the menu is a first focus on its first row (#1082); moving between rows is not.
            new PositionSpeech(() => settings.Current).Say)
        {
            // A preset's keys go in one write (#1198).
            SaveAll = editor.SetAll,
            // The layout line on opening, while tested (#927).
            SayIntro = () => settings.Current.IsOn(MenusFeature.SettingsMenuIntro),
            // The game's volume lowered while open, through Windows' per-app volume, while tested (#927).
            QuietGame = () => settings.Current.IsOn(MenusFeature.SettingsMenuQuietGame),
            Volume = context.GameVolume,
            // The sound library section (#906, #651), while tested.
            // Then the setup's row, while tested (#876).
            ExtraRows = () => [
                .. settings.Current.IsOn(MenusFeature.SoundLibrary) ? libraryRows : [],
                .. settings.Current.IsOn(MenusFeature.FirstLaunchSetup) ? setupRows : []],
            QuietPreview = soundLibrary.Quiet,
            // Sections by task, Start first, advanced rows while shown (#1174).
            Layout = rows => SettingsLayout.Arrange(rows, SettingsMenuLevel.Shown(settings.Current)),
            Opened = () => tips.Say(SettingsMenu.TipId, SettingsMenu.TipText, context.Output(MenusFeature.SettingsMenu).Now),
        };
        var menuOpen = ShoulderTaps.MenuOpen(context.Screens, context.Cursors);
        var battle = context.BattleScene;
        var help = new KeyHelp(
            context.Keys, () => settings.Current, context.Output(MenusFeature.KeyHelp).Now, menuKeys,
            () => settingsMenu.IsOpen
                ? KeyPlaces.SettingsMenu
                : (menuOpen() ? KeyPlaces.Menu : KeyPlaces.None) | (battle.InBattle() ? KeyPlaces.Battle : KeyPlaces.None));
        context.AddControls(settings.Input(MenusFeature.FirstLaunchSetup, setup));
        context.AddControls(settings.Input(MenusFeature.KeyHelp, help));
        context.AddControls(settings.Input(MenusFeature.SettingsMenu, settingsMenu));
        context.Provide<IInputBlock>(new EitherInputBlock(settingsMenu, setup));
        context.AddShoulderHold(() =>
            settings.Current.IsOn(MenusFeature.SettingsMenu) || settings.Current.IsOn(MenusFeature.KeyHelp)
                ? menuKeys().ChordButtons & ShoulderTaps.Holdable
                : 0);
        return (help, tips);
    }
}
