using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The menus project's features, each with its own on/off key in the settings file (#661, #784). A new
/// feature gets a member here as <c>DialogueFeature</c> describes, and a gate in <see cref="MenusModule"/>.</summary>
public enum MenusFeature
{
    /// <summary>The menus' focus and the details key (#94, #97, #214).</summary>
    [SettingKey("speech", "menus", "Menus", Order = 1010, Description = "The title menu, the main menu, the quick " +
        "menu, Settings, the difficulty list, yes or no questions and any other menu. Off also leaves the details key " +
        "to the game.")]
    Menus,

    /// <summary>The Return to title dialog's question, before its Yes and No (#810, #1089). Separate from the menus
    /// while it is tested.</summary>
    [SettingKey("speech", "returnToTitleQuestion", "Return to title question", Order = 1013,
        Description = "The question Return to title asks before Yes and No, from the quick menu or the System menu. "
            + "Needs `menus`.")]
    ReturnToTitleQuestion,

    /// <summary>The question and buttons of the "Skip?" menu in a 2D cutscene (#809). Separate from the menus while it
    /// is tested.</summary>
    [SettingKey("speech", "skipSceneQuestion", "Skip scene question", Order = 1015,
        Description = "The question and its two buttons when Start, Escape or a mouse click opens the skip menu in a " +
            "cutscene.")]
    SkipSceneQuestion,

    /// <summary>The quick menu row's help line on the details key (#907). Separate from the menus while it is tested.
    /// </summary>
    [SettingKey("speech", "quickMenuHelp", "Quick menu help", Order = 1017, Description =
        "The quick menu's help line for the focused row, such as \"Use an item\", on the details key (F3, or R3 on the " +
        "pad). Needs `menus`.")]
    QuickMenuHelp,

    /// <summary>The quick menu's help line after the row, on each focus move (#907): the full way, where the details
    /// key is the brief way.</summary>
    [SettingKey("speech", "quickMenuHelpOnFocus", "Quick menu help on focus", Testing = true, Order = 1018,
        Description = "The quick menu's help line said after each row as the focus moves, without pressing the details " +
        "key. Off says the row alone. Needs `quickMenuHelp`.")]
    QuickMenuHelpOnFocus,

    /// <summary>An item's or worn gear's description on the details key (#907). Separate from the item and equipment
    /// menus while it is tested.</summary>
    [SettingKey("speech", "gearDescriptions", "Item and gear descriptions", Order = 1052,
        Description = "The description of the focused row on the Item screen, and of the gear worn in a slot on the " +
        "Equipment screen, on the details key (F3, or R3 on the pad); with `equipmentMenu` on, also the gear's stats and " +
        "the gear focused in a slot's list. Needs `menus`.")]
    GearDescriptions,

    /// <summary>Battle's skill and item lists, row by row (#247). Separate from the menus.</summary>
    [SettingKey("speech", "battleLists", "Lists", Order = 1040, Description = "Battle's skill and item lists, " +
        "row by row. Separate from `menus`.")]
    BattleLists,

    /// <summary>Battle lists' rows named from a whole view the game fetched again, as after a wrap (#737). Separate
    /// from the battle lists while it is tested.</summary>
    [SettingKey("speech", "battleListViews", "List views", Order = 1045, Description =
        "Names the rows of battle's skill and item lists after a wrap to the bottom, not only their positions. Needs " +
        "`battleLists`.")]
    BattleListViews,

    /// <summary>The battle item list's tab names (#851). Separate from the battle lists while it is tested.</summary>
    [SettingKey("speech", "battleItemTabs", "Item tabs", Order = 1046, Description =
        "The tab's name when the battle item list opens or you switch tabs with LB or RB. Needs `battleLists`.")]
    BattleItemTabs,

    /// <summary>The battle item list's counts (#937). Passed by ear, so on by default.</summary>
    [SettingKey("speech", "battleItemCounts", "Item counts", Order = 1051, Description =
        "How many of each item you hold, said after its name in the battle item list. Needs `battleLists`.")]
    BattleItemCounts,

    /// <summary>Battle's Analyse screen (#255). Separate from the battle lists while it is tested.</summary>
    [SettingKey("speech", "battleAnalyse", "Analyse screen", Order = 1053, Description =
        "Battle's Analyse screen: the enemy's name, its level, HP and found affinities, each of its skills, and on " +
        "the details key the skill's description and the enemy's spoils. Affinities need `battleAffinities`.")]
    BattleAnalyse,

    /// <summary>Battle's Order menu and its Tactics submenu (#771). Separate from the menus while it is tested.</summary>
    [SettingKey("speech", "battleOrderMenu", "Order menu", Order = 1047, Description =
        "Battle's Order menu, opened with LB, and its Tactics submenu.")]
    BattleOrderMenu,

    /// <summary>Battle's Retry and other confirm prompts (#262, #257), their question and Yes or No.</summary>
    [SettingKey("speech", "battleConfirms", "Confirm prompts", Order = 1048, Description =
        "Battle's Retry and confirm prompts: the question, then Yes or No.")]
    BattleConfirms,

    /// <summary>The Item screen's focus (#216). Separate from the menus while it is tested.</summary>
    [SettingKey("speech", "itemMenu", "Item menu", Order = 1050, Description = "The Item screen's " +
        "rows and its party-member list.")]
    ItemMenu,

    /// <summary>The Item screen's counts (#158). Separate from the Item menu while it is tested.</summary>
    [SettingKey("speech", "itemMenuCounts", "Item menu counts", Order = 1056, Description =
        "How many of each item you hold, said after its name in the Item screen's list. Needs `itemMenu`.")]
    ItemMenuCounts,

    /// <summary>The Item screen's target HP and MP (#158), while tested.</summary>
    [SettingKey("speech", "itemTargetVitals", "Item target HP and MP", Testing = true, Order = 1058, Description =
        "When you choose who to use an item on, each member's HP and MP after their name. Needs `itemMenu`.")]
    ItemTargetVitals,

    /// <summary>The Item screen's gear stats on the details key (#932), while tested: read from the equipment tables,
    /// not yet heard against the screen.</summary>
    [SettingKey("speech", "itemMenuStats", "Item menu gear stats", Order = 1057, Description =
        "A weapon's Attack and Hit, or armour's and gear's Defence and Evasion, said before its description on the " +
        "Item screen's details key (F3, or R3 on the pad). Needs `itemMenu` and `gearDescriptions`.")]
    ItemMenuStats,

    /// <summary>The Calendar's day grid (#193). Separate from the menus.</summary>
    [SettingKey("speech", "calendar", "Calendar", Order = 1060, Description = "The Calendar's day grid.")]
    Calendar,

    /// <summary>The month the Calendar shows (#193); passed by ear, on by default.</summary>
    [SettingKey("speech", "calendarMonth", "Calendar month", Order = 1061, Description =
        "The month the Calendar shows, on opening it and when the month changes. Needs `calendar`.")]
    CalendarMonth,

    /// <summary>A Calendar day's events (#193); passed by ear, on by default.</summary>
    [SettingKey("speech", "calendarEvents", "Calendar events", Order = 1062, Description =
        "The events the Calendar lists for the focused day, such as Day of the Hero, after its date. Needs `calendar`.")]
    CalendarEvents,

    /// <summary>The quest list's names and an opened quest's description (#194). Separate from the menus while it is
    /// tested; off, the list says positions only.</summary>
    [SettingKey("speech", "questList", "Quest list", Order = 1065, Description = "Each quest's name " +
        "on the quest list, and an opened quest's name and description. Needs `menus`.")]
    QuestList,

    /// <summary>The quest start screen (#1766): its kind, name, description and deadline as it opens. Tested until
    /// heard by ear.</summary>
    [SettingKey("speech", "questStart", "Quest start screen", Order = 1179, Description =
        "When a new quest's start screen opens, its kind, name, description and deadline. Not yet checked by ear. " +
        "Needs `menus`.")]
    QuestStart,

    /// <summary>A follower's rank-up splash (#199): the bond, the follower and rank, and each new ability as it opens.
    /// </summary>
    [SettingKey("speech", "followerRankUp", "Follower rank-up", Order = 1184, Description =
        "When a follower's bond starts or ranks up, \"New bond\" or \"Rank up\", the follower and rank, then each new " +
        "ability and its description. Needs `menus`.")]
    FollowerRankUp,

    /// <summary>The Followers list's names (#199). Separate from the menus while it is tested; off, the list says
    /// positions only.</summary>
    [SettingKey("speech", "followerList", "Follower list", Order = 1067, Description = "Each " +
        "follower's name, archetype and rank on the Followers list. Needs `menus`.")]
    FollowerList,

    /// <summary>The Archetype Tree's character pick and each archetype its cursor reaches (#220). Separate from the
    /// menus while it is tested; off, the pick says positions only.</summary>
    [SettingKey("speech", "archetypeTree", "Archetype Tree", Order = 1068, Description =
        "On the Archetype Tree, each character on the pick, then each archetype the cursor reaches, with its line " +
        "and rank; the details key (F3, or R3 on the pad) says whether it is studied or what it needs. Needs `menus`.")]
    ArchetypeTree,

    /// <summary>The Archetype Tree's descriptions on the details key (#933), while tested.</summary>
    [SettingKey("speech", "archetypeTreeDescription", "Archetype Tree descriptions", Order = 1097,
        Description = "On the Archetype Tree, the details key (F3, or R3 on the pad) says the archetype's description " +
        "before whether it is studied or what it needs. Needs `archetypeTree`.")]
    ArchetypeTreeDescription,

    /// <summary>The Archetype Tree's needed ranks and affinities on the details key (#160, #933), while tested.</summary>
    [SettingKey("speech", "archetypeTreeValues", "Archetype Tree ranks and affinities", Testing = true, Order = 1099,
        Description = "On the Archetype Tree, the details key (F3, or R3 on the pad) says the rank each needed " +
        "archetype must reach, then the archetype's affinities (\"weak to Fire, resists Wind\"). Needs `archetypeTree`.")]
    ArchetypeTreeValues,

    /// <summary>The Archetype Tree's list (#1728): the travel map list's keys step the tree's cursor from archetype to
    /// archetype in tree order. Tested until heard by ear.</summary>
    [SettingKey("speech", "archetypeTreeList", "Archetype Tree list", Order = 1098, Description =
        "On the Archetype Tree, the travel map list's keys move the cursor from archetype to archetype in tree order, " +
        "saying each one's name, line and rank, whether it is studied, and its position in the list. Not yet checked " +
        "by ear. Needs `archetypeTree`.")]
    ArchetypeTreeList,

    /// <summary>The level-up point screen's stats (#624). Separate from the menus while it is tested; off, the screen
    /// says positions only.</summary>
    [SettingKey("speech", "levelUpPoints", "Level-up points", Order = 1069, Description =
        "The level-up screen where you spend points: its heading and each stat's name, and the stat's description on " +
        "the details key. Needs `menus`.")]
    LevelUpPoints,

    /// <summary>The save and load screens' slots (#622). Separate from the menus.</summary>
    [SettingKey("speech", "saveSlots", "Save slots", Order = 1080, Description = "The save and load screens' slots.")]
    SaveSlots,

    /// <summary>Each save slot's place, level, playtime and date (#622, #773), and the details key's weekday and time of
    /// day (#934). Passed by ear, so on by default.</summary>
    [SettingKey("speech", "saveSlotDetails", "Save slot details", Order = 1081, Description =
        "Each save and load slot's place, level, playtime and date; the details key adds the weekday and time of day.")]
    SaveSlotDetails,

    /// <summary>The System rows with no pinned setting ID saying their value, by the ID learned at run time (#770).
    /// Separate from the menus while it is tested.</summary>
    [SettingKey("speech", "learnedSettingValues", "Learned setting values", Order = 1090,
        Description = "The System rows whose setting the mod has not pinned saying their value on change, learned as " +
        "you change them. Needs `menus`.")]
    LearnedSettingValues,

    /// <summary>The game settings rows whose setting was pinned for #1087 saying their value on focus, before any change.
    /// Separate from the menus while it is tested.</summary>
    [SettingKey("speech", "settingsValues", "Game settings values", Order = 1091, Description =
        "The game's settings rows saying their current value as you reach them, before you change it; the Sound, Graphics "
        + "and Display rows their names; and the Screen Brightness screen its level, then each new level. Needs `menus`.")]
    SettingsValues,

    /// <summary>The game's own settings rows' help line on the details key (#560, #907). Separate from the menus while it
    /// is tested.</summary>
    [SettingKey("speech", "settingsHelp", "Settings help", Order = 1095, Description =
        "The game's help line for the focused row on a Settings page, on the details key (F3, or R3 on the pad). The " +
        "line is the one the game fetched for the row, so a row you have not moved to yet says no more. Needs `menus`.")]
    SettingsHelp,

    /// <summary>Key Configuration's bindings and rebinding (#589, #564). Separate from the menus while it is tested.
    /// </summary>
    [SettingKey("speech", "keyConfigBindings", "Key Configuration bindings", Order = 1096, Description =
        "On the game's Key Configuration page, each action's key, mouse button or controller button and its place, " +
        "the device and sub-tab names when they change, the prompt when you rebind, and only the new key once it is " +
        "set. A controller button not yet checked is said by its number. Off says the action " +
        "and its column and row. Needs `menus`.")]
    KeyConfigBindings,

    /// <summary>The name entry screen (#585).</summary>
    [SettingKey("speech", "nameEntry", "Name entry", Order = 1100, Description = "The name entry screen: its title, " +
        "each letter you type, and when a name is refused.")]
    NameEntry,

    /// <summary>The name entry's read-back key (#585). Separate from the name entry while it is tested.</summary>
    [SettingKey("speech", "nameReadBack", "Name read-back", Order = 1105, Description = "On the " +
        "name entry screen, the details button (R3) saying the name typed so far. Needs `nameEntry`.")]
    NameReadBack,

    /// <summary>The pad's A as Enter on the name entry screen (#1106, ADR 0028), the mod's one translated press.
    /// Testing until a by-ear check on a pad.</summary>
    [SettingKey("speech", "nameEntryPadEnter", "Name entry A as Enter", Order = 1106,
        Description = "On the name entry screen, pressing A on the pad also presses Enter once, so you can finish " +
        "typing a name with only a controller. Nothing else is pressed for you, and A on other screens is unchanged.")]
    NameEntryPadEnter,

    /// <summary>The on-screen keyboard for name entry on a pad (#870, ADR 0028). Testing until a by-ear check.</summary>
    [SettingKey("speech", "nameEntryKeyboard", "Name entry on-screen keyboard", Order = 1107,
        Description = "On the name entry screen, a pad press opens a spoken keyboard: the D-pad moves, A types, B " +
        "deletes, Y capitals, X reads the name, Start finishes. It offers a ready name first: Alex for your own name, Will for the protagonist's. The keyboard " +
        "keeps working beside it. Needs `nameEntry`.")]
    NameEntryKeyboard,

    /// <summary>The Equipment screen's focus (#217). Passed by ear, so on by default.</summary>
    [SettingKey("speech", "equipmentMenu", "Equipment menu", Order = 1110, Description = "The " +
        "Equipment screen's slots and gear.")]
    EquipmentMenu,

    /// <summary>The Equipment character list's rank on the details key (#935), while tested.</summary>
    [SettingKey("speech", "equipmentRank", "Equipment rank", Order = 1112, Description = "On the " +
        "Equipment character list, the details button (R3) saying the member's archetype rank. Needs `equipmentMenu`.")]
    EquipmentRank,

    /// <summary>The Equipment item list's stat changes and wearers (#157), while tested.</summary>
    [SettingKey("speech", "equipmentChanges", "Equipment changes", Testing = true, Order = 1108, Description = "On " +
        "the Equipment item list, each item saying what it changes against the worn one (\"Attack up 20, Hit down " +
        "5\") and who else wears it. Needs `equipmentMenu`.")]
    EquipmentChanges,

    /// <summary>The Skill screen's focus (#215).</summary>
    [SettingKey("speech", "skillMenu", "Skill menu", Order = 1114, Description = "The Skill " +
        "screen's characters, their skills and the Archetype or Synthesis tab, and a skill's description on the " +
        "details key (F3, or R3 on the pad).")]
    SkillMenu,

    /// <summary>A skill's cost after its name in the camp Skill list (#1104); passed by ear, on by default.</summary>
    [SettingKey("speech", "skillMenuCosts", "Skill menu costs", Order = 1113, Description = "Says " +
        "what a skill costs after its name in the camp Skill list, such as \"3 MP\", as the battle skill list does. " +
        "Needs `skillMenu` and `battleSkillCosts`.")]
    SkillMenuCosts,

    /// <summary>A Synthesis's partner needs on the camp Skill list's details key (#1104), while tested.</summary>
    [SettingKey("speech", "skillMenuSynthesisNeeds", "Skill menu Synthesis needs", Order = 1111,
        Description = "On the camp Skill list, the details key (F3, or R3 on the pad) says after a Synthesis's " +
        "description which archetypes its partners need, such as \"Needs a partner from Knight or Warrior\". Needs " +
        "`skillMenu` and `battleSkillCosts`.")]
    SkillMenuSynthesisNeeds,

    /// <summary>The skill list that opens after a battle when a member learns a skill (#219), while tested.</summary>
    [SettingKey("speech", "newSkillView", "New skill view", Order = 1115, Description = "After a " +
        "battle, the archetype's skill list that opens when a member learns a skill: the member, each skill, the " +
        "Archetype, Inherited or Synthesis tab, and a skill's description on the details key (F3, or R3 on the pad).")]
    NewSkillView,

    /// <summary>The Party, Status and Tactics screens' focus (#218, #1101, #1103).</summary>
    [SettingKey("speech", "partyMenu", "Party menu", Order = 1116, Description = "The Party " +
        "screen's members with their HP, MP and row, a member's Status page, and the Tactics options, the details key " +
        "(F3, or R3 on the pad) saying the one focused's description.")]
    PartyMenu,

    /// <summary>The Party screen's members' levels (#1101), read from their unit records, while tested.</summary>
    [SettingKey("speech", "partyLevel", "Party levels", Order = 1117, Description = "On the Party " +
        "screen, each member's level after their name.")]
    PartyLevel,

    /// <summary>The camp Status page (#218, #156): the character and their values on opening and on each switch, while
    /// tested.</summary>
    [SettingKey("speech", "statusPage", "Status page", Order = 1118, Description = "On a member's " +
        "Status page (Y on Party), their name, level, stats with equipment, EXP and conditions, and again for " +
        "each character LB and RB switch to.")]
    StatusPage,

    /// <summary>The Status page's EXP to the next level (#1412), from the game's level table, in place of the total
    /// EXP; passed by ear, on by default.</summary>
    [SettingKey("speech", "statusExpToNext", "Status page EXP to next level", Order = 1119,
        Description = "On a member's Status page, the EXP they still need for their next level, as the page shows " +
        "it, instead of their total EXP.")]
    StatusExpToNext,

    /// <summary>The Status page opened by a field script with no Party list before it (#1691), while tested: which
    /// screen the script opens is not yet heard.</summary>
    [SettingKey("speech", "statusPageDirect", "Status page from scripts", Order = 1122,
        Description = "When a chest or event opens a member's Status page without the Party list, their name and " +
        "values, as on Y.")]
    StatusPageDirect,

    /// <summary>The travel map's destinations (#545).</summary>
    [SettingKey("speech", "travelMap", "Travel map", Order = 1120, Description = "Each destination on the travel map.")]
    TravelMap,

    /// <summary>The travel map's destination list (#1579): keys that jump the pin from place to place, nearest first,
    /// and the map's opening line. Tested until heard by ear.</summary>
    [SettingKey("speech", "travelMapList", "Travel map list", Order = 1121, Description = "On the " +
        "travel map, keys that jump the pin from place to place, nearest first, saying each one's name, quests and " +
        "position in the list, and a line on opening. Not yet checked by ear. Needs `travelMap`.")]
    TravelMapList,

    /// <summary>The System menu's rows (#733). Separate from the menus.</summary>
    [SettingKey("speech", "systemMenu", "System menu", Order = 1130, Description = "The System menu's rows.")]
    SystemMenu,

    /// <summary>The shop's top menu and its Buy and Sell lists (#736, #197). Separate from the menus while it is
    /// tested.</summary>
    [SettingKey("speech", "shopMenu", "Shop menu", Order = 1140, Description = "The shop's top menu " +
        "and its Buy and Sell lists.")]
    ShopMenu,

    /// <summary>A shop row's description on the details key (#197, #907). Separate from the shop menu while it is
    /// tested.</summary>
    [SettingKey("speech", "shopDescriptions", "Shop item descriptions", Order = 1141, Description =
        "The description of the focused row in the shop's Buy and Sell lists, on the details key (F3, or R3 on the " +
        "pad). Needs `shopMenu`.")]
    ShopDescriptions,

    /// <summary>A shop row's price and owned count, the quantity step's count and total, and a purchase's or sale's
    /// result (#197). Separate from the shop menu while it is tested: the values are read from memory at offsets not
    /// yet checked live.</summary>
    [SettingKey("speech", "shopValues", "Shop prices and quantities", Order = 1142, Description =
        "Each Buy and Sell row's price and how many you own (\"Tonic, 120 money, owned 3, 2 of 14\"), and on the " +
        "quantity step the count and the total as they change (\"3, total 360 money\"), and after a purchase or sale the total and the money left (\"Total 360 money, 1140 money " +
        "left\"). Needs `shopMenu`.")]
    ShopValues,

    /// <summary>The place name the field shows on arriving (#586).</summary>
    [SettingKey("speech", "placeNames", "Place names", Order = 1150, Description = "The place name the game shows as " +
        "you arrive somewhere.")]
    PlaceNames,

    /// <summary>The field map's name strip in a release build (#586): the name "where am I" knows for the place the
    /// strip is set to. Separate from <see cref="PlaceNames"/> while it is tested: that the strip's id is the map id
    /// those names are kept by is not yet heard.</summary>
    [SettingKey("speech", "fieldMapPlace", "Field map place", Order = 1151, Description =
        "The region and area when the field map opens on a place, such as \"Tradia Desert, Sandstorm Barrens\", from the " +
        "names \"where am I\" knows.")]
    FieldMapPlace,

    /// <summary>The field's autosave notice (#543).</summary>
    [SettingKey("speech", "autosaveNotice", "Autosave notice", Order = 1155, Description =
        "\"Autosaving\" when the game autosaves in the field, after the dialogue or line before it.")]
    AutosaveNotice,

    /// <summary>The item-get banner's item names (#542), while tested.</summary>
    [SettingKey("speech", "itemGetNotice", "Item pickups", Order = 1156, Description = "\"Got\" " +
        "and the item's name when you pick up an item in the field or are handed one in a scene.")]
    ItemGetNotice,

    /// <summary>A member gaining an archetype (#625), while tested.</summary>
    [SettingKey("speech", "newArchetype", "New archetypes", Order = 1157, Description = "\"New " +
        "archetype\", the member and the archetype's name when a member awakens to or learns an archetype.")]
    NewArchetype,

    /// <summary>Tutorial pop-ups and the repeat of their page (#118).</summary>
    [SettingKey("speech", "tutorials", "Tutorials", Order = 1170, Description = "Tutorial pop-ups: the title, the " +
        "page count and each page. Off also leaves the repeat key to repeat dialogue, not the pop-up's page.")]
    Tutorials,

    /// <summary>The System &gt; Tutorials list's titles (#806). Separate from the menus while it is tested; off, the
    /// list says positions only.</summary>
    [SettingKey("speech", "tutorialList", "Tutorial list", Order = 1172, Description = "Each " +
        "tutorial's title on the Tutorials lists of the System menu and the quick menu. Needs `menus`.")]
    TutorialList,

    /// <summary>The mod's own guidance after a chapter 1 tutorial pop-up's last page (#1030).</summary>
    [SettingKey("speech", "tutorialGuidance", "Tutorial guidance", Order = 1173, Description = "After " +
        "the last page of some chapter 1 tutorial pop-ups, what the mod says on that screen or system, such as what " +
        "it says in the field or on the save screen. Needs `tutorials`.")]
    TutorialGuidance,

    /// <summary>The key help's binding after a tutorial pop-up's last page (#806).</summary>
    [SettingKey("speech", "tutorialKeyHint", "Tutorial key hint", Order = 1174, Description = "After " +
        "a tutorial pop-up's last page, how to hear the mod's keys for where you are, since a tutorial may ask for a " +
        "button the mod changes. Needs `tutorials` and `keyHelp`.")]
    TutorialKeyHint,

    /// <summary>The System &gt; Story list's titles and its entries' pop-ups (#1454). Separate from the menus while it is
    /// tested; off, the list says positions only and the pop-up nothing.</summary>
    [SettingKey("speech", "storyList", "Story list", Order = 1175, Description = "Each entry's title " +
        "on the Story lists of the System menu and the quick menu, and an opened entry's title and pages. Needs " +
        "`menus` for the lists.")]
    StoryList,

    /// <summary>The Memorandum list's entry titles (#1087), passed by ear 2026-12-05 run 3 (recorded on #1087); off, the list says positions only.</summary>
    [SettingKey("speech", "memorandumList", "Memorandum list", Order = 1176, Description = "Each entry's title on " +
        "the Memorandum list. Needs `menus`.")]
    MemorandumList,

    /// <summary>An opened Memorandum entry's title and text, one page at a time (#1087), while tested.</summary>
    [SettingKey("speech", "memorandumEntries", "Memorandum entries", Order = 1177, Description =
        "An opened Memorandum entry's title and text, one page at a time. Needs `memorandumList`.")]
    MemorandumEntries,

    /// <summary>The Memorandum tab's name on entering the list and on each tab switch (#1726).
    /// </summary>
    [SettingKey("speech", "memorandumTabs", "Memorandum tabs", Order = 1178, Description =
        "The Memorandum tab's name, such as \"Nature\", on opening the list and on each tab switch. " +
        "Needs `memorandumList`.")]
    MemorandumTabs,

    /// <summary>The load message's success line (#661, the maintainer's decision of 2026-11-24): "Metaphor
    /// accessibility loaded" as the game starts. Said from start-up, not a feature module; a refusal or a failure is
    /// said whatever this is.</summary>
    [SettingKey("speech", "loadMessage", "Load message", Order = 1219, Description = "\"Metaphor accessibility " +
        "loaded\" as the game starts. Off leaves it out; a line saying the mod is off, or that part of it couldn't " +
        "start, is always said.")]
    LoadMessage,

    /// <summary>The first-launch welcome (#617). Whether it has been said is <c>welcomed</c>.</summary>
    [SettingKey("speech", "welcome", "Welcome", Order = 1220, Description = "The welcome on the title screen the " +
        "first time the game starts with the mod: the mod's version and the field keys.")]
    Welcome,

    /// <summary>The notice when speech moves between a screen reader and the Windows voice (#1331).</summary>
    [SettingKey("speech", "speechMoves", "Speech moves", Order = 1221, Description = "\"Speech moved to the Windows " +
        "voice\" when your screen reader stops answering, and \"Speech is back on NVDA\" when it answers again, each " +
        "said once on the new voice.")]
    SpeechMoves,

    /// <summary>The first-launch setup after the welcome (#876).</summary>
    [SettingKey("speech", "firstLaunchSetup", "First-launch setup", Order = 1225, Description =
        "After the welcome, the first time the game starts with the mod: says that speech works, asks for full or " +
        "brief speech (Enter or A for full, with positions such as 3 of 37; Escape or B for brief, without), saves " +
        "it, and says where the mod's settings and key help are. Any other key skips it. The mod's settings menu " +
        "runs it again from its Setup section. While it asks, the game gets no keys or buttons.")]
    FirstLaunchSetup,

    /// <summary>The mod's own spoken settings menu (#754).</summary>
    [SettingKey("speech", "settingsMenu", "Settings menu", Order = 1230, Description = "The mod's " +
        "own settings menu, opened with F2, or LT and RT held then View on the pad, on any screen. Up and Down move, " +
        "Left and Right change the setting and save it at once, Left for off or less and Right for on or more, Enter " +
        "or A turns a setting over, F or R3 says what it does, and Escape or B closes. " +
        "While it is open the game gets no keys or buttons.")]
    SettingsMenu,

    /// <summary>The settings menu's "Hear the sounds" rows, in Sounds and volume (#906, #651, #1174).</summary>
    [SettingKey("speech", "soundLibrary", "Hear the sounds", Order = 1238,
        Description = "In the mod's settings menu, under Sounds and volume, Hear the sounds lists every mod sound cue " +
        "and plays it as you focus it or press Enter or A, with its name and what it means. Needs `settingsMenu`.")]
    SoundLibrary,

    /// <summary>The help key, which says the mod's keys for where the player is (#868).</summary>
    [SettingKey("speech", "keyHelp", "Key help", Order = 1240, Description = "The help key, F1, or " +
        "LT and RT held then Y on the pad: says the mod's keys that work where you are now, with their current " +
        "bindings.")]
    KeyHelp,

    /// <summary>The screen keys key, which says the game's keys for the screen, then the mod's (#1029).</summary>
    [SettingKey("speech", "screenKeys", "Screen keys", Order = 1241, Description = "The screen keys " +
        "key, F11: says the game's keys for the screen you are on, with your bindings from Key Configuration, then the " +
        "mod's keys that work there. Off leaves F11 to the game.")]
    ScreenKeys,

    /// <summary>The screen keys line, said as each menu screen opens (#1029).</summary>
    [SettingKey("speech", "screenKeysOnOpen", "Screen keys on open", Order = 1243, Description =
        "As a menu screen opens, after its own line, the line the screen keys key says: the game's keys for that " +
        "screen, then the mod's. Each different line once per opening of the menus, so menus with the same keys say them " +
        "once. Works with the key itself off; with it on, `menuKeysOnOpen` can go off, as this says the same keys.")]
    ScreenKeysOnOpen,

    /// <summary>The mod's keys for menus, said as the game's menus open (#1029).</summary>
    [SettingKey("speech", "menuKeysOnOpen", "Menu keys on open", Order = 1242, Description =
        "As the game's menus open, after the first screen's own line, the mod's keys that work in menus, with your " +
        "bindings. Not on the title screen. Off leaves them to the help key.")]
    MenuKeysOnOpen,

    /// <summary>Controller buttons stop ongoing speech (#1036), excluding triggers and held chord modifiers.</summary>
    [SettingKey("speech", "padSpeechStop", "Controller buttons stop speech", Order = 1245,
        Description = "Pressing a controller button stops whatever announcement is being read before what that button " +
        "brings up is said. Triggers (LT and RT) and held chord buttons (LB and RB) do not stop speech.")]
    PadSpeechStop,

    /// <summary>The brightness screen's confirm question, before its Yes and No (#562). Separate from the menus while it
    /// is tested.</summary>
    [SettingKey("speech", "brightnessQuestion", "Brightness question", Order = 1014,
        Description = "The question B on the Screen Brightness setting asks before Yes and No. Needs `menus`.")]
    BrightnessQuestion,

    /// <summary>Each New Game difficulty's description (#1271). Passed by ear, so on by default.</summary>
    [SettingKey("speech", "difficultyDescriptions", "Difficulty descriptions", Order = 1019,
        Description = "What each difficulty on New Game's list says about itself, said after its name and again on the " +
        "details key (F3, or R3 on the pad). Needs `menus`.")]
    DifficultyDescriptions,

    /// <summary>The mark key, which writes a marker to the report log (#597).</summary>
    [SettingKey("report", "markKey", "Mark key", Order = 3000, Description = "The mark key, F8: writes a numbered " +
        "marker with the time to the report log and plays the mark sound; on the controller, hold LT and RT, then Menu, for a " +
        "second. Off leaves F8 and the pad chord to the game.")]
    MarkKey,

    /// <summary>The report log's list of screens and focus moves the mod said nothing for (#597).</summary>
    [SettingKey("report", "silentScreens", "Silent screen list", Order = 3010, Description = "Lists in the report " +
        "log each screen and each move in a menu that the mod said nothing for.")]
    SilentScreens,
}
