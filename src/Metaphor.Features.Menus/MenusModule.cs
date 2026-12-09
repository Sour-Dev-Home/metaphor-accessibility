using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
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
    // settings pages it mostly acts on. So is the speech policy (#1326), which every project's speech goes through.
    public IEnumerable<Enum> Settings =>
        Enum.GetValues<MenusFeature>().Select(feature => (Enum)feature)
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
        // Debug builds only: playthrough events for the field's trail (#1586), F7's interesting mark among them.
        var happenings = PlaythroughEvents.In(context);
        if (context.Report is { } report)
        {
            context.AddControls(new RebindingPause(
                new MarkKey(() => settings.Current, context.Output(MenusFeature.MarkKey).Cues, report)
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
            context.LastDevice, () => Environment.TickCount64, SkipOn)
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
        };
        context.AddControls(new WatchedKeys(settingsQuestion));
        // The quick menu's Return to title dialog says its question too, while tested (#810).
        var titleQuestion = new ReturnToTitleQuestion(() => settings.Current.IsOn(MenusFeature.ReturnToTitleQuestion));
        // The level-up point screen's dialog says its question, known from the screen's last focus (#1578).
        var levelUpQuestion = new LevelUpConfirmQuestion(() => settings.Current.IsOn(MenusFeature.LevelUpPoints));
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
        };
        // On a yes/no, the repeat binding says its question before the row (#1578).
        context.Provide(new FocusedRowOnScreen(() => yesNo.Repeat(focusedRow.Said), focusedRow.Forget));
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
            serials, cleaner, context.Output(MenusFeature.ItemGetNotice).Through(reader), () => Environment.TickCount64)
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
        // A member gaining an archetype (#625), while tested.
        context.Provide<IArchetypeLearnObserver>(new NewArchetypeNotice(serials, cleaner,
            context.Output(MenusFeature.NewArchetype).Through(reader), context.Names.Character)
        {
            On = () => settings.Current.IsOn(MenusFeature.NewArchetype),
        });
        // Each difficulty's description after its name and on the details key (#1271), while tested.
        var difficulty = new DifficultyFocus(library, menuSpeech, cleaner)
        {
            Descriptions = () => settings.Current.IsOn(MenusFeature.DifficultyDescriptions),
        };
        screens.Observe(difficulty);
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
        context.AddControls(new WatchedKeys(keyPrompt));
        // The press that binds a key is not the repeat binding's to take (#1305).
        focusedRow.Blocked = () => keyPrompt.Waiting;
        // A battle screen's row is forgotten once its cursor goes quiet: back on the command wheel, X is Wield Arms (#1761).
        focusedRow.Shown = screenClass =>
            !screenClass.StartsWith(ShoulderTaps.BattleMenuPrefix, StringComparison.Ordinal)
            || context.Cursors.CalledRecently(screenClass);
        screens.Observe(new QuickMenuFocus(library, menuSpeech, cleaner));
        screens.Observe(new SystemMenuFocus(serials, context.Output(MenusFeature.SystemMenu).Through(reader), cleaner));
        screens.Observe(
            new BattleOrderFocus(serials, context.Output(MenusFeature.BattleOrderMenu).Through(reader), cleaner));
        screens.Observe(
            new BattleConfirmFocus(library, context.Output(MenusFeature.BattleConfirms).Through(reader), cleaner));
        // The shop's top menu and its Buy and Sell lists, each row by the name the game fetched for it (#736, #197).
        var positions = new PositionSpeech(() => settings.Current);
        // The shop's R3 says a weapon's or armour's stats by item ID from the Equipment tables (#197), so `shopValues`
        // starts their read too (once only).
        var equipmentTables = new EquipmentTableSource(
            context.OpenArchive, line => log?.Requested("EquipmentTables", line));
        context.AddControls(settings.Input(MenusFeature.ShopValues, new StartOnFirstInput(equipmentTables.Start)));
        // The Item screen's details say gear stats from them too (#932).
        context.AddControls(settings.Input(MenusFeature.ItemMenuStats, new StartOnFirstInput(equipmentTables.Start)));
        // These tell a tab switch as a first focus on the tab's list (#1082).
        bool SayPositions(bool firstFocus) => positions.Say(firstFocus);
        var shopFocus = new ShopFocus(serials, context.Output(MenusFeature.ShopMenu).Through(reader), cleaner)
        {
            SayPositions = SayPositions,
            DescriptionsOn = () => settings.Current.IsOn(MenusFeature.ShopDescriptions),
            ValuesOn = () => settings.Current.IsOn(MenusFeature.ShopValues),
            Equipment = equipmentTables,
        };
        screens.Observe(shopFocus);
        events.ObserveSerials(shopFocus);
        // The quantity step's count and total on each press (#197), while tested.
        var shopQuantity = new ShopQuantitySpeech(context.Output(MenusFeature.ShopValues).Through(reader))
        {
            On = () => settings.Current.IsOn(MenusFeature.ShopMenu),
        };
        context.Provide<IShopQuantityObserver>(shopQuantity);
        context.Cursors.Observe(shopQuantity);
        // The protagonist's name is typed, not a message: the <HERO_NAME> field, read when said (#216).
        var names = context.Names;
        string? Protagonist() => names.Typed(TypedName.Hero);
        var itemFocus = new ItemFocus(serials, context.Output(MenusFeature.ItemMenu).Through(reader), cleaner)
        {
            ProtagonistName = Protagonist,
            SayPositions = SayPositions,
            DescriptionsOn = () => settings.Current.IsOn(MenusFeature.GearDescriptions),
            CountsOn = () => settings.Current.IsOn(MenusFeature.ItemMenuCounts),
            Equipment = equipmentTables,
            StatsOn = () => settings.Current.IsOn(MenusFeature.ItemMenuStats),
            // A target's HP and MP from its unit, while tested (#158).
            PartySlots = context.BattleParty,
            VitalsOn = () => settings.Current.IsOn(MenusFeature.ItemTargetVitals),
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
        // A new quest's start screen, by the fetches it opens with, while tested (#1766).
        events.ObserveSerials(new QuestStartScreen(serials, menuSpeech, cleaner, () => Environment.TickCount64,
            () => settings.Current.IsOn(MenusFeature.QuestStart)));
        // A follower's rank-up splash, by the ability names and descriptions it fetches as it opens (#199).
        events.ObserveSerials(new FollowerRankUpNotice(serials, menuSpeech, cleaner, () => Environment.TickCount64,
            () => settings.Current.IsOn(MenusFeature.FollowerRankUp)));
        // The Followers list's rows by the follower and archetype names it fetched, and each follower's rank (#199).
        var followerFocus = new FollowerFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.FollowerList))
        {
            Ranks = context.Find<IFollowerRanks>(),
        };
        screens.Observe(followerFocus);
        events.ObserveSerials(followerFocus);
        // The Archetype Tree's pick and each archetype it focuses, by the names fetched, while tested (#220). Its needed
        // ranks and affinities come from the archetype tables, read on the first input with them on (#160, #933).
        var archetypeTables = new ArchetypeTableSource(context.OpenArchive, line => log?.Requested("ArchetypeTables", line));
        context.AddControls(settings.Input(MenusFeature.ArchetypeTreeValues, new StartOnFirstInput(archetypeTables.Start)));
        var archetypeTree = new ArchetypeTreeFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.ArchetypeTree))
        {
            ProtagonistName = Protagonist,
            Describe = () => settings.Current.IsOn(MenusFeature.ArchetypeTreeDescription),
            Tables = archetypeTables,
            ValuesOn = () => settings.Current.IsOn(MenusFeature.ArchetypeTreeValues),
        };
        screens.Observe(archetypeTree);
        events.ObserveSerials(archetypeTree);
        context.Cursors.Observe(archetypeTree);
        ArchetypeTreeListWiring.Register(context, reader, archetypeTree);
        // The level-up point screen's member, stats and points, while tested (#624).
        var levelUp = new LevelUpFocus(serials, menuSpeech, cleaner, () => settings.Current.IsOn(MenusFeature.LevelUpPoints))
        {
            ProtagonistName = Protagonist,
            MemberName = context.Names.Character,
        };
        screens.Observe(levelUp);
        context.Cursors.Observe(shopFocus);
        // A purchase's or sale's total and the money left (#197), while tested, from the purse; after the shop's rows,
        // so the queued line follows the row the list says.
        if (context.Find<IBattlePurse>() is { } purse)
        {
            context.Cursors.Observe(
                new ShopResultSpeech(context.Output(MenusFeature.ShopValues).Through(reader), purse.Money)
                {
                    On = () => settings.Current.IsOn(MenusFeature.ShopMenu),
                });
        }
        context.Cursors.Observe(itemFocus);
        context.Cursors.Observe(quickHelp);
        context.Cursors.Observe(settingsHelp);
        context.Cursors.Observe(questFocus);
        context.Cursors.Observe(followerFocus);
        screens.Observe(new CalendarFocus(context.Output(MenusFeature.Calendar).Through(reader))
        {
            SayMonth = () => settings.Current.IsOn(MenusFeature.CalendarMonth),
            DayEvents = (month, day) =>
                settings.Current.IsOn(MenusFeature.CalendarEvents) && context.CalendarEventLabels(month, day) is { } labels
                    ? CalendarEvents.Names(labels, library, cleaner.Clean)
                    : [],
        });
        // The Equipment screens name their rows from the block of names the game fetches for the focused character (#217).
        // Each cursor record ends the block (#216). The equipment tables, from the player's own archive on the first
        // input read with the screens on, name the item list's rows by item ID (#923) and give the stats (#932), both
        // while the screens are tested.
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
            // An item row's change against the worn item and its wearers, from the party's units, while tested (#157).
            Party = context.BattleParty,
            ChangesOn = () => settings.Current.IsOn(MenusFeature.EquipmentMenu) && settings.Current.IsOn(MenusFeature.EquipmentChanges),
        };
        screens.Observe(equipmentFocus);
        events.ObserveSerials(equipmentFocus);
        context.Cursors.Observe(equipmentFocus);
        // The Skill (#215) and Party, Status and Tactics (#218) screens, each behind its own setting while tested.
        // Its focus lines are kept for the repeat binding too (#1761); #1429: wiring only, the file is left unsplit.
        var skillFocus = new SkillFocus(serials, focusedRow.Tap(context.Output(MenusFeature.SkillMenu).Through(reader)), cleaner)
        {
            ProtagonistName = Protagonist,
            SayPositions = SayPositions,
            On = () => settings.Current.IsOn(MenusFeature.SkillMenu),
            // The battle skill list's cost lookup, behind its own testing setting (#1104).
            CostOf = name => settings.Current.IsOn(MenusFeature.SkillMenuCosts)
                ? context.Find<BattleListAdditions>()?.CostOf(name, turnIcons: false) : null,
            // A Synthesis's partner needs from the same tables, behind its own testing setting (#1104).
            NeedsOf = name => settings.Current.IsOn(MenusFeature.SkillMenuSynthesisNeeds)
                && context.Find<BattleListAdditions>() is { } additions
                ? SynthesisPartners.Says(additions.NeedsOf(name), serials, cleaner)
                : null,
        };
        screens.Observe(skillFocus);
        events.ObserveSerials(skillFocus);
        context.Cursors.Observe(skillFocus);
        StatusPage? statusPage = null;
        var partyFocus = new PartyFocus(serials, context.Output(MenusFeature.PartyMenu).Through(reader), cleaner)
        {
            ProtagonistName = Protagonist,
            PartySlots = context.BattleParty,
            DetailsOn = () => settings.Current.IsOn(MenusFeature.PartyMenu),
            LevelOn = () => settings.Current.IsOn(MenusFeature.PartyLevel),
            Log = log is null ? null : text => log.Requested("CampParty", text),
            StatusPageOpen = () => statusPage!.Open,
        };
        screens.Observe(partyFocus);
        events.ObserveSerials(partyFocus);
        context.Cursors.Observe(partyFocus);
        // The Status page, which has no cursor record, by the pad (#218, #156), while tested.
        // Its stats add each equipped item's bonus, so it starts the Equipment tables' read too (#156).
        context.AddControls(settings.Input(MenusFeature.StatusPage, new StartOnFirstInput(equipmentTables.Start)));
        // Its EXP to the next level comes from the game's level table, read once the setting is first on (#1412).
        var levelExp = new LevelExpSource(context.OpenArchive, line => log?.Requested("LevelExp", line));
        context.AddControls(settings.Input(MenusFeature.StatusExpToNext, new StartOnFirstInput(levelExp.Start)));
        var conditionNames = new ConditionNames(context.FilePositions);
        statusPage = new StatusPage(serials, context.Output(MenusFeature.StatusPage).Through(reader), cleaner, partyFocus)
        {
            MenusOpen = () => screens.MenusOpen,
            Equipment = () => equipmentTables.Tables,
            ExpToNextOn = () => settings.Current.IsOn(MenusFeature.StatusExpToNext),
            OpenedDirectlyOn = () => settings.Current.IsOn(MenusFeature.StatusPageDirect),
            LevelExp = () => levelExp.Table,
            ConditionName = conditionNames.Name,
        };
        events.ObserveSerials(statusPage);
        context.Cursors.Observe(statusPage);
        // Off, as tested features are by default, they still say "n of total" as an unknown screen would (spec #211).
        screens.Observe(new TestedScreensFallback(
            SkillFocus.Screens, () => settings.Current.IsOn(MenusFeature.SkillMenu), menuSpeech));
        screens.Observe(new TestedScreensFallback(
            PartyFocus.Screens, () => settings.Current.IsOn(MenusFeature.PartyMenu), menuSpeech));
        // The mod's keys for menus as they open, queued after the first screen's line, while tested (#1029).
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
            ProtagonistName = Protagonist,
        };
        screens.Observe(newSkill);
        events.ObserveSerials(newSkill);
        var skillGet = new SkillGetScreens(serials, newSkill, screens) { On = newSkill.On };
        events.ObserveSerials(skillGet);
        var slots = new SlotScreens(skillGet);
        events.ObserveSerials(slots);
        // Each slot's details come from its save file, read-only (#773, maintainer's decision of 2026-11-24), and its
        // place from the row records the game builds, which the row hook hands over (#622).
        var saveSlotRows = new SaveSlotRows();
        context.Provide(saveSlotRows);
        var saveSlots = new SaveSlotFocus(
            library, context.Output(MenusFeature.SaveSlots).Through(reader), cleaner, SaveSlotFiles.FromEnvironment(),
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
        // (#1104); the Tactics list's the option's description (#1103).
        IScreenDetails[] details =
            [.. battleDetails, levelUp, itemFocus, equipmentFocus, skillFocus, newSkill, quickHelp, settingsHelp, archetypeTree, saveSlots, partyFocus, difficulty, shopFocus];
        var menuControls = new MenuControls(
            menuBindings, screens, reader, details, screenClass => skillGet.CalledRecently(context.Cursors, screenClass));
        screens.Observe(menuControls);
        context.Cursors.Observe(slots);
        context.AddControls(settings.Input(MenusFeature.Menus, menuControls));
        PopupsAndMapsWiring.RegisterTutorials(context, reader, menuSpeech);
        context.Provide<IPadWatcher>(new PadWatchers(settingsQuestion, statusPage, partyFocus));
        PopupsAndMapsWiring.RegisterMaps(context, reader, tips);
        TravelMapWiring.Register(context, reader, tips, help);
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
