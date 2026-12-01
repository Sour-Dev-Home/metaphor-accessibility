using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The menus project's wiring and settings (#784, ADR 0022): the menu screens' focus (#94, #97, #211), their
/// controls (#214), the battle lists (#247), the tutorial pop-ups (#118), the travel map (#545), the place names (#586)
/// and the mark key (#597). It registers first, so its controls take each input read first (the mark key, then the
/// menus) and its observers hear each event before the dialogue's.</summary>
public sealed class MenusModule : IFeatureModule
{
    // The positions setting (#664) is Core's, shared with the dialogue's choices; the menus list it, since they own the
    // settings pages it mostly acts on.
    public IEnumerable<Enum> Settings =>
        Enum.GetValues<MenusFeature>().Select(feature => (Enum)feature);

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
        // A prompt is not cut off by the row line after it (#923): every menu line goes through the hold.
        var reader = new PromptHold(context.Reader, () => Environment.TickCount64);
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
        if (context.Report is { } report)
        {
            context.AddControls(new RebindingPause(
                new MarkKey(() => settings.Current, context.Output(MenusFeature.MarkKey).Cues, report),
                () => settingsMenu?.TakesEveryKey == true));
        }
        var (help, tips, menu) = SettingsMenuWiring.Register(context);
        settingsMenu = menu;
        // Opt-in controller speech stop (#1036), after the settings menu so its own keys and close aren't cut off, and
        // before downstream controls so whatever the press opens speaks after the stop.
        context.AddControls(settings.Input(
            MenusFeature.PadSpeechStop,
            new PadSpeechStop(
                context.Stoppable.StopAll,
                () => ShoulderTaps.Shoulders | HeldModifiers(context.ShoulderHolds))));
        // The cutscene skip menu opens on Start with the game's cue 4 (#809), while tested; Debug builds hear cues.
        bool SkipOn() => settings.Current.IsOn(MenusFeature.SkipSceneQuestion);
        var skipQuestion = new SkipSceneQuestion(context.Output(MenusFeature.SkipSceneQuestion).Through(reader),
            context.LastDevice, () => Environment.TickCount64, SkipOn);
        context.AddControls(skipQuestion);
        context.GameCues.Observe(skipQuestion, SkipOn);
        // Menus speak through the reader (#214), and their controls toggle it with the dialogue's binding.
        var menuSpeech = context.Output(MenusFeature.Menus).Through(reader);
        screens.Observe(new TitleMenuFocus(library, menuSpeech, cleaner));
        screens.Observe(new MainMenuFocus(menuSpeech));
        // A yes/no dialog hears each scripted choice and each select window too, to say the text of one opened outside
        // the scripts (#569).
        // A settings page's dialog says its question, known from the press that opened it (#562); the brightness
        // screen's only while tested.
        var settingsQuestion = new SettingsConfirmQuestion(() => settings.Current.IsOn(MenusFeature.BrightnessQuestion));
        // The quick menu's Return to title dialog says its question too, while tested (#810).
        var titleQuestion = new ReturnToTitleQuestion(() => settings.Current.IsOn(MenusFeature.ReturnToTitleQuestion));
        // The name confirmation says the name typed where the game's text has <V 0> (#850); the name entry's module,
        // after this one, says where that name is.
        var typedName = new TypedNameSource();
        context.Provide(typedName);
        var yesNo = new YesNoDialogFocus(
            library, menuSpeech, cleaner, new YesNoQuestions([settingsQuestion, titleQuestion]))
        {
            TypedName = typedName.Name,
        };
        screens.Observe(yesNo);
        screens.Observe(settingsQuestion);
        screens.Observe(titleQuestion);
        events.ObserveChoices(yesNo);
        events.ObserveSelects(yesNo);
        // The cutscene's skip menu (#809) is not wired: its layout's animation and its component's show request are both
        // the close, and its open (a Start press while a movie plays) has no pinned read yet.
        // The field's autosave notice (#543) is its layout's show animation, while tested.
        context.Layouts.Observe(new AutosaveNotice(context.Output(MenusFeature.AutosaveNotice).Through(reader)));
        // The item-get banner's item names (#542), while tested: a field pickup, or the item window's open.
        var itemGet = new ItemGetNotice(
            serials, cleaner, context.Output(MenusFeature.ItemGetNotice).Through(reader), () => Environment.TickCount64)
        {
            On = () => settings.Current.IsOn(MenusFeature.ItemGetNotice),
        };
        context.Layouts.Observe(itemGet);
        context.ItemGetWindows.Observe(itemGet);
        events.ObserveSerials(itemGet);
        // A member gaining an archetype (#625), while tested.
        context.Provide<IArchetypeLearnObserver>(new NewArchetypeNotice(serials, cleaner,
            context.Output(MenusFeature.NewArchetype).Through(reader), context.Names.Character)
        {
            On = () => settings.Current.IsOn(MenusFeature.NewArchetype),
        });
        screens.Observe(new DifficultyFocus(library, menuSpeech, cleaner));
        screens.Observe(new SettingsFocus(library, menuSpeech, cleaner)
        {
            LearnRowIds = () => settings.Current.IsOn(MenusFeature.LearnedSettingValues),
            TestedRowIds = () => settings.Current.IsOn(MenusFeature.SettingsValues),
            KeyBindings = () => settings.Current.IsOn(MenusFeature.KeyConfigBindings),
            KeyName = context.KeyName,
        });
        // Key Configuration's "press a key" prompt when a rebind starts (#564), while tested.
        var keyPrompt = new KeyConfigPrompt(
            serials, context.Output(MenusFeature.Menus, MenusFeature.KeyConfigBindings).Through(reader), cleaner);
        screens.Observe(keyPrompt);
        events.ObserveSerials(keyPrompt);
        screens.Observe(new QuickMenuFocus(library, menuSpeech, cleaner));
        screens.Observe(new SystemMenuFocus(serials, context.Output(MenusFeature.SystemMenu).Through(reader), cleaner));
        screens.Observe(
            new BattleOrderFocus(serials, context.Output(MenusFeature.BattleOrderMenu).Through(reader), cleaner));
        screens.Observe(
            new BattleConfirmFocus(library, context.Output(MenusFeature.BattleConfirms).Through(reader), cleaner));
        // The shop's top menu and its Buy and Sell lists, each row by the name the game fetched for it (#736, #197).
        var positions = new PositionSpeech(() => settings.Current);
        // These tell a tab switch as a first focus on the tab's list (#1082).
        bool SayPositions(bool firstFocus) => positions.Say(firstFocus);
        var shopFocus = new ShopFocus(serials, context.Output(MenusFeature.ShopMenu).Through(reader), cleaner)
        {
            SayPositions = SayPositions,
        };
        screens.Observe(shopFocus);
        events.ObserveSerials(shopFocus);
        // The protagonist's name is typed, not a message: the <HERO_NAME> field, read when said (#216).
        var names = context.Names;
        string? Protagonist() => names.Typed(TypedName.Hero);
        var itemFocus = new ItemFocus(serials, context.Output(MenusFeature.ItemMenu).Through(reader), cleaner)
        {
            ProtagonistName = Protagonist,
            SayPositions = SayPositions,
            DescriptionsOn = () => settings.Current.IsOn(MenusFeature.GearDescriptions),
        };
        screens.Observe(itemFocus);
        events.ObserveSerials(itemFocus);
        // The quick menu's help lines, on the details key, or after each row with the on-focus setting (#907).
        var quickHelp = new QuickMenuHelp(serials, context.Output(MenusFeature.QuickMenuHelp).Through(reader), cleaner)
        {
            On = () => settings.Current.IsOn(MenusFeature.QuickMenuHelp),
            SayOnFocus = () => settings.Current.IsOn(MenusFeature.QuickMenuHelpOnFocus),
        };
        screens.Observe(quickHelp);
        events.ObserveSerials(quickHelp);
        // The game's own settings rows' help lines, on the details key (#560, #907).
        var settingsHelp = new SettingsHelp(serials, cleaner)
        {
            On = () => settings.Current.IsOn(MenusFeature.SettingsHelp),
        };
        events.ObserveSerials(settingsHelp);
        // The shop and the Item list hear each cursor input before the slot screens hand it to the menu screens, so a
        // list's view is taken before its screen event is told.
        // The quest list's rows and an opened quest, by the names and text fetched from the quest files, while tested
        // (#194); off, the list says positions through the menus' speech as before.
        var questFocus = new QuestFocus(serials, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.QuestList));
        screens.Observe(questFocus);
        events.ObserveSerials(questFocus);
        // The Followers list's rows by the follower and archetype names it fetched, while tested (#199).
        var followerFocus = new FollowerFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.FollowerList));
        screens.Observe(followerFocus);
        events.ObserveSerials(followerFocus);
        // The Archetype Tree's pick and each archetype it focuses, by the names fetched, while tested (#220).
        var archetypeTree = new ArchetypeTreeFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.ArchetypeTree))
        {
            ProtagonistName = Protagonist,
        };
        screens.Observe(archetypeTree);
        events.ObserveSerials(archetypeTree);
        context.Cursors.Observe(archetypeTree);
        // The level-up point screen's member, stats and points, while tested (#624).
        var levelUp = new LevelUpFocus(serials, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.LevelUpPoints))
        {
            ProtagonistName = Protagonist,
            MemberName = context.Names.Character,
        };
        screens.Observe(levelUp);
        context.Cursors.Observe(shopFocus);
        context.Cursors.Observe(itemFocus);
        context.Cursors.Observe(quickHelp);
        context.Cursors.Observe(settingsHelp);
        context.Cursors.Observe(questFocus);
        context.Cursors.Observe(followerFocus);
        screens.Observe(new CalendarFocus(context.Output(MenusFeature.Calendar).Through(reader)));
        // The Equipment screens name their rows from the block of names the game fetches for the focused character (#217).
        // Each cursor record ends the block (#216). The equipment tables, from the player's own archive on the first
        // input read with the screens on, name the item list's rows by item ID (#923) and give the stats (#932), both
        // while the screens are tested.
        var equipmentTables = new EquipmentTableSource(
            context.OpenArchive, line => log?.Requested("EquipmentTables", line));
        context.AddControls(settings.Input(MenusFeature.EquipmentMenu, new StartOnFirstInput(equipmentTables.Start)));
        var equipmentFocus = new EquipmentFocus(serials, context.Output(MenusFeature.EquipmentMenu).Through(reader), cleaner)
        {
            Equipment = equipmentTables,
            EquipmentOn = () => settings.Current.IsOn(MenusFeature.EquipmentMenu),
            ProtagonistName = Protagonist,
            // The swap's rows are character IDs (#1105).
            MemberName = context.Names.Character,
            DescriptionsOn = () => settings.Current.IsOn(MenusFeature.GearDescriptions),
            // The rank on R3, from unit 1 or the unit the row's name matches, while tested (#935).
            Ranks = context.Find<IUnitArchetypes>() is { } units ? new MemberRanks(units, context.Names.Character) : null,
            RanksOn = () => settings.Current.IsOn(MenusFeature.EquipmentMenu) && settings.Current.IsOn(MenusFeature.EquipmentRank),
        };
        screens.Observe(equipmentFocus);
        events.ObserveSerials(equipmentFocus);
        context.Cursors.Observe(equipmentFocus);
        // The Skill (#215) and Party, Status and Tactics (#218) screens, each behind its own setting while tested.
        var skillFocus = new SkillFocus(serials, context.Output(MenusFeature.SkillMenu).Through(reader), cleaner)
        {
            ProtagonistName = Protagonist,
            SayPositions = SayPositions,
            On = () => settings.Current.IsOn(MenusFeature.SkillMenu),
        };
        screens.Observe(skillFocus);
        events.ObserveSerials(skillFocus);
        context.Cursors.Observe(skillFocus);
        var partyFocus = new PartyFocus(serials, context.Output(MenusFeature.PartyMenu).Through(reader), cleaner)
        {
            ProtagonistName = Protagonist,
            PartySlots = context.BattleParty,
            DetailsOn = () => settings.Current.IsOn(MenusFeature.PartyMenu),
            Log = log is null ? null : text => log.Requested("CampParty", text),
        };
        screens.Observe(partyFocus);
        events.ObserveSerials(partyFocus);
        context.Cursors.Observe(partyFocus);
        // Off, as tested features are by default, they still say "n of total" as an unknown screen would (spec #211).
        screens.Observe(new TestedScreensFallback(
            SkillFocus.Screens, () => settings.Current.IsOn(MenusFeature.SkillMenu), menuSpeech));
        screens.Observe(new TestedScreensFallback(
            PartyFocus.Screens, () => settings.Current.IsOn(MenusFeature.PartyMenu), menuSpeech));
        // A sub-screen's prompt queues after its screen's own line, so it is heard after the Item and Equipment
        // screens' focus (#907).
        screens.Observe(new SubScreenPrompts(library, context.Output(MenusFeature.MenuPrompts).Through(reader.Prompts), cleaner));
        // The mod's keys for menus as they open, queued after the first screen's line and prompt, while tested (#1029).
        screens.Observe(new MenuKeysOnOpen(
            () => help.KeysIn(KeyPlaces.Menu), context.Output(MenusFeature.MenuKeysOnOpen).Through(reader),
            () => screens.MenusOpen, TitleMenuFocus.Screen, tips));
        // The save and load slots (#622): their lists come unnamed, so the slot screens name them before the screens,
        // from the prompts the serial hook hands MessageEvents (2026-11-22 review, finding 5).
        // The new-skill view after a battle (#219) comes unnamed too: it is named after its tab names, and its focus
        // takes each input before the screens, behind its own setting while tested.
        var newSkill = new NewSkillFocus(serials, context.Output(MenusFeature.NewSkillView).Through(reader), cleaner)
        {
            On = () => settings.Current.IsOn(MenusFeature.NewSkillView),
        };
        screens.Observe(newSkill);
        events.ObserveSerials(newSkill);
        var skillGet = new SkillGetScreens(serials, newSkill, screens) { On = newSkill.On };
        events.ObserveSerials(skillGet);
        var slots = new SlotScreens(skillGet);
        events.ObserveSerials(slots);
        // Each slot's details come from its save file, read-only (#773, maintainer's decision of 2026-11-24).
        var saveSlots = new SaveSlotFocus(
            library, context.Output(MenusFeature.SaveSlots).Through(reader), cleaner, SaveSlotFiles.FromEnvironment(),
            () => settings.Current.IsOn(MenusFeature.SaveSlots) && settings.Current.IsOn(MenusFeature.SaveSlotDetails),
            log is null ? null : log.MenuNote);
        screens.Observe(saveSlots);
        // Battle's skill and item lists say each row by the name the game fetched for it by serial (#247), through
        // their own setting, not the menus' (#661).
        var battleListSpeech = context.Output(MenusFeature.BattleLists).Through(reader);
        // A whole view fetched again, as after a wrap, names its rows behind its own setting while tested (#737).
        bool ListViewsOn() => settings.Current.IsOn(MenusFeature.BattleListViews);
        // The battle module, after this one, adds each skill's cost (#692 (b)) and the Synthesis list's setting (#260),
        // each its own battle setting.
        var additions = new BattleListAdditions();
        context.Provide(additions);
        BattleListFocus[] battleLists =
        [
            BattleListFocus.Skills(
                serials, battleListSpeech, cleaner, () => Environment.TickCount64, ListViewsOn,
                name => additions.CostOf(name, turnIcons: false)),
            BattleListFocus.Synthesis(
                serials, battleListSpeech, cleaner, () => Environment.TickCount64, ListViewsOn,
                name => additions.CostOf(name, turnIcons: true), additions.SynthesisOn),
            // The item list's tabs say their names behind their own setting while tested (#851).
            // Each row's count, behind its own setting while tested (#937).
            BattleListFocus.Items(serials, battleListSpeech, cleaner, () => Environment.TickCount64, ListViewsOn,
                () => settings.Current.IsOn(MenusFeature.BattleItemTabs),
                () => settings.Current.IsOn(MenusFeature.BattleItemCounts)),
        ];
        foreach (var list in battleLists)
        {
            screens.Observe(list);
            events.ObserveSerials(list);
        }
        // Battle's Analyse screen (#255), behind its own setting while tested.
        var analyse = new BattleAnalyzeFocus(
            serials, context.Output(MenusFeature.BattleAnalyse).Through(reader), cleaner, () => Environment.TickCount64,
            () => settings.Current.IsOn(MenusFeature.BattleAnalyse))
        {
            // The enemy's found affinities, level and HP, from the battle module (#255).
            EnemyOf = additions.EnemyOf,
        };
        screens.Observe(analyse);
        events.ObserveSerials(analyse);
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
        // (#1104); the Tactics list's the option's description (#1103).
        IScreenDetails[] details =
            [.. battleLists, analyse, levelUp, itemFocus, equipmentFocus, skillFocus, newSkill, quickHelp, settingsHelp, archetypeTree, saveSlots, partyFocus];
        var menuControls = new MenuControls(
            menuBindings, screens, reader, details, screenClass => skillGet.CalledRecently(context.Cursors, screenClass));
        screens.Observe(menuControls);
        context.Cursors.Observe(slots);
        context.AddControls(settings.Input(MenusFeature.Menus, menuControls));
        // Tutorial pop-ups speak through the reader too, once their table has loaded (#118). They aren't the dialogue
        // window's speech, so closing that window doesn't stop them. While one is up, the dialogue's repeat binding says
        // its page again (by-ear finding of 2026-11-21), unless the tutorials' setting is off.
        var tutorials = context.Tutorials;
        // A pop-up's last page names the help key, while tested and while that key is on (#806).
        var tutorialPopups = new TutorialPopups(
            library, context.Output(MenusFeature.Tutorials).Through(reader), cleaner, () => tutorials.Table)
        {
            KeyHint = () => settings.Current is var now && now.IsOn(MenusFeature.TutorialKeyHint)
                && now.IsOn(MenusFeature.KeyHelp)
                    ? MenuKeys.Help.Keys(now)
                    : null,
            // The mod's own words after some chapter 1 pop-ups' last page, while tested (#1030).
            Guidance = number => TutorialGuidance.For(number, settings.Current),
        };
        // The System tutorial list's rows by the titles their pop-ups say, while tested (#806); off, positions.
        screens.Observe(new TutorialListFocus(
            library, menuSpeech, cleaner, () => tutorials.Table, () => settings.Current.IsOn(MenusFeature.TutorialList)));
        context.Provide(tutorialPopups);
        context.Provide(new PopupOnScreen(
            () => settings.Current.IsOn(MenusFeature.Tutorials) ? tutorialPopups.OnScreen : null));
        context.Provide<IPadWatcher>(settingsQuestion);
        var travelMapSpeech = context.Output(MenusFeature.TravelMap).Through(reader);
        context.Provide(new TravelMapDestination(
            context.FilesById, travelMapSpeech, cleaner,
            () => Environment.TickCount64)
        {
            FirstRead = () =>
            {
                if (settings.Current.IsOn(MenusFeature.TravelMap))
                {
                    tips.Say(WorldMapTip.Id, WorldMapTip.Text, context.Output(MenusFeature.TravelMap).Now);
                }
            },
        });
        context.Provide(new FieldMapName(context.Output(MenusFeature.PlaceNames).Through(reader), cleaner));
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

/// <summary>The name entry screen (#585): the title and refusals through the reader, typed characters as private
/// announcements. Its own module, registered after the dialogue's, so a refused name's line is heard by the dialogue's
/// lines first, as before #784.</summary>
public sealed class NameEntryModule : IFeatureModule
{
    /// <summary>None of its own: <see cref="MenusFeature.NameEntry"/> is the menus module's.</summary>
    public IEnumerable<Enum> Settings => [];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var speech = context.Output(MenusFeature.NameEntry).Reader;
        var nameEntry = new NameEntrySpeech(context.Library, speech, context.Cleaner, () => Environment.TickCount64);
        context.Events.ObserveShownLines(nameEntry);
        context.Provide(nameEntry);
        context.Find<TypedNameSource>()?.ReadFrom(nameEntry.LastName);
        // The read-back (#585) shares the menus' details binding and speaks as the name entry does.
        var readBack = new NameReadBack(
            nameEntry.ReadBack, speech, context.Settings.Live(now => MenuBindings.From(now, 0, 0)));
        context.AddControls(context.Settings.Input(MenusFeature.NameReadBack, readBack));
        // ADR 0028's one translated press (#1106): the pad's A on this screen becomes one Enter.
        context.Provide(new NameEntryEnter(
            nameEntry.OnScreen, () => context.Settings.Current.IsOn(MenusFeature.NameEntryPadEnter),
            () => Environment.TickCount64));
    }
}
