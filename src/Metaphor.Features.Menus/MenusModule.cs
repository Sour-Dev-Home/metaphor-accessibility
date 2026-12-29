using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The menus project's wiring and settings (#784, ADR 0022): the menu screens' focus (#94, #97, #211), their
/// controls (#214), the battle lists (#247), the tutorial pop-ups (#118), the travel map (#545), the place names (#586)
/// and the mark key (#597). It registers first, so its controls take each input read first (the mark key, then the
/// menus) and its observers hear each event before the dialogue's. The camp screens' wiring is
/// <see cref="CampScreensWiring"/> (#1429).</summary>
public sealed class MenusModule : IFeatureModule
{
    // The positions setting (#664) is Core's, shared with the dialogue's choices; the menus list it, since they own the
    // settings pages it mostly acts on. So is the speech policy (#1326), which every project's speech goes through.
    public IEnumerable<Enum> Settings =>
        Enum.GetValues<MenusFeature>().Select(feature => (Enum)feature)
            .Concat(Enum.GetValues<CampMenusFeature>().Select(feature => (Enum)feature))
            .Concat(Enum.GetValues<SettingsMenuFeature>().Select(feature => (Enum)feature))
            .Concat(Enum.GetValues<SpeechPolicySetting>().Select(setting => (Enum)setting));

    /// <summary>The positions level (#664), which every project's lists and choices read, and the settings menu's
    /// advanced level (#1174).</summary>
    public IEnumerable<SettingChoice> Choices => [SpokenChoices.Positions, SettingsMenuLevel.Advanced];

    // Core's sliders that no one feature owns: the shoulder tap length (the field's and the battle's chords) and the
    // one-shot sounds' volume (hits and the mark sound).
    public IEnumerable<SliderLimit> Limits => [ShoulderTapLimits.TapLength, CueVolumes.Other];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Settings;
        var reader = context.Reader;
        var library = context.Library;
        var cleaner = context.Cleaner;
        var screens = context.Screens;
        var events = context.Events;
        var serials = context.Serials;
        var log = context.Log;
        // Watch every module's listed keys for duplicate bindings at startup and reload (#755).
        settings.WatchKeys(context.Keys);
        // The mark key (#597) takes each read first, on every screen: its toggle and binding read live, and the pad chord (#1167)
        // too. None unless the report log is open.
        // It leaves each read to the settings menu while a key row there waits for a new key (#1166), so F8 can be bound;
        // the menu is made after it, so it is asked through settingsMenu.
        SettingsMenu? settingsMenu = null;
        // Dev mode only: playthrough events for the field's trail (#1586), F7's interesting mark among them.
        var happenings = PlaythroughEvents.In(context);
        if (context.Report is { } report)
        {
            context.AddControls(new RebindingPause(
                new MarkKey(() => settings.Current, context.Output(MenusFeature.MarkKey).Cues, report, context.Clock)
                {
                    Interesting = happenings is null ? null : () => happenings.Raise(new("f7")),
                    Speech = context.Output(MenusFeature.MarkKey).Now,
                },
                () => settingsMenu?.TakesEveryKey == true));
            // The chord's held buttons stay from the game while it forms (#1721), so its last button never reaches it.
            context.AddShoulderHold(() => settings.Current.IsOn(MenusFeature.MarkKey)
                ? settings.Current.Binding("report", "markButtons", MarkKey.DefaultButtons) & ShoulderTaps.Holdable
                : 0);
        }
        var (help, tips, menu) = SettingsMenuWiring.Register(context);
        settingsMenu = menu;
        // Opt-in controller speech stop (#1036), after the settings menu so its own keys and close aren't cut off, and
        // before downstream controls so whatever the press opens speaks after the stop.
        context.AddControls(settings.Input(
            MenusFeature.PadSpeechStop,
            new PadSpeechStop(
                context.Stoppable.StopBeforeNextLine,
                () => ShoulderTaps.Shoulders | HeldModifiers(context.ShoulderHolds))));
        // The cutscene skip menu opens on Start or Escape with the UI sound 4 (#809), while tested.
        bool SkipOn() => settings.Current.IsOn(MenusFeature.SkipSceneQuestion);
        var skipQuestion = new SkipSceneQuestion(context.Output(MenusFeature.SkipSceneQuestion).Through(reader),
            context.LastDevice, context.Clock, SkipOn)
        {
            KeyNames = context.BoundKeys,
        };
        context.AddControls(skipQuestion);
        context.GameCues.Observe(skipQuestion, SkipOn);
        // A mouse click opens it with no press, but the movie's pause comes with the cue either way (#1540).
        context.MoviePauseCalls.Observe(skipQuestion, SkipOn);
        // Menus speak through the reader (#214), and their controls toggle it with the dialogue's binding.
        // Its focus lines are kept for the repeat binding to say again (#1305).
        var focusedRow = new FocusedRowMemory();
        var menuSpeech = focusedRow.Tap(context.Output(MenusFeature.Menus).Through(reader));
        screens.Observe(focusedRow);
        screens.Observe(new TitleMenuFocus(library, menuSpeech, cleaner));
        screens.Observe(new MainMenuFocus(menuSpeech));
        // A yes/no dialog hears each scripted choice and each select window too, to say the text of one opened outside
        // the scripts (#569).
        // A settings page's dialog says its question, known from the press that opened it (#562); the brightness
        // screen's only while tested.
        // Keys count as their pad buttons (#1565), read by the live bindings.
        var settingsQuestion = new SettingsConfirmQuestion(() => settings.Current.IsOn(MenusFeature.BrightnessQuestion))
        {
            BoundKeys = context.BoundKeys,
            // The graphics revert countdown's question follows the save one, while tested.
            RevertOn = () => settings.Current.IsOn(MenusFeature.RevertQuestion),
        };
        context.AddControls(new WatchedKeys(settingsQuestion));
        // The quick menu's Return to title dialog says its question too, while tested (#810).
        var titleQuestion = new ReturnToTitleQuestion(() => settings.Current.IsOn(MenusFeature.ReturnToTitleQuestion));
        // The level-up point screen's dialog says its question, known from the screen's last focus (#1578).
        var levelUpQuestion = new LevelUpConfirmQuestion(() => settings.Current.IsOn(CampMenusFeature.LevelUpPoints));
        // The name confirmation says the name typed where the game's text has <V 0> (#850); the name entry's module,
        // after this one, says where that name is.
        var typedName = new TypedNameSource();
        context.Provide(typedName);
        // Any other one opened under a message-window line, such as a battle event's, says that line (#1578).
        var windowQuestion = new MessageWindowQuestion(library);
        events.ObserveShownLines(windowQuestion);
        context.AddControls(windowQuestion);
        var yesNo = new YesNoDialogFocus(
            library, menuSpeech, cleaner,
            new YesNoQuestions([settingsQuestion, titleQuestion, levelUpQuestion, windowQuestion]))
        {
            TypedName = typedName.Name,
            Clock = context.Clock,
        };
        screens.Observe(yesNo);
        screens.Observe(settingsQuestion);
        screens.Observe(titleQuestion);
        screens.Observe(levelUpQuestion);
        events.ObserveChoices(yesNo);
        events.ObserveSelects(yesNo);
        // The cutscene's skip menu (#809) is not wired: its layout's animation and its component's show request are both
        // the close, and its open (a Start press while a movie plays) has no pinned read yet.
        // The field's autosave notice (#543) is its layout's show animation, while tested.
        context.Layouts.Observe(new AutosaveNotice(context.Output(MenusFeature.AutosaveNotice).Through(reader)));
        // The item-get banner's item names (#542), while tested: a field pickup, or the item window's open.
        var itemGet = new ItemGetNotice(
            serials, cleaner, context.Output(MenusFeature.ItemGetNotice).Through(reader), context.Clock)
        {
            On = () => settings.Current.IsOn(MenusFeature.ItemGetNotice),
            Got = happenings is null
                ? null
                : (name, window) => happenings.Raise(new("pickup", name, [new("from", window ? "window" : "field")])),
        };
        context.Provide(new LootOnScreen(() => itemGet.OnScreen, itemGet.Forget));
        context.Layouts.Observe(itemGet);
        context.ItemGetWindows.Observe(itemGet);
        events.ObserveSerials(itemGet);
        // A member gaining an archetype (#625): its sound, then its line.
        var newArchetype = context.Output(MenusFeature.NewArchetype);
        context.Provide<IArchetypeLearnObserver>(new NewArchetypeNotice(serials, cleaner, newArchetype.Through(reader),
            context.Names.Character, newArchetype.Cues, context.Time)
        {
            On = () => settings.Current.IsOn(MenusFeature.NewArchetype),
        });
        // Each difficulty's description after its name and on the details key (#1271), while tested.
        var difficulty = new DifficultyFocus(library, menuSpeech, cleaner)
        {
            Descriptions = () => settings.Current.IsOn(MenusFeature.DifficultyDescriptions),
        };
        screens.Observe(difficulty);
        screens.Observe(new SettingsFocus(library, menuSpeech, cleaner, context.Time)
        {
            LearnRowIds = () => settings.Current.IsOn(MenusFeature.LearnedSettingValues),
            TestedRowIds = () => settings.Current.IsOn(MenusFeature.SettingsValues),
            SubLists = () => settings.Current.IsOn(MenusFeature.SettingsSubLists),
            KeyBindings = () => settings.Current.IsOn(MenusFeature.KeyConfigBindings),
            KeyName = context.KeyName,
            BoundKeys = context.BoundKeys,
            DisplayMode = context.DisplayMode,
        });
        // Key Configuration's "press a key" prompt when a rebind starts (#564), while tested.
        var keyPrompt = new KeyConfigPrompt(
            serials, context.Output(MenusFeature.Menus, MenusFeature.KeyConfigBindings).Through(reader), cleaner);
        screens.Observe(keyPrompt);
        events.ObserveSerials(keyPrompt);
        context.AddControls(new WatchedKeys(keyPrompt));
        // The press that binds a key is not the repeat binding's to take (#1305).
        focusedRow.Blocked = () => keyPrompt.Waiting;
        screens.Observe(new QuickMenuFocus(library, menuSpeech, cleaner));
        screens.Observe(new SystemMenuFocus(serials, context.Output(MenusFeature.SystemMenu).Through(reader), cleaner));
        screens.Observe(
            new BattleOrderFocus(serials, context.Output(MenusFeature.BattleOrderMenu).Through(reader), cleaner));
        // Battle's Move screen (#1917's census), while tested; off, its position is said as before.
        screens.Observe(new BattleMoveFocus(context.Output(MenusFeature.BattleMoveScreen).Through(reader)));
        screens.Observe(new TestedScreensFallback(
            [BattleMoveFocus.Screen], () => settings.Current.IsOn(MenusFeature.BattleMoveScreen), menuSpeech));
        screens.Observe(
            new BattleConfirmFocus(library, context.Output(MenusFeature.BattleConfirms).Through(reader), cleaner));
        // The shop, Item, quest, follower, Archetype Tree, level-up, Calendar, Equipment, Skill, Party and Status screens.
        var camp = CampScreensWiring.Register(context, reader, menuSpeech, focusedRow);
        // The screen keys, registered earlier, tell the shop's Sell list by it (#1029).
        context.Provide(camp.Shop);
        // A battle screen's row is forgotten once its cursor goes quiet: back on the command wheel, X is Wield Arms. The
        // Status page and Royal Virtues have no cursor, so each says itself whether it is still up (#1761).
        focusedRow.Shown = screenClass =>
            screenClass == PartyFocus.Status.ScreenClass ? screens.MenusOpen && camp.Status.Open
            : screenClass == RoyalVirtuesScreen.RowClass ? context.Find<IRoyalVirtues>()?.ScreenOpen() == true
            : !screenClass.StartsWith(ShoulderTaps.BattleMenuPrefix, StringComparison.Ordinal)
                || context.Cursors.CalledRecently(screenClass);
        // A press the game acts on is not repeated (#1761): on an opened quest always, elsewhere with its testing setting.
        focusedRow.TakenByGame = (screenClass, press) =>
            (RepeatMore() || screenClass == QuestFocus.Detail.ScreenClass)
            && RepeatButtonUses.IsTaken(screenClass, press, camp.Shop.Selling, context.BoundKeys);
        bool RepeatMore() => settings.Current.IsOn(CampMenusFeature.RepeatMoreScreens);
        screens.Observe(new TestedScreensFallback(
            SettingsFocus.SubListScreens, () => settings.Current.IsOn(MenusFeature.SettingsSubLists), menuSpeech));
        // The mod's keys for menus as they open, queued after the first screen's line, while tested (#1029).
        screens.Observe(new MenuKeysOnOpen(
            () => help.GeneralKeysIn(KeyPlaces.Menu), context.Output(MenusFeature.MenuKeysOnOpen).Through(reader),
            () => screens.MenusOpen, TitleMenuFocus.Screen, tips));
        // Automatic speech off says so once as the menus open (#2077), outside the switch.
        screens.Observe(new ReaderOffReminder(
            () => !reader.IsOn, () => ReaderSwitchWords.Reminder(settings.Current, context.LastDevice.Known),
            context.Output(MenusFeature.Menus).Now, () => screens.MenusOpen, TitleMenuFocus.Screen));
        // The save and load slots (#622): their lists come unnamed, so the slot screens name them before the screens,
        // from the prompts the serial hook hands MessageEvents (2026-11-22 review, finding 5).
        // The new-skill view after a battle (#219) comes unnamed too: it is named after its tab names, and its focus
        // takes each input before the screens, behind its own setting while tested.
        var newSkill = new NewSkillFocus(serials, context.Output(CampMenusFeature.NewSkillView).Through(reader), cleaner)
        {
            On = () => settings.Current.IsOn(CampMenusFeature.NewSkillView),
            ProtagonistName = camp.Protagonist,
            // The pad's button for the study page's skills, as <PAD_ICON 10> draws it; none on the keyboard, whose key
            // for it isn't read (#2012).
            SkillsButton = () => context.LastDevice.Known == InputDevice.Controller
                ? context.BoundKeys.PadButtonDefaultingTo(NewSkillFocus.SkillsButtonDefault) : null,
            Facts = (archetype, member) => settings.Current.IsOn(CampMenusFeature.ArchetypeDetails)
                ? camp.ArchetypeFacts.Of(archetype, member) : null,
            Profile = archetype => settings.Current.IsOn(CampMenusFeature.ArchetypeDetails)
                ? camp.ArchetypeFacts.Profile(archetype) : null,
        };
        screens.Observe(newSkill);
        events.ObserveSerials(newSkill);
        // The archetype a details view switches to (#1917's census, battle's archetype change), while tested.
        var archetypeSwitch = new ArchetypeSwitchLine(
            serials, context.Output(CampMenusFeature.ArchetypeSwitch).Through(reader), cleaner);
        events.ObserveSerials(archetypeSwitch);
        var skillGet = new SkillGetScreens(serials, newSkill, archetypeSwitch, screens)
        {
            On = newSkill.On,
            // A view with one tab fetches no tab names (#1973), while tested.
            OneTab = () => settings.Current.IsOn(CampMenusFeature.ArchetypeDetails),
        };
        events.ObserveSerials(skillGet);
        var slots = new SlotScreens(skillGet);
        events.ObserveSerials(slots);
        // Each slot's details come from its save file, read-only (#773, maintainer's decision of 2026-11-24), and its
        // place from the row records the game builds, which the row hook hands over (#622).
        var saveSlotRows = new SaveSlotRows();
        context.Provide(saveSlotRows);
        var saveSlots = new SaveSlotFocus(
            library, focusedRow.Tap(context.Output(MenusFeature.SaveSlots).Through(reader),
                () => RepeatMore() && settings.Current.IsOn(MenusFeature.SaveSlots)), cleaner,
            context.Find<ISaveSlotHeaders>() ?? SaveSlotFiles.FromEnvironment(),
            () => settings.Current.IsOn(MenusFeature.SaveSlots) && settings.Current.IsOn(MenusFeature.SaveSlotDetails),
            log is null ? null : log.MenuNote, saveSlotRows.Place);
        screens.Observe(saveSlots);
        var battleDetails = BattleListsWiring.Register(context, reader, focusedRow);
        screens.Observe(new WarningBoxFocus(menuSpeech));
        screens.Observe(new UnknownScreenFocus(menuSpeech, context.Unknowns));
        var menuBindings = settings.Live(now =>
        {
            var toggle = ReaderBinding.From(now);
            return MenuBindings.From(now, toggle.Buttons, toggle.Key);
        });
        // The details key reads a battle list's description (#247); on a screen shown outside the menus it answers only
        // while that screen's cursor is still called.
        // The level-up screen's details are its stat's description (#624).
        // The Item and Equipment screens', the quick menu's and the settings pages' are the row's description or help line
        // the game fetched (#907, #560).
        // The Archetype Tree's are the focused archetype's study state (#933); the Skill list's the skill's description
        // (#1104); the Tactics list's the option's description (#1103); the quest list's the quest's type (#194), and its
        // giver's whereabouts, as the Followers list's are the follower's (#2246).
        IScreenDetails[] details =
        [
            .. battleDetails, camp.LevelUp, camp.StatusPoints, camp.Item, camp.Equipment, camp.Skill,
            // Before the details view it opens, which stays the last screen told once back on the tree (#1973).
            camp.ArchetypeTree, newSkill, camp.QuickHelp, camp.Quest, camp.Follower, camp.SettingsHelp, saveSlots, camp.Party, difficulty, camp.Shop,
        ];
        var menuControls = new MenuControls(
            menuBindings, screens, reader, details, screenClass => skillGet.CalledRecently(context.Cursors, screenClass)
                || (screenClass == SkillGetScreens.ScreenClass && screens.MenusOpen && camp.ArchetypeTree.OnNode))
        {
            // The tree has no cursor, and opened from a talk no screen before it (#1995).
            Cursorless = () => camp.ArchetypeTree.NodeFocus,
        };
        screens.Observe(menuControls);
        context.Cursors.Observe(slots);
        context.AddControls(settings.Input(MenusFeature.Menus, menuControls));
        PopupsAndMapsWiring.RegisterTutorials(context, reader, menuSpeech);
        context.Provide<IPadWatcher>(new PadWatchers(settingsQuestion, camp.Status, camp.Party));
        PopupsAndMapsWiring.RegisterMaps(context, reader, tips, focusedRow);
        var travelMap = TravelMapWiring.Register(context, reader, tips, help);
        // The repeat binding says the menus' row, on a yes/no its question before it (#1578), or the travel map's
        // destination while the map is up with no menu screen over it, where no row's screen takes the press (#1761).
        bool OnTravelMap() => RepeatMore() && settings.Current.IsOn(CampMenusFeature.TravelMap) && travelMap.IsShown
            && !(focusedRow.Current is { } over && context.Cursors.CalledRecently(over));
        context.Provide(new FocusedRowOnScreen(
            TravelMapWiring.Repeat(
                travelMap, context.Find<TravelMapDestination>()!, OnTravelMap, () => yesNo.Repeat(focusedRow.Said)),
            focusedRow.Forget,
            press => !OnTravelMap() && focusedRow.IsTaken(press)));
    }

    private static int HeldModifiers(IReadOnlyList<Func<int>> holds)
    {
        var mask = 0;
        for (var i = 0; i < holds.Count; i++)
        {
            mask |= holds[i]();
        }
        return mask;
    }
}
