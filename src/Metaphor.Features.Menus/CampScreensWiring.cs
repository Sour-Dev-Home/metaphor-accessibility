using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The screens <see cref="CampScreensWiring.Register"/> made that <see cref="MenusModule"/> still needs: the
/// ones that answer the details key, the Status page and the Party list the pad watcher reads, and the protagonist's
/// name.</summary>
internal sealed record CampScreens(
    ShopFocus Shop,
    ItemFocus Item,
    QuickMenuHelp QuickHelp,
    QuestFocus Quest,
    FollowerFocus Follower,
    SettingsHelp SettingsHelp,
    ArchetypeTreeFocus ArchetypeTree,
    ArchetypeDetailsFacts ArchetypeFacts,
    LevelUpFocus LevelUp,
    StatusPointsFocus StatusPoints,
    EquipmentFocus Equipment,
    SkillFocus Skill,
    PartyFocus Party,
    StatusPage Status,
    Func<string?> Protagonist);

/// <summary>Wires the shop, Item, quest, follower, Archetype Tree, level-up, Calendar, Equipment, Skill, Party and Status
/// screens, and the quick menu's and settings pages' help lines, for <see cref="MenusModule"/> (#1429). The order of
/// each observer is the order the module had them in: a list's view is taken before its screen event is told.</summary>
internal static class CampScreensWiring
{
    internal static CampScreens Register(
        FeatureContext context, IReaderSwitch reader, IAnnouncer menuSpeech, FocusedRowMemory focusedRow)
    {
        var settings = context.Settings;
        var library = context.Library;
        var cleaner = context.Cleaner;
        var screens = context.Screens;
        var events = context.Events;
        var serials = context.Serials;
        var log = context.Log;
        // The screens the repeat binding says again behind its testing setting (#1761), only while their own is on.
        IAnnouncer Repeated(Enum feature, string? screenClass = null) =>
            focusedRow.Tap(context.Output(feature).Through(reader),
                () => settings.Current.IsOn(CampMenusFeature.RepeatMoreScreens) && settings.Current.IsOn(feature), screenClass);
        // The shop's top menu and its Buy and Sell lists, each row by the name the game fetched for it (#736, #197).
        var positions = new PositionSpeech(() => settings.Current);
        // The shop's R3 says a weapon's or armour's stats by item ID from the Equipment tables (#197), so `shopValues`
        // starts their read too (once only).
        var equipmentTables = new EquipmentTableSource(
            context.OpenArchive, line => log?.Requested("EquipmentTables", line), context.Background);
        context.AddControls(settings.Input(MenusFeature.ShopValues, new StartOnFirstInput(equipmentTables.Start)));
        // The Item screen's details say gear stats from them too (#932).
        context.AddControls(settings.Input(CampMenusFeature.ItemMenuStats, new StartOnFirstInput(equipmentTables.Start)));
        // These tell a tab switch as a first focus on the tab's list (#1082).
        bool SayPositions(bool firstFocus) => positions.Say(firstFocus);
        var shopFocus = new ShopFocus(serials, Repeated(MenusFeature.ShopMenu), cleaner)
        {
            SayPositions = SayPositions,
            DescriptionsOn = () => settings.Current.IsOn(MenusFeature.ShopDescriptions),
            ValuesOn = () => settings.Current.IsOn(MenusFeature.ShopValues),
            Equipment = equipmentTables,
        };
        screens.Observe(shopFocus);
        events.ObserveSerials(shopFocus);
        // The quantity step's count and total on each press (#197), while tested.
        var shopQuantity = new ShopQuantitySpeech(
            Repeated(MenusFeature.ShopValues, ShopRows.QuantityClass))
        {
            Clock = context.Time,
            On = () => settings.Current.IsOn(MenusFeature.ShopMenu),
        };
        context.Provide<IShopQuantityObserver>(shopQuantity);
        context.Cursors.Observe(shopQuantity);
        // The protagonist's name is typed, not a message: the <HERO_NAME> field, read when said (#216).
        var names = context.Names;
        string? Protagonist() => names.Typed(TypedName.Hero);
        // The shop's Appraise list and its pick of who wears new gear (#1917), each while tested; off, each says its
        // position as an unknown screen would. The pick compares the gear with what each member wears.
        var appraisal = new ShopAppraisalFocus(serials, Repeated(MenusFeature.ShopAppraisal), cleaner);
        screens.Observe(appraisal);
        events.ObserveSerials(appraisal);
        context.Cursors.Observe(appraisal);
        context.AddControls(settings.Input(MenusFeature.ShopEquipPick, new StartOnFirstInput(equipmentTables.Start)));
        screens.Observe(new ShopEquipPickFocus(Repeated(MenusFeature.ShopEquipPick))
        {
            ProtagonistName = Protagonist,
            MemberName = context.Names.Character,
            Equipment = equipmentTables,
            Party = context.BattleParty,
        });
        screens.Observe(new TestedScreensFallback(
            [ShopAppraisalFocus.Screen], () => settings.Current.IsOn(MenusFeature.ShopAppraisal), menuSpeech));
        screens.Observe(new TestedScreensFallback(
            [ShopEquipPickFocus.Screen], () => settings.Current.IsOn(MenusFeature.ShopEquipPick), menuSpeech));
        var itemFocus = new ItemFocus(serials, Repeated(CampMenusFeature.ItemMenu), cleaner)
        {
            ProtagonistName = Protagonist,
            SayPositions = SayPositions,
            DescriptionsOn = () => settings.Current.IsOn(CampMenusFeature.GearDescriptions),
            CountsOn = () => settings.Current.IsOn(CampMenusFeature.ItemMenuCounts),
            Equipment = equipmentTables,
            StatsOn = () => settings.Current.IsOn(CampMenusFeature.ItemMenuStats),
            // A target's HP and MP from its unit, while tested (#158).
            PartySlots = context.BattleParty,
            VitalsOn = () => settings.Current.IsOn(CampMenusFeature.ItemTargetVitals),
        };
        screens.Observe(itemFocus);
        events.ObserveSerials(itemFocus);
        // A refused use's reason and a use's result from the UI sounds and the party's units, with the target values
        // while tested (#158); after the focus, which finds the target's unit.
        bool ItemUseOn() => settings.Current.IsOn(CampMenusFeature.ItemMenu)
            && settings.Current.IsOn(CampMenusFeature.ItemTargetVitals);
        var itemUse = new ItemUseSpeech(Repeated(CampMenusFeature.ItemTargetVitals), context.BattleParty,
            () => itemFocus.TargetUnit, unit => unit == MemberRanks.ProtagonistUnit ? Protagonist() : context.Names.Character(unit))
        {
            On = ItemUseOn,
        };
        screens.Observe(itemUse);
        context.GameCues.Observe(itemUse, ItemUseOn);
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
        var questFocus = new QuestFocus(serials, menuSpeech, cleaner, () => settings.Current.IsOn(CampMenusFeature.QuestList))
        {
            RowState = () => settings.Current.IsOn(CampMenusFeature.QuestRowState),
            // Where the giver is now, from the field's data (#2246), testing.
            WhereNow = context.Find<IPeopleWhereNow>,
            WhereNowOn = () => settings.Current.IsOn(CampMenusFeature.WhereNow),
            MenusOpen = () => screens.MenusOpen,
        };
        screens.Observe(questFocus);
        events.ObserveSerials(questFocus);
        // The highlighted quest, for the field's follow key (#2240), which gates it on its own setting.
        context.Provide<IQuestListFocus>(questFocus);
        // The bounty counter's rows by the quest names fetched, and each one's reward from the quest table, read on the
        // first input with them on, while tested; off, its rows say positions as before.
        var questRewards = new QuestRewardSource(
            context.OpenArchive, line => log?.Requested("QuestRewards", line), context.Background);
        context.AddControls(settings.Input(CampMenusFeature.BountyCounter, new StartOnFirstInput(questRewards.Start)));
        var bountyCounter = new BountyCounterFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(CampMenusFeature.BountyCounter))
        {
            Rewards = () => questRewards.Table,
        };
        screens.Observe(bountyCounter);
        events.ObserveSerials(bountyCounter);
        // A new quest's start screen, by the fetches it opens with, while tested (#1766).
        events.ObserveSerials(new QuestStartScreen(serials, menuSpeech, cleaner, context.Clock,
            () => settings.Current.IsOn(CampMenusFeature.QuestStart)));
        // A follower's rank-up splash, by the ability names and descriptions it fetches as it opens (#199).
        events.ObserveSerials(new FollowerRankUpNotice(serials, menuSpeech, cleaner, context.Clock, context.Time,
            () => settings.Current.IsOn(CampMenusFeature.FollowerRankUp)));
        // The Followers list's rows by the follower and archetype names it fetched, and each follower's rank (#199).
        var followerFocus = new FollowerFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(CampMenusFeature.FollowerList))
        {
            Ranks = context.Find<IFollowerRanks>(),
            // Where the follower is now on the details key, from the field's data (#2246), testing.
            WhereNow = context.Find<IPeopleWhereNow>,
            WhereNowOn = () => settings.Current.IsOn(CampMenusFeature.WhereNow),
        };
        screens.Observe(followerFocus);
        events.ObserveSerials(followerFocus);
        // A follower's detail screen, by the list's focused follower, while tested (#1917); off, as an unknown screen.
        screens.Observe(new FollowerDetailFocus(
            followerFocus.Focused, context.Output(CampMenusFeature.FollowerDetail).Through(reader)));
        screens.Observe(new TestedScreensFallback(
            [FollowerDetailFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.FollowerDetail), menuSpeech));
        // The Royal Virtues screen, by the field's scene, while tested (#1917); X says it again while it is up.
        if (context.Find<IRoyalVirtues>() is { } virtues)
        {
            context.AddControls(settings.Input(CampMenusFeature.RoyalVirtues, new RoyalVirtuesScreen(
                virtues, library,
                focusedRow.Tap(
                    context.Output(CampMenusFeature.RoyalVirtues).Through(reader), screenClass: RoyalVirtuesScreen.RowClass),
                cleaner)));
        }
        // A follower's ability list by the follower's ability labels, and the Akademeia's menu, each while tested
        // (#1917); off, each says its position as an unknown screen would.
        screens.Observe(new FollowerAbilityFocus(
            serials, context.Output(CampMenusFeature.FollowerAbilities).Through(reader), cleaner)
        {
            Ranks = context.Find<IFollowerRanks>(),
        });
        screens.Observe(new AkademeiaMenuFocus(context.Output(CampMenusFeature.AkademeiaMenu).Through(reader)));
        screens.Observe(new TestedScreensFallback(
            [FollowerAbilityFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.FollowerAbilities), menuSpeech));
        screens.Observe(new TestedScreensFallback(
            [AkademeiaMenuFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.AkademeiaMenu), menuSpeech));
        // The prep screen before setting out, while tested (#1917); off, its position as an unknown screen would.
        screens.Observe(new PrepScreenFocus(context.Output(CampMenusFeature.PrepScreen).Through(reader)));
        screens.Observe(new TestedScreensFallback(
            [PrepScreenFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.PrepScreen), menuSpeech));
        // The recruitment menu, while tested (#1917); off, its position as an unknown screen would.
        screens.Observe(new RecruitmentMenuFocus(context.Output(CampMenusFeature.RecruitmentMenu).Through(reader)));
        screens.Observe(new TestedScreensFallback(
            [RecruitmentMenuFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.RecruitmentMenu), menuSpeech));
        // The base's cooking list and its confirm, each while tested (#1917); off, positions as unknown screens.
        screens.Observe(new CookingFocus(context.Output(CampMenusFeature.CookingList).Through(reader)));
        screens.Observe(new TestedScreensFallback(
            [CookingFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.CookingList), menuSpeech));
        screens.Observe(new CookingConfirmFocus(context.Output(CampMenusFeature.CookingConfirm).Through(reader)));
        screens.Observe(new TestedScreensFallback(
            [CookingConfirmFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.CookingConfirm), menuSpeech));
        UnseenScreensWiring.Register(context, reader, menuSpeech, Protagonist, focusedRow);
        // The Archetype Tree's pick and each archetype it focuses, by the names fetched, while tested (#220). Its needed
        // ranks and affinities come from the archetype tables, read on the first input with them on (#160, #933).
        var archetypeTables = new ArchetypeTableSource(
            context.OpenArchive, line => log?.Requested("ArchetypeTables", line), context.Background);
        context.AddControls(settings.Input(CampMenusFeature.ArchetypeTreeValues, new StartOnFirstInput(archetypeTables.Start)));
        context.AddControls(settings.Input(CampMenusFeature.ArchetypeDetails, new StartOnFirstInput(archetypeTables.Start)));
        var archetypeFacts = new ArchetypeDetailsFacts(
            serials, archetypeTables, context.Find<IUnitArchetypes>(), context.Names.Character, library, cleaner);
        // Made after the focus speech it steps, which asks it whose tree its frames show (#1995).
        ArchetypeTreeList? treeList = null;
        var archetypeTree = new ArchetypeTreeFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(CampMenusFeature.ArchetypeTree))
        {
            ProtagonistName = Protagonist,
            Units = context.Find<IUnitArchetypes>(),
            Shown = () => treeList,
            Visited = screens.Interlude,
            Describe = () => settings.Current.IsOn(CampMenusFeature.ArchetypeTreeDescription),
            Tables = archetypeTables,
            ValuesOn = () => settings.Current.IsOn(CampMenusFeature.ArchetypeTreeValues),
        };
        screens.Observe(archetypeTree);
        events.ObserveSerials(archetypeTree);
        context.Cursors.Observe(archetypeTree);
        treeList = ArchetypeTreeListWiring.Register(context, reader, archetypeTree);
        // The Akademeia's archetype change, by the text it fetches, while tested (#1973); off, its positions.
        var archetypeChange = new ArchetypeChangeFocus(
            serials, library, context.Output(CampMenusFeature.ArchetypeChange).Through(reader), cleaner);
        screens.Observe(archetypeChange);
        events.ObserveSerials(archetypeChange);
        context.Cursors.Observe(archetypeChange);
        screens.Observe(new TestedScreensFallback(
            [ArchetypeChangeFocus.Screen], () => settings.Current.IsOn(CampMenusFeature.ArchetypeChange), menuSpeech));
        // The level-up point screen's member, stats and points, while tested (#624).
        var levelUp = new LevelUpFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(CampMenusFeature.LevelUpPoints))
        {
            ProtagonistName = Protagonist,
            MemberName = context.Names.Character,
        };
        screens.Observe(levelUp);
        // The Status menu's own point screen: the same fields, with the values now from the party's base stats, while
        // tested (#1917's census). Unit n is character n (docs/findings/menu-values-party-unit-static.md).
        var statusPoints = new StatusPointsFocus(
            serials, menuSpeech, cleaner, () => settings.Current.IsOn(CampMenusFeature.StatusPoints))
        {
            ProtagonistName = Protagonist,
            MemberName = context.Names.Character,
            BaseStats = character => context.BattleParty.Member(character)?.Stats,
        };
        screens.Observe(statusPoints);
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
        screens.Observe(new CalendarFocus(Repeated(CampMenusFeature.Calendar))
        {
            SayMonth = () => settings.Current.IsOn(CampMenusFeature.CalendarMonth),
            DayEvents = (month, day) =>
                settings.Current.IsOn(CampMenusFeature.CalendarEvents)
                    && context.CalendarEventLabels(month, day) is { } labels
                    ? CalendarEvents.Names(labels, library, cleaner.Clean)
                    : [],
        });
        // The Equipment screens name their rows from the block of names the game fetches for the focused character (#217).
        // Each cursor record ends the block (#216). The equipment tables, from the player's own archive on the first
        // input read with the screens on, name the item list's rows by item ID (#923) and give the stats (#932), both
        // while the screens are tested.
        context.AddControls(settings.Input(CampMenusFeature.EquipmentMenu, new StartOnFirstInput(equipmentTables.Start)));
        var equipmentFocus = new EquipmentFocus(
            serials, Repeated(CampMenusFeature.EquipmentMenu), cleaner)
        {
            Equipment = equipmentTables,
            EquipmentOn = () => settings.Current.IsOn(CampMenusFeature.EquipmentMenu),
            ProtagonistName = Protagonist,
            // The swap's rows are character IDs (#1105).
            MemberName = context.Names.Character,
            DescriptionsOn = () => settings.Current.IsOn(CampMenusFeature.GearDescriptions),
            // The rank on R3, from unit 1 or the unit the row's name matches, while tested (#935).
            Ranks = context.Find<IUnitArchetypes>() is { } units ? new MemberRanks(units, context.Names.Character) : null,
            RanksOn = () => settings.Current.IsOn(CampMenusFeature.EquipmentMenu)
                && settings.Current.IsOn(CampMenusFeature.EquipmentRank),
            // An item row's change against the worn item and its wearers, from the party's units, while tested (#157).
            Party = context.BattleParty,
            ChangesOn = () => settings.Current.IsOn(CampMenusFeature.EquipmentMenu)
                && settings.Current.IsOn(CampMenusFeature.EquipmentChanges),
        };
        screens.Observe(equipmentFocus);
        events.ObserveSerials(equipmentFocus);
        // The archetype list's rows by class ID, with the character's rank in each, while tested (#1917's census); off,
        // its name and positions through the menus' speech.
        screens.Observe(new EquipArchetypeFocus(serials, menuSpeech, cleaner,
            () => settings.Current.IsOn(CampMenusFeature.EquipmentMenu)
                && settings.Current.IsOn(CampMenusFeature.EquipmentArchetypes))
        {
            Units = context.Find<IUnitArchetypes>(),
        });
        // The Item menu's archetype pick, worded as the archetype list, while tested (#1917's census); off, its name and
        // positions through the menus' speech.
        screens.Observe(new ItemArchetypeFocus(serials, menuSpeech, cleaner,
            () => settings.Current.IsOn(CampMenusFeature.ItemArchetypes))
        {
            Units = context.Find<IUnitArchetypes>(),
        });
        context.Cursors.Observe(equipmentFocus);
        // The Skill (#215) and Party, Status and Tactics (#218) screens, each behind its own setting while tested.
        // Its focus lines are kept for the repeat binding too (#1761).
        var skillLookups = new SkillMenuLookups(
            () => settings.Current, () => context.Find<BattleListAdditions>(), serials, cleaner, context.BattleParty);
        var skillRanks = context.Find<IUnitArchetypes>() is { } skillUnits
            ? new MemberRanks(skillUnits, context.Names.Character) : null;
        var skillFocus = new SkillFocus(
            serials, focusedRow.Tap(context.Output(CampMenusFeature.SkillMenu).Through(reader)), cleaner)
        {
            ProtagonistName = Protagonist,
            SayPositions = SayPositions,
            On = () => settings.Current.IsOn(CampMenusFeature.SkillMenu),
            // The battle skill list's cost lookup, behind its own testing setting (#1104).
            CostOf = skillLookups.CostOf,
            // "Battle only", "passive" and "not enough MP" (#159), each behind its own testing setting.
            RefusalOf = skillLookups.RefusalOf,
            UnitOf = (row, name) => row == 0 ? MemberRanks.ProtagonistUnit
                : name is null ? null : skillRanks?.UnitOf(name),
            // A Synthesis's partner needs from the same tables, behind its own testing setting (#1104).
            NeedsOf = skillLookups.NeedsOf,
        };
        screens.Observe(skillFocus);
        events.ObserveSerials(skillFocus);
        context.Cursors.Observe(skillFocus);
        StatusPage? statusPage = null;
        var partyFocus = new PartyFocus(serials, Repeated(CampMenusFeature.PartyMenu), cleaner)
        {
            MillisecondsNow = context.Clock,
            ProtagonistName = Protagonist,
            PartySlots = context.BattleParty,
            DetailsOn = () => settings.Current.IsOn(CampMenusFeature.PartyMenu),
            LevelOn = () => settings.Current.IsOn(CampMenusFeature.PartyLevel),
            Log = log is null ? null : text => log.Requested("CampParty", text),
            StatusPageOpen = () => statusPage!.Open,
        };
        screens.Observe(partyFocus);
        events.ObserveSerials(partyFocus);
        context.Cursors.Observe(partyFocus);
        // The Status page, which has no cursor record, by the pad (#218, #156), while tested.
        // Its stats add each equipped item's bonus, so it starts the Equipment tables' read too (#156).
        context.AddControls(settings.Input(CampMenusFeature.StatusPage, new StartOnFirstInput(equipmentTables.Start)));
        // Its EXP to the next level comes from the game's level table, read once the setting is first on (#1412).
        var levelExp = new LevelExpSource(
            context.OpenArchive, line => log?.Requested("LevelExp", line), context.Background);
        context.AddControls(settings.Input(CampMenusFeature.StatusExpToNext, new StartOnFirstInput(levelExp.Start)));
        var conditionNames = new ConditionNames(context.FilePositions);
        // No cursor record says the page opened, so its line ends the row behind it (#1761).
        statusPage = new StatusPage(
            serials, focusedRow.Ending(Repeated(CampMenusFeature.StatusPage, PartyFocus.Status.ScreenClass)), cleaner, partyFocus)
        {
            MenusOpen = () => screens.MenusOpen,
            Equipment = () => equipmentTables.Tables,
            ExpToNextOn = () => settings.Current.IsOn(CampMenusFeature.StatusExpToNext),
            OpenedDirectlyOn = () => settings.Current.IsOn(CampMenusFeature.StatusPageDirect),
            LevelExp = () => levelExp.Table,
            ConditionName = conditionNames.Name,
        };
        events.ObserveSerials(statusPage);
        context.Cursors.Observe(statusPage);
        // Off, as tested features are by default, they still say "n of total" as an unknown screen would (spec #211).
        screens.Observe(new TestedScreensFallback(
            SkillFocus.Screens, () => settings.Current.IsOn(CampMenusFeature.SkillMenu), menuSpeech));
        screens.Observe(new TestedScreensFallback(
            PartyFocus.Screens, () => settings.Current.IsOn(CampMenusFeature.PartyMenu), menuSpeech));
        return new CampScreens(
            shopFocus, itemFocus, quickHelp, questFocus, followerFocus, settingsHelp, archetypeTree, archetypeFacts, levelUp, statusPoints,
            equipmentFocus, skillFocus, partyFocus, statusPage, Protagonist);
    }
}
