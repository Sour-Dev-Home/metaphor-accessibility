using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Wires the mod's settings menu, the help key and the first-launch setup for <see cref="MenusModule"/>.</summary>
internal static class SettingsMenuWiring
{
    // The mod's settings menu (#754) and the help key (#868), while tested, after the mark key: the help first, so it
    // answers in the menu too, then the menu, which keeps each read from every later control and, through the input
    // block, from the game while it's open. Both speak straight to speech, not through the reader switch, so they
    // work with the reader off. Their chord's triggers are held back while either is on (#754). The first-launch
    // setup (#876) takes each read before both, while tested, so any key that reaches it and isn't an answer skips it
    // (the mark key, added earlier, still works while it asks); its row in the
    // menu runs it again. Returns the help, which the menus' keys on opening say from (#1029), and the first-time tips'
    // store, whose "Replay tips" row is in the menu (#1109).
    internal static (KeyHelp Help, TipStore Tips, SettingsMenu Menu) Register(FeatureContext context)
    {
        var settings = context.Settings;
        context.AddKeys(MenuKeys.All);
        var menuKeys = settings.Live(SettingsMenuBindings.From);
        var editor = new SettingsEditor(context.SettingsStore, settings);
        var tips = context.Tips;
        // A tip is heard once spoken in full where the backend can tell (#1109), polled on each input read.
        context.AddControls(new TipTicks(tips));
        var tipRow = new ReplayTipsRow(tips, context.Output(MenusFeature.SettingsMenu).Now);
        var whatsNewRow = new WhatsNewRow(
            WhatsNewFile.Embedded(), () => settings.Current, () => context.LastDevice.Known,
            context.Output(MenusFeature.SettingsMenu).Now);
        // Read when the row runs, so the keys the menu hides (#1174) are said all the same.
        var keyRows = SettingsMenu.KeyRows(context.Keys);
        var keyListRow = new KeyListRow(keyRows, () => settings.Current, context.Output(MenusFeature.SettingsMenu).Now);
        var setup = new FirstLaunchSetup(
            TitleMenuFocus.Screen, () => settings.Current, editor.Set,
            context.Output(MenusFeature.FirstLaunchSetup).Now,
            () => settings.Current.IsOn(MenusFeature.FirstLaunchSetup))
        {
            MillisecondsNow = context.Clock,
        };
        context.Screens.Observe(setup);
        IReadOnlyList<PlayerSetting> setupRows = [setup.Row()];
        SoundBank? loadedBank = null;
        var soundLibrary = new SoundLibrary(
            context.Output(MenusFeature.SoundLibrary).Cues,
            () => loadedBank ??= SoundBank.Load(
                Path.Combine(context.ModFolder, "data", "sounds"),
                problem => context.Log?.MenuNote("sound library: " + problem)),
            // What the field plays under the settings now (#2067), provided by the field after this module is wired.
            context.Find<INavSoundSource>,
            () => settings.Current,
            settings.Catalogue);
        // The rumble rows after the sounds (#2288), on the library's own rumble.
        IReadOnlyList<PlayerSetting> libraryRows =
            [.. soundLibrary.Rows(), .. new RumbleRows(context.Output(MenusFeature.SoundLibrary).Rumble).Rows()];
        KeyRebinding? rebinding = null;
        var settingsMenu = new SettingsMenu(
            () =>
            {
                // The read-only key rows stay out (#1174, decision 7): "Hear the key list" says them, and the
                // changeable rows below come in with "Change keys in F2" (#1166).
                var rows = PlayerSettings.Rows(
                    settings.Catalogue, [], feature => feature is MenusFeature.SettingsMenu);
                // The Preset row reads the rows, so it is made from them (#1174).
                return [.. rows, tipRow, whatsNewRow, keyListRow, new PresetRow(rows)];
            },
            () => settings.Current, editor.Set, context.Output(MenusFeature.SettingsMenu).Now,
            menuKeys, settings.Live(now => MenuBindings.From(now, 0, 0)),
            () => settings.Current.IsOn(MenusFeature.SettingsMenu),
            // Opening the menu is a first focus on its first row (#1082); moving between rows is not.
            new PositionSpeech(() => settings.Current).Say)
        {
            MillisecondsNow = context.Clock,
            // A preset's keys go in one write (#1198).
            SaveAll = editor.SetAll,
            Device = () => context.LastDevice.Known,
            // The layout line on opening, while tested (#927).
            SayIntro = () => settings.Current.IsOn(SettingsMenuFeature.SettingsMenuIntro),
            // The game's volume lowered while open, through Windows' per-app volume, while tested (#927).
            QuietGame = () => settings.Current.IsOn(SettingsMenuFeature.SettingsMenuQuietGame),
            Volume = context.GameVolume,
            // The sound library section (#906, #651), while tested.
            // Then the setup's row, while tested (#876).
            // Then the key rows, while tested (#1166), made at the first opening, when every module has listed its keys.
            ExtraRows = () => [
                .. settings.Current.IsOn(MenusFeature.SoundLibrary) ? libraryRows : [],
                .. settings.Current.IsOn(MenusFeature.FirstLaunchSetup) ? setupRows : [],
                .. settings.Current.IsOn(SettingsMenuFeature.KeyRebinding)
                    ? (rebinding ??= new KeyRebinding(
                        context.Keys, [MenuKeys.SettingsKey], context.KeyName, context.BoundKeys)
                    {
                        ClashTold = (bound, code) => tips.Remember(GameKeyClashNotice.IdOf(bound, code)),
                    }).Rows
                    : []],
            QuietPreview = soundLibrary.Quiet,
            // Sections by task, Start first, advanced rows while shown (#1174).
            Layout = rows => SettingsLayout.Arrange(rows, SettingsMenuLevel.Shown(settings.Current)),
            Opened = () =>
            {
                var say = context.Output(MenusFeature.SettingsMenu).Now;
                tips.Say(SettingsMenu.TipId, SettingsMenu.TipText, say, fits: () => context.Find<SettingsMenu>()?.OpenNow != false);
                // A saved choice that differs from a recommended new default is told once, never changed (#1662).
                foreach (var choice in settings.Catalogue.Choices)
                {
                    if (settings.Current.DefaultChange(choice) is var (id, note))
                    {
                        tips.Say(id, note, say);
                    }
                }
            },
        };
        var menuOpen = ShoulderTaps.MenuOpen(context.Screens, context.Cursors);
        var battle = context.BattleScene;
        var help = new KeyHelp(
            context.Keys, () => settings.Current, context.Output(MenusFeature.KeyHelp).Now, menuKeys,
            () => settingsMenu.IsOpen
                ? KeyPlaces.SettingsMenu
                : (menuOpen() ? KeyPlaces.Menu : KeyPlaces.None) | (battle.InBattle() ? KeyPlaces.Battle : KeyPlaces.None));
        context.AddControls(settings.Input(MenusFeature.FirstLaunchSetup, setup));
        // The help as a list (#2074), while tested, before the help key, whose one line answers when the list can't open.
        var list = KeyHelpListWiring.Register(context, help, settingsMenu, menuKeys);
        // The help leaves each read to the menu while a key row waits (#1166), so F1 can be bound.
        context.AddControls(settings.Input(MenusFeature.KeyHelp, new RebindingPause(help, () => settingsMenu.TakesEveryKey)));
        // The screen keys (#1029) ask the help where the player is, and work in the settings menu as it does.
        ScreenKeysWiring.Register(context, help, settingsMenu);
        context.AddControls(settings.Input(MenusFeature.SettingsMenu, settingsMenu));
        // The test of every spoken description reads the menu's rows from it (#2068).
        context.Provide(settingsMenu);
        // The blocks later features add (#2160, a held movie) are asked too.
        context.Provide<IInputBlock>(new EitherInputBlock(settingsMenu, setup, list, context.InputBlocks));
        // The field paused while the menu is open in free roam (#955, Arcana's idea), while tested; the hook layer
        // runs it on each field frame. Without the field's free-roam read it never pauses.
        var freeRoam = context.Find<FreeRoamNow>();
        context.Provide(new SettingsFieldPause(() =>
            settings.Current.IsOn(SettingsMenuFeature.FieldPauseInSettings) && settingsMenu.IsOpen &&
            freeRoam is not null && freeRoam.Read(), context.Log is { } pauseLog ? pauseLog.MenuNote : null));
        // A clash the player made with the game's keys is said once, in a quiet moment on the field (#1207, #2530); never
        // without the read of the controls, which alone tells one. Free roam isn't enough: the game holds the controls in
        // some scenes that still read as it (FieldControlNow).
        if (context.Find<FieldControlNow>() is { } control)
        {
            var clashes = new GameKeyClashNotice(
                () => context.Keys, () => settings.Current, context.BoundKeys, context.KeyName, tips,
                context.Output(MenusFeature.SettingsMenu, SettingsMenuFeature.KeyRebinding).Through(context.Reader),
                () => context.Reader.IsOn && !settingsMenu.IsOpen && !setup.IsRunning && !list.IsOpen &&
                    control.InControl(),
                () => context.SpeechProgress.IsSpeaking() is true, context.Clock);
            context.AddControls(settings.Input(SettingsMenuFeature.KeyRebinding, new EveryKeysRead(clashes.Poll)));
        }
        // The mod's field sounds quiet while it is open (#1446); the field's free-roam gate reads it.
        context.Provide(new SettingsMenuQuietNow(() => SettingsMenuQuiet.Wanted(settings.Current, settingsMenu.IsOpen)));
        context.AddShoulderHold(() =>
            settings.Current.IsOn(MenusFeature.SettingsMenu) || settings.Current.IsOn(MenusFeature.KeyHelp)
                ? menuKeys().ChordButtons & ShoulderTaps.Holdable
                : 0);
        return (help, tips, settingsMenu);
    }
}
