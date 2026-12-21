using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The camp, quest and map screens' features (the Item, Equipment, Skill, Party and Status screens, the
/// Calendar, quests, followers, the Archetype Tree, level-up points and the travel map), each with its own on/off key
/// in the settings file (#661, #784): split from <see cref="MenusFeature"/> to keep that file short (#1429). The
/// settings keys, their order and their defaults are unchanged. <see cref="CampScreensWiring"/> and
/// <see cref="MenusModule"/> gate on these.</summary>
public enum CampMenusFeature
{
    /// <summary>An item's or worn gear's description on the details key (#907). Separate from the item and equipment
    /// menus while it is tested.</summary>
    [SettingKey("speech", "gearDescriptions", "Item and gear descriptions", Order = 1052,
        Description = "The description of the focused row on the Item screen, and of the gear worn in a slot on the " +
        "Equipment screen, on the details key (F3, or R3 on the pad); with `equipmentMenu` on, also the gear's stats and " +
        "the gear focused in a slot's list. Needs `menus`.")]
    GearDescriptions,

    /// <summary>The Item screen's focus (#216). Separate from the menus while it is tested.</summary>
    [SettingKey("speech", "itemMenu", "Item menu", Order = 1050, Description = "The Item screen's " +
        "rows and its party-member list.")]
    ItemMenu,

    /// <summary>The Item screen's counts (#158). Separate from the Item menu while it is tested.</summary>
    [SettingKey("speech", "itemMenuCounts", "Item menu counts", Order = 1056, Description =
        "How many of each item you hold, said after its name in the Item screen's list. Needs `itemMenu`.")]
    ItemMenuCounts,

    /// <summary>The Item screen's target HP and MP, a refused use's reason and a use's result (#158), while tested.
    /// </summary>
    [SettingKey("speech", "itemTargetVitals", "Item target HP and MP", Testing = true, Order = 1058, Description =
        "When you choose who to use an item on, each member's HP and MP after their name; on a refused use, " +
        "\"Can't use\" and the target's HP and MP; and after a use, only what changed (\"HP up 120 to 300\"). " +
        "Needs `itemMenu`.")]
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

    /// <summary>The quest list's per-row state and "No Deadline", and the type on the details key (#194), while tested:
    /// tied to its row by the order of the fetches, seen on one opening.</summary>
    [SettingKey("speech", "questRowState", "Quest row state", Testing = true, Order = 1195, Description =
        "On the quest list, each quest's state, such as Accepted, and No Deadline when it has none, after its name; " +
        "the details key says its type. Said only when every row of the list gave its state. Not yet checked by ear. " +
        "Needs `questList`.")]
    QuestRowState,

    /// <summary>Where a Follower or a quest's giver is now, on the details key (#2246), while tested: the placements'
    /// gates are read from the data, the Followers' guessed, and none is heard in the game yet.</summary>
    [SettingKey("speech", "whereNow", "Where people are now", Testing = true, Order = 1196, Description =
        "On the Followers list and the quest list, the details key (F3, or R3 on the pad) also says where the focused " +
        "follower or quest giver is now, such as \"In the town now\", or when they are around, such as \"Not around now; " +
        "in the town at night\". A line ends \"unconfirmed\" while its data is guessed, as for every follower. " +
        "Says nothing when it can't tell. " +
        "Needs `followerList` or `questList`.")]
    WhereNow,

    /// <summary>The barracks' bounty counter's names and rewards, while tested: no session has opened it yet.</summary>
    [SettingKey("speech", "bountyCounter", "Bounty counter", Testing = true, Order = 1066, Description =
        "On the bounty counter, each bounty's name and money reward before its position. Not yet checked by ear. " +
        "Needs `menus`.")]
    BountyCounter,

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

    /// <summary>A follower's ability list (#1917), while tested: its rows are named from the follower's ability labels
    /// in an order not yet checked live.</summary>
    [SettingKey("speech", "followerAbilities", "Follower abilities", Testing = true, Order = 1127, Description =
        "A follower's ability list, opened from the Followers list: each ability's name and the rank that brings it, " +
        "and \"locked\" when the bond hasn't reached it (\"Kind Words, rank 3, locked, 2 of 8\").")]
    FollowerAbilities,

    /// <summary>The Akademeia's top menu (#1917), while tested: its rows' names are not known yet.</summary>
    [SettingKey("speech", "akademeiaMenu", "Akademeia menu", Testing = true, Order = 1128, Description =
        "The Akademeia's menu: \"Akademeia\" as it opens, then each row's position (\"Akademeia, 1 of 4\").")]
    AkademeiaMenu,

    /// <summary>The prep screen before setting out (#1917), while tested: its rows' names are not known yet.</summary>
    [SettingKey("speech", "prepScreen", "Prep screen", Testing = true, Order = 1131, Description =
        "The prep screen a quest's details lead to: \"Prep screen\" as it opens, then each row's position " +
        "(\"Prep screen, 1 of 3\").")]
    PrepScreen,

    /// <summary>The recruitment menu (#1917), while tested: where it opens and its rows' names are not known yet.
    /// </summary>
    [SettingKey("speech", "recruitmentMenu", "Recruitment menu", Testing = true, Order = 1132, Description =
        "The two-row recruitment menu: \"Recruitment menu\" as it opens, then each row's position " +
        "(\"Recruitment menu, 1 of 2\").")]
    RecruitmentMenu,

    /// <summary>The base's cooking list (#1917), while tested: its dishes' names are not read yet.</summary>
    [SettingKey("speech", "cookingList", "Cooking list", Testing = true, Order = 1133, Description =
        "The cooking list at the base: \"Cooking\" as it opens, then each dish's position (\"Cooking, 1 of 5\"), or " +
        "\"nothing to cook\".")]
    CookingList,

    /// <summary>The cooking confirm (#1917), while tested: which row is yes is not known yet.</summary>
    [SettingKey("speech", "cookingConfirm", "Cooking confirm", Testing = true, Order = 1134, Description =
        "The confirm after picking a dish: \"Cook this?\" as it opens, then each row's position " +
        "(\"Cook this?, 1 of 2\").")]
    CookingConfirm,

    /// <summary>The cooking quantity step (#2124), while tested: no session has opened it yet.</summary>
    [SettingKey("speech", "cookingQuantity", "Cooking quantity", Testing = true, Order = 1139, Description =
        "How many of a dish to cook: the dish as it opens, then each count, the most you can make and the " +
        "ingredients that many use (\"2, up to 5, uses 4 Flour, 2 Egg\").")]
    CookingQuantity,

    /// <summary>The Akademeia's skill inheritance screens (#2124), while tested: no session has opened them yet.</summary>
    [SettingKey("speech", "skillInheritance", "Skill inheritance", Testing = true, Order = 1147, Description =
        "The Akademeia's skill inheritance: who inherits, the slot, and each skill with its MAG cost (\"Skill, 500 " +
        "MAG, 1 of 12\"), or \"already on this archetype\".")]
    SkillInheritance,

    /// <summary>The Akademeia's Special Experiments screens (#2124), while tested: they open in later chapters.</summary>
    [SettingKey("speech", "specialExperiments", "Special Experiments", Testing = true, Order = 1148, Description =
        "The Akademeia's Special Experiments: the menu, each mask or vessel with the items it uses, how many to make, " +
        "and the confirm.")]
    SpecialExperiments,

    /// <summary>A follower's detail screen (#1917), while tested: that it opens on the list's focused follower is not
    /// known yet.</summary>
    [SettingKey("speech", "followerDetail", "Follower details", Testing = true, Order = 1135, Description =
        "A follower's detail screen, opened from the Followers list: \"Follower details\" and the follower as the " +
        "list says it, such as \"Follower details, Name, Archetype, rank 8\".")]
    FollowerDetail,

    /// <summary>The Royal Virtues screen opened from the field (#1917): each virtue's rank, and "max" at the top,
    /// said as it opens. Tested: the screen is known by the field's scene, and what it shows is not yet checked by ear.
    /// </summary>
    [SettingKey("speech", "royalVirtues", "Royal Virtues", Testing = true, Order = 1136, Description =
        "The Royal Virtues screen opened from the field: \"Royal Virtues\", then each virtue with its rank, and " +
        "\"max\" at the top rank. The repeat key says it again while the screen is up.")]
    RoyalVirtues,

    /// <summary>The Archetype Tree's character pick and each archetype its cursor reaches (#220). Separate from the
    /// menus while it is tested; off, the pick says positions only.</summary>
    [SettingKey("speech", "archetypeTree", "Archetype Tree", Order = 1068, Description =
        "On the Archetype Tree, each character on the pick, then each archetype the cursor reaches, with the " +
        "rank that character has earned in it or \"not studied\", or \"Unknown\" alone where the screen says so; " +
        "the details key (F3, or R3 on the pad) says whether it is studied or what it needs, " +
        "and for an \"Unknown\" one the follower and rank that unlock it. Needs `menus`.")]
    ArchetypeTree,

    /// <summary>The Archetype Tree's descriptions on the details key (#933), while tested.</summary>
    [SettingKey("speech", "archetypeTreeDescription", "Archetype Tree descriptions", Order = 1097,
        Description = "On the Archetype Tree, the details key (F3, or R3 on the pad) says the archetype's description " +
        "before whether it is studied or what it needs. Needs `archetypeTree`.")]
    ArchetypeTreeDescription,

    /// <summary>The Archetype Tree's needed ranks, MAG cost and affinities on the details key (#160, #933), while tested.
    /// </summary>
    [SettingKey("speech", "archetypeTreeValues", "Archetype Tree ranks, MAG and affinities", Testing = true, Order = 1101,
        Description = "On the Archetype Tree, the details key (F3, or R3 on the pad) says each archetype it needs " +
        "and the rank that one must reach and, if it isn't studied, the MAG it costs as the screen shows it, " +
        "discounts included (\"6900 MAG\"), then the archetype's affinities (\"weak to Fire, resists Wind\"). Needs " +
        "`archetypeTree`.")]
    ArchetypeTreeValues,

    /// <summary>The Archetype Tree's list (#1728): the travel map list's keys step the tree's cursor from archetype to
    /// archetype in tree order. Tested until heard by ear.</summary>
    [SettingKey("speech", "archetypeTreeList", "Archetype Tree list", Order = 1098, Description =
        "On the Archetype Tree, the travel map list's keys (U and Y, or LB held with D-pad Down and Up) move the " +
        "cursor from archetype to archetype in tree order, saying each one's name, the rank the character has earned " +
        "in it or \"not studied\" (\"Unknown\" alone where the screen says so), and its position in " +
        "the list. LB alone switches character when you let it go. Not " +
        "yet checked by ear. Needs `archetypeTree`.")]
    ArchetypeTreeList,

    /// <summary>The level-up point screen's stats (#624). Separate from the menus while it is tested; off, the screen
    /// says positions only.</summary>
    [SettingKey("speech", "levelUpPoints", "Level-up points", Order = 1069, Description =
        "The level-up screen where you spend points: its heading and each stat's name, and the stat's description on " +
        "the details key. Needs `menus`.")]
    LevelUpPoints,

    /// <summary>The Status menu's own point screen (#1917's census). Passed by ear on 2026-12-17 (#1165).</summary>
    [SettingKey("speech", "statusPoints", "Status menu points", Order = 1059, Description =
        "The Status menu's screen for spending stat points: each stat's name, its value now and after the points put " +
        "in, and the points left; the stat's description on the details key. Needs `menus`.")]
    StatusPoints,

    /// <summary>The Equipment screen's focus (#217). Passed by ear, so on by default.</summary>
    [SettingKey("speech", "equipmentMenu", "Equipment menu", Order = 1110, Description = "The " +
        "Equipment screen's slots and gear.")]
    EquipmentMenu,

    /// <summary>The Equipment character list's rank on the details key (#935), while tested.</summary>
    [SettingKey("speech", "equipmentRank", "Equipment rank", Order = 1112, Description = "On the " +
        "Equipment character list, the details button (R3) saying the member's archetype rank. Needs `equipmentMenu`.")]
    EquipmentRank,

    /// <summary>The Equipment item list's stat changes and wearers, and the equip's result (#157), while tested.
    /// </summary>
    [SettingKey("speech", "equipmentChanges", "Equipment changes", Testing = true, Order = 1108, Description = "On " +
        "the Equipment item list, each item saying what it changes against the worn one (\"Attack up 20, Hit down " +
        "5\") and who else wears it; back on the slots after equipping, what you equipped and who it was swapped " +
        "with. Needs `equipmentMenu`.")]
    EquipmentChanges,

    /// <summary>The Equipment menu's archetype list (#1917's census), while tested.</summary>
    [SettingKey("speech", "equipmentArchetypes", "Equipment archetype list", Testing = true, Order = 1124,
        Description = "On the Equipment menu's list for changing archetype, each archetype's name, its rank for the " +
        "character, and whether it is the current one. Needs `equipmentMenu`.")]
    EquipmentArchetypes,

    /// <summary>The Item menu's archetype pick (#1917's census), while tested.</summary>
    [SettingKey("speech", "itemArchetypes", "Item archetype pick", Testing = true, Order = 1129, Description =
        "The list an item opens to choose one of a character's archetypes: each archetype's name, its rank for the " +
        "character, and whether it is the current one (\"Warrior, rank 4, current, 2 of 3\").")]
    ItemArchetypes,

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

    /// <summary>"Battle only" after a skill the camp Skill list can't use (#159), while tested.</summary>
    [SettingKey("speech", "skillMenuBattleOnly", "Skill menu battle only", Testing = true, Order = 1109,
        Description = "On the camp Skill list, says \"battle only\" after a skill that can only be used in battle, " +
        "such as an attack spell, so it can't be used from the menu. Needs `skillMenu` and `battleSkillCosts`.")]
    SkillMenuBattleOnly,

    /// <summary>"Not enough MP" after a skill the focused member can't pay for (#159), while tested.</summary>
    [SettingKey("speech", "skillMenuNotEnoughMp", "Skill menu not enough MP", Testing = true, Order = 1123,
        Description = "On the camp Skill list, says \"not enough MP\" after a skill the member has too little MP " +
        "for, so it can't be used now. Needs `skillMenu` and `battleSkillCosts`.")]
    SkillMenuNotEnoughMp,

    /// <summary>The skill list that opens after a battle when a member learns a skill (#219), while tested.</summary>
    [SettingKey("speech", "newSkillView", "New skill view", Order = 1115, Description = "After a " +
        "battle, the archetype's skill list that opens when a member learns a skill: the member, each skill, the " +
        "Archetype, Inherited or Synthesis tab, and a skill's description on the details key (F3, or R3 on the pad).")]
    NewSkillView,

    /// <summary>An archetype's details with one tab, as the Archetype Tree opens in chapter 1, and the rank and
    /// affinities every details view opens with (#1973). Passed by ear 2026-12-17.</summary>
    [SettingKey("speech", "archetypeDetails", "Archetype details", Order = 1137, Description =
        "An archetype's details where it has one tab, as from the Archetype Tree early in the game: \"Archetype " +
        "details\", the archetype, the character and each skill. Each archetype's details also say its rank for the " +
        "character and its affinities as they open, such as \"Rank 2, weak to Fire\". The Akademeia's study page " +
        "names every skill as it opens, and the details key (F3, or R3 on the pad) reads all their descriptions. " +
        "Needs `newSkillView`.")]
    ArchetypeDetails,

    /// <summary>The Akademeia's screen that changes a character's archetype (#1973). Passed by ear 2026-12-17.</summary>
    [SettingKey("speech", "archetypeChange", "Archetype change", Order = 1138, Description =
        "When the Akademeia changes a character's archetype: the question with Yes or No, or the notice that the " +
        "equipment changed, with the archetype and the new equipment.")]
    ArchetypeChange,

    /// <summary>The archetype an open details view switches to, as battle's archetype change may (#1917's census),
    /// while tested.</summary>
    [SettingKey("speech", "archetypeSwitch", "Archetype switch", Testing = true, Order = 1102, Description =
        "In an archetype's skill list, such as the one Archetype opens in a battle, says the archetype's name when " +
        "the list moves to another archetype.")]
    ArchetypeSwitch,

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

    /// <summary>The travel map's trip line (#2201): the trip's days from where the player is and whether the destination
    /// is open, from our own travel data, while tested: neither is yet heard against the screen.</summary>
    [SettingKey("speech", "travelMapTrips", "Travel map trip days", Testing = true, Order = 1125, Description =
        "On the travel map, after each destination, how many days the trip takes and whether the place is open now, " +
        "as the mod's own travel data gives them; not yet checked against the screen. For now only the first " +
        "region's map. Needs `travelMap`.")]
    TravelMapTrips,

    /// <summary>The travel map's quests by state (#2242), from our own quest data and the quests' states, while tested.
    /// </summary>
    [SettingKey("speech", "travelMapQuests", "Travel map quests", Testing = true, Order = 1148, Description =
        "On the travel map, after a destination's name, the quests there to hand in, under way and to take, with " +
        "their names, as the mod works them out from its own quest data; not yet checked against the screen. Needs " +
        "`travelMap`.")]
    TravelMapQuests,

    /// <summary>The repeat binding on the screens that speak through their own output (#1761): Item, the Equipment lists,
    /// Tactics, Calendar, the save and load lists, the shop and the travel map. Testing until heard by ear.</summary>
    [SettingKey("speech", "repeatMoreScreens", "Repeat on more screens", Testing = true, Order = 1253,
        Description = "The repeat key (R, or X on the pad) says the focused row again on the Item, Tactics and Calendar " +
        "screens, the Equipment item lists, the save and load lists, the shop, the travel map, skill inheritance, Purify, " +
        "the appraisal results, the cooking count and Special Experiments too. On Party, " +
        "Status, the Equipment members and slots, and the shop's Sell list, the game uses X, so the button says " +
        "nothing there and R still repeats. A button you moved the repeat to that the screen doesn't use repeats " +
        "too. Needs `repeatRow`.")]
    RepeatMoreScreens,
}
