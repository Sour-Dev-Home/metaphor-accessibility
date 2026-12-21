using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The battle project's features, each with its own on/off key in the settings file (#661, #784). A new
/// feature gets a member here as <c>DialogueFeature</c> describes, and a gate in <see cref="BattleModule"/>.</summary>
public enum BattleFeature
{
    /// <summary>Each battle hit said as it lands, the status key and the enemy HP keys (#247, #631, #767).</summary>
    [SettingKey("speech", "battleHits", "Hits", Order = 1020, Description = "Each battle hit as it lands, the " +
        "battle status key and the enemy HP keys. Off also leaves those keys to the game.")]
    BattleHits,

    /// <summary>", knocked out", ", defeated" and ", revived" after a hit's number (#254). Separate from the hits.</summary>
    [SettingKey("speech", "battleOutcomes", "Outcomes", Order = 1030, Description = "\"Knocked out\", " +
        "\"defeated\" or \"revived\" after a battle hit's number. Needs `battleHits`.")]
    BattleOutcomes,

    /// <summary>One line per battle action instead of one per hit (#1449, #855): the move's name as it starts (#1709),
    /// then the numbers and the exceptions by name, said once the action's hits are in. Testing.</summary>
    [SettingKey("speech", "battleActionLines", "One line per action", Order = 1021, Description =
        "Says each battle action's result as one line once its hits are in, instead of a line per hit: \"98, " +
        "170, 148, 125. Hulkenberg weak. Basilio Anxiety.\" A party member left under a quarter of max HP gets their " +
        "HP at the end, and an enemy's bar is said in eighths when it drops. A single hit on one target keeps its " +
        "own line. Each line with damage plays the placed hit sound first, one per target hit (at most three, spaced, left to " +
        "right), whatever `battleHitSpeech` says. The turn line waits for these lines. The move and the target you " +
        "chose are said as the move starts, \"Skill on Spear Foe\", so the line after the hits gives only the result, " +
        "\"533 damage, weak\"; an enemy's move says its name at the start and its target with the result. Needs " +
        "`battleHits`.")]
    BattleActionLines,

    /// <summary>", critical", ", weak" or ", resist" after a hit's number, from the popup's style (#695) and kind
    /// (#1763). Testing.</summary>
    [SettingKey("speech", "battleHitStyle", "Critical, weak and resist", Order = 1029, Description =
        "\"Critical\", \"weak\" or \"resist\" after a battle hit's number when the hit was one. Needs `battleHits`.")]
    BattleHitStyle,

    /// <summary>The switch for the "sounds" and "both" levels of <see cref="BattleChoices.HitResult"/> (#2284): a short
    /// sound per action for its most notable hit result. Testing: off, those levels act as "words".</summary>
    [SettingKey("speech", "battleHitSounds", "Hit result sounds", Testing = true, Order = 1029, Description =
        "Unlocks the \"sounds\" and \"both\" levels of `battleHitResult`: after an action line's hit sound, a short " +
        "sound for the action's most notable result, weak, critical, nulled, resist or missed. Off, those levels act " +
        "as \"words\". Needs `battleActionLines`.")]
    BattleHitSounds,

    /// <summary>The switch for the "numbers" and "both" levels of <see cref="BattleChoices.HitSpeech"/> (#855, #664),
    /// Testing: off, those levels act as "summary" and the settings menu doesn't offer them.</summary>
    [SettingKey("speech", "battleHitNumbers", "Hit numbers only", Order = 1032, Description =
        "Unlocks the \"numbers\" and \"both\" levels of `battleHitSpeech`: the number alone, or the summary too, with " +
        "the hit sound placed from the left for the first enemy or party member through to the right for the last. " +
        "Off, those levels act as \"summary\". With `battleActionLines` on, every line plays the placed sound anyway. " +
        "Needs `battleHits`.")]
    BattleHitNumbers,

    /// <summary>The battle's enemy list from its start (#750, #253): hits numbered by the list, the enemy HP keys
    /// stepping through every enemy, hit or not, with "n of total", and the next key saying the targeted enemy only
    /// (#1725).</summary>
    [SettingKey("speech", "battleEnemyList", "Enemy list", Order = 1034, Description =
        "Numbers a battle's enemies from its start, so the first hit already says \"Second enemy\", and `J` and `L` " +
        "take in every enemy, hit or not. `K`, or its pad chord, says only the enemy the target cursor is on, or was " +
        "last on: its HP, place and affinities, the same each press; \"No enemy selected\" before any target this " +
        "battle. Needs `battleHits`.")]
    BattleEnemyList,

    /// <summary>The enemies numbered left to right as they stand on screen (#1447), by each enemy's world X
    /// (docs/findings/battle-enemy-screen-x-on-the-unit.md); the list order when it can't be read.</summary>
    [SettingKey("speech", "battleScreenOrder", "Enemies left to right", Order = 1022, Description =
        "Numbers a battle's enemies left to right as they stand on screen, so the leftmost is \"First enemy\" and " +
        "\"1 of 3\" on the target cursor, the hit lines, the action lines and the enemy keys. When their places " +
        "can't be read, the enemy list's order stands. Needs `battleEnemyList`.")]
    BattleScreenOrder,

    /// <summary>A key per party slot (#1719, <see cref="PartySlotKeys"/>), with a pair that picks what it says.</summary>
    [SettingKey("speech", "battlePartyKeys", "Party member keys", Order = 1023, Description =
        "In a battle, holding `1`, `2`, `3` and `4` says party members 1 to 4 by party slot, or LB held with " +
        "`X`, `A`, `B` and `Menu` on the pad; a tap of `1` to `3` is still the game's Retry, Status or Auto-Battle " +
        "(`sharedKeys.holdTime`), and `4` speaks at once. `'` and `;`, or LB with View for the next, pick what they say " +
        "(`battlePartyDetail`): everything, HP only, MP only, or ailments only, kept between sessions. A " +
        "knocked-out member is said as knocked out, an empty slot as empty. Needs `battleHits`.")]
    BattlePartyKeys,

    /// <summary>Buffs and debuffs with their turns on the party member keys' lines (#1734), from the unit's stage and
    /// turn bytes. Testing: which chapter 1 skills set them, and that the turns count down as read, are checked by ear.
    /// </summary>
    [SettingKey("speech", "battlePartyBuffs", "Party buffs and debuffs", Testing = true, Order = 1025, Description =
        "The party member keys also say each member's buffs and debuffs with the turns left, before the " +
        "ailments: \"Strohl Attack up, 2 turns, Poison\". Attack, defence, and hit and evasion; \"2 levels\" when " +
        "one is stacked. Needs `battlePartyKeys`.")]
    BattlePartyBuffs,

    /// <summary>An enemy's buffs, debuffs and ailments on the enemy keys' and the look key's lines (#164,
    /// <see cref="EnemyStatus"/>), from its unit record as the party member keys read a member's. Testing: that the
    /// words match what the game shows for an enemy is checked by ear.</summary>
    [SettingKey("speech", "battleEnemyConditions", "Enemy conditions and buffs", Testing = true, Order = 1026,
        Description = "The enemy keys and the look key also say what the enemy has now: its buffs and debuffs with " +
        "the turns left, then its ailments, \"Defence down, 2 turns, Poison\". Nothing is added when it has none. " +
        "Needs `battleEnemyKeys` or `battleEnemyLooks`.")]
    BattleEnemyConditions,

    /// <summary>A buff, debuff or ailment wearing off by itself (#164, <see cref="WearOffLines"/>), for party members
    /// and enemies, one line per burst in place of the game's nameless banners. Passed by ear on 2026-12-17 (#1165).
    /// </summary>
    [SettingKey("speech", "battleWearOffs", "Wearing off", Order = 1027,
        Description = "When a buff, debuff or ailment runs out at the start of a unit's turn, says who lost what in one " +
        "line, \"Wore off: Strohl attack up; Second enemy, Poison\", instead of the game's banners, which name no " +
        "one. Needs `battleBanners`.")]
    BattleWearOffs,

    /// <summary>Who a boost or drop landed on (#1971, <see cref="StatChangeLines"/>), for party members and enemies, one
    /// line per action in place of the game's nameless banners. Passed by ear 2026-12-15.</summary>
    [SettingKey("speech", "battleStatChanges", "Stat changes", Order = 1028,
        Description = "When a skill or item raises or lowers attack, defence, hit or evasion, says who it landed on in " +
        "one line, \"Strohl attack up; Second enemy, defence down\", instead of the game's banner, which names no one. " +
        "Needs `battleBanners`.")]
    BattleStatChanges,

    /// <summary>The enemy HP keys starting from the enemy the target cursor is on (#253), read through the cursor's
    /// vtable slot.</summary>
    [SettingKey("speech", "battleEnemyTarget", "Targeted enemy first", Order = 1033,
        Description = "After the target cursor moves to an enemy, `J` says that enemy first, then steps on " +
        "from it, and `L` starts from it. Needs `battleEnemyList`.")]
    BattleEnemyTarget,

    /// <summary>The battle target said by name as it moves (#253), from the enemy name the battle fetches for it
    /// (<see cref="TargetNames"/>).</summary>
    [SettingKey("speech", "battleTargetSpeech", "Target cursor", Order = 1031, Description =
        "As the target moves, says the name of the enemy it's on and its place (\"Sword Scourge, 2 of 3\"). It " +
        "never cuts other speech: it waits its turn, and a newer move replaces a name still waiting. Not said " +
        "again when a menu opens with the target unchanged. A skill that hits several enemies says their names, " +
        "each kind once. Not yet its HP.")]
    BattleTargetSpeech,

    /// <summary>Enemy numbering started afresh when a battle ends (#750). Separate from the hits while it is tested.
    /// </summary>
    [SettingKey("speech", "battleNumberReset", "Number reset", Order = 1035, Description =
        "Numbers each battle's enemies from \"First enemy\", not on from the battle before. Needs `battleHits`.")]
    BattleNumberReset,

    /// <summary>K and J step through the enemies hit, saying each one's HP, and L says them all (#767). Separate from
    /// the pad's chords, each waiting for its by-ear check.</summary>
    [SettingKey("speech", "battleEnemyKeys", "Enemy keys", Order = 1036, Description = "In a " +
        "battle, `K` and `J` step to the next or previous enemy hit and say its HP; `L` says every one's. Needs " +
        "`battleHits`.")]
    BattleEnemyKeys,

    /// <summary>The pad's enemy HP chords (#767): LB held with D-pad Down, Up or Right, as
    /// <see cref="BattleEnemyKeys"/>'s K, J and L (#2075; Up is previous as in the field, and Left is the command wheel's). LB opens Tactics as it goes down,
    /// so it reaches the game only when let go with no chord (#811). Passed by ear on 2026-11-24 (build 2fdf9f63).
    /// </summary>
    [SettingKey("speech", "battleEnemyPad", "Enemy pad chords", Order = 1037, Description =
        "In a battle, `LB` held with D-pad `Down`, `Up` or `Right` does what `K`, `J` and `L` do. `LB` tapped " +
        "alone opens " +
        "Tactics when you let go. Needs `battleHits`.")]
    BattleEnemyPad,

    /// <summary>The command wheel read aloud (#252, the maintainer's decision of 2026-11-24): its commands and the
    /// button or key for each, on <c>C</c>, LB held with D-pad Left, or R3 held (#1094, #2075).</summary>
    [SettingKey("speech", "battleCommandWheel", "Command wheel", Order = 1083, Description =
        "In a battle, `F6` or `9`, or `LB` held with D-pad `Left`, or `R3` held, says the command wheel's commands with the " +
        "key or button for each: the keyboard's keys on `F6`, the controller's buttons on the chord and `R3`. A quick " +
        "`R3` press still reaches the game (Auto Battle); `commandWheelHold` sets how long a hold is. Needs " +
        "`battleHits`.")]
    BattleCommandWheel,

    /// <summary>No effect since enemy HP is said in eighths of its bar, never as a number (the maintainer's decision of
    /// 2026-12-04, <see cref="BattleEnemyHp.Line"/>); was the "of &lt;max HP&gt;" in it (#854). Kept so saved settings
    /// keep loading as they did.</summary>
    [SettingKey("speech", "battleEnemyMaxHp", "Enemy max HP", Order = 1038, Description = "No effect: enemy HP " +
        "is said in eighths of its bar, as the game shows it, never as a number.")]
    BattleEnemyMaxHp,

    /// <summary>A key that says the party's HP and MP in a battle (#692): <c>M</c>, or LT and RT with D-pad Right (#1787).
    /// </summary>
    [SettingKey("speech", "battleHpMp", "HP and MP key", Order = 1039, Description = "In a " +
        "battle, `M` says each party member's HP and MP. Needs `battleHits`.")]
    BattleHpMp,

    /// <summary>A key that says what an enemy looks like (#699), from the mod's own hand-written descriptions.</summary>
    [SettingKey("speech", "battleEnemyLooks", "Enemy looks", Order = 1082, Description = "In a " +
        "battle, `I` or `F3`, the \"tell me more\" key, says what the enemy the enemy keys are on looks like, from " +
        "descriptions written for the mod. An " +
        "enemy with none yet says so. Needs `battleHits`.")]
    BattleEnemyLooks,

    /// <summary>A skill's HP or MP cost after its name in the battle skill and Synthesis lists (#692 (b), #260), from
    /// the game's skill tables.</summary>
    [SettingKey("speech", "battleSkillCosts", "Skill costs", Order = 1041, Description =
        "Says what a skill costs after its name in the battle skill list and Synthesis list, such as \"4 MP\" or " +
        "\"88 HP\" (a percent of the member's max HP, once a hit has shown it). The Synthesis list says its turn " +
        "icons too. Needs `battleLists`.")]
    BattleSkillCosts,

    /// <summary>"Weak" after a battle skill whose element is a found weakness of the current target (#165), from the
    /// game's tables and its record of found affinities.</summary>
    [SettingKey("speech", "battleSkillWeak", "Skill Weak tag", Order = 1055, Description =
        "Says \"Weak\" after a skill in the battle skill list when its element is a weakness you have found on the " +
        "enemy you are targeting, as the Weak tag on screen shows; with `battleAffinitiesFoundOnly` off, any " +
        "weakness. Needs `battleLists`.")]
    BattleSkillWeak,

    /// <summary>The battle Synthesis list's rows, as the skill list's (#260).</summary>
    [SettingKey("speech", "battleSynthesis", "Synthesis list", Order = 1042, Description =
        "Says each Synthesis in battle by name with its position, and `F` reads its description. Needs " +
        "`battleLists`.")]
    BattleSynthesis,

    /// <summary>An enemy's found affinities after its line on the enemy keys and the target cursor (#164, #255), from
    /// the game's enemy tables.</summary>
    [SettingKey("speech", "battleAffinities", "Affinities", Order = 1043, Description =
        "After an enemy's HP on `K`, `J` and the target cursor, says the affinities the game shows you have found: " +
        "\"weak to Fire, resists Ice\". Needs `battleEnemyKeys` or `battleTargetSpeech`.")]
    BattleAffinities,

    /// <summary>Only the affinities found in play, as the screen shows them (the maintainer's decision of 2026-11-24 on
    /// #164). Off says every affinity in the game's tables, found or not.</summary>
    [SettingKey("speech", "battleAffinitiesFoundOnly", "Affinities found only", Order = 1044, Description =
        "The affinities line says only what the game shows you have found. Off reveals every affinity from " +
        "the game's tables, found or not. Needs `battleAffinities`.")]
    BattleAffinitiesFoundOnly,

    /// <summary>The Order menu's Party screen (#258): each battle member's name, HP, MP and row (#922).</summary>
    [SettingKey("speech", "battlePartyScreen", "Party screen", Order = 1049, Description =
        "On the battle Order menu's Party screen, says each member's name, HP, MP and front or back row with their " +
        "position, and the " +
        "name of each reserve ally you can swap in.")]
    BattlePartyScreen,

    /// <summary>The Party screen's reserve rows' HP, MP and row (#1102), read from their unit records. Passed by ear 2026-12-05.
    /// </summary>
    [SettingKey("speech", "battleReserveHealth", "Reserve health", Order = 1246, Description =
        "On the battle Party screen's reserve list, each ally's HP, MP and front or back row after their name. Needs " +
        "`battlePartyScreen`.")]
    BattleReserveHealth,

    /// <summary>The new row when the player moves a party member between rows in battle (#259, #2145), and who came in
    /// for whom on a swap with the reserve (#258).</summary>
    [SettingKey("speech", "battleFormation", "Formation", Order = 1078, Description =
        "In a battle, says \"Strohl, back row\" when you move a party member between the front and back row, and " +
        "\"Strohl, in for Hulkenberg\" when a reserve ally is swapped in.")]
    BattleFormation,

    /// <summary>The skill a move banner shows, by name (#954), from the game's skill tables.</summary>
    [SettingKey("speech", "battleMoveNames", "Move names", Order = 1073, Description = "Says " +
        "the skill a battle's move banner shows as it is used, an enemy's or the party's own, before its hits.")]
    BattleMoveNames,

    /// <summary>The item a battle's item banner shows, by name (#1272).</summary>
    [SettingKey("speech", "battleItemBanners", "Item banners", Order = 1087, Description = "Says " +
        "the item a battle's item banner shows as it is used, such as \"Poison Stinger\", before its hits.")]
    BattleItemBanners,

    /// <summary>The in-turn situation banner: a boss warning, a stat change (#692, #661).</summary>
    [SettingKey("speech", "battleBanners", "Banners", Order = 1070, Description = "The short " +
        "banner during a battle turn: a boss warning, a stat change.")]
    BattleBanners,

    /// <summary>The name in a banner such as "Bow Scourge Malmorta cannot move due to Stun!" (#739), from message
    /// variable slot 0.</summary>
    [SettingKey("speech", "battleBannerNames", "Banner names", Order = 1071, Description =
        "Says who a battle banner is about: \"Bow Scourge Malmorta cannot move due to Stun!\". Off leaves the name " +
        "out. Needs `battleBanners`.")]
    BattleBannerNames,

    /// <summary>"Your turn, 4 actions" or "Enemy turn" as each side's turn starts (#252).</summary>
    [SettingKey("speech", "battleTurnLine", "Turn line", Order = 1072, Description = "Says " +
        "\"Your turn\" with the actions left, or \"Enemy turn\", as each side's turn starts in a battle.")]
    BattleTurnLine,

    /// <summary>"Half turn gained" or "Turn lost" before a mid-turn icon count (#695). Testing: measured against an
    /// ordinary action's cost, a lead from docs/findings/turn-icon-count-changes-static.md.</summary>
    [SettingKey("speech", "battleTurnGains", "Turn gains", Order = 1088, Description = "Says " +
        "\"Half turn gained\" or \"Turn lost\" before the actions left when an action gives back or costs more " +
        "than an ordinary one, as a weakness or a critical does. Needs `battleTurnLine`.")]
    BattleTurnGains,

    /// <summary>"Rowan's turn, 550 max HP" as the command panel opens for each member (#252). Testing: the panel's
    /// member and the state it opens in are leads from docs/findings/battle-command-panel-static.md.</summary>
    [SettingKey("speech", "battleMemberTurn", "Member turn", Order = 1092, Description = "Says " +
        "whose turn it is in a battle, with their HP and any condition, as the commands open for each party member: " +
        "\"Rowan's turn, 550 max HP\".")]
    BattleMemberTurn,

    /// <summary>"Ambushed" when the enemy strikes first (#626).</summary>
    [SettingKey("speech", "battleStart", "Start", Order = 1074, Description = "Says " +
        "\"Ambushed\" when a battle starts with the enemy striking first.")]
    BattleStart,

    /// <summary>"Victory", "Escaped" or "Defeated" as a battle ends (#166).</summary>
    [SettingKey("speech", "battleEnd", "End", Order = 1076, Description = "Says " +
        "\"Victory\", \"Escaped\" or \"Defeated\" as a battle ends.")]
    BattleEnd,

    /// <summary>"Gained 30 MAG and 240 money" after a won battle (#166), from the purse at its start and end.</summary>
    [SettingKey("speech", "battleRewards", "Rewards", Order = 1077, Description = "After a " +
        "won battle, says the money and MAG it gained: \"Gained 30 MAG " +
        "and 240 money\".")]
    BattleRewards,

    /// <summary>The EXP and archetype EXP a won battle awards (#166, #921, #1092), the party units' rise across it, said
    /// in the money line as the results close, when the units' EXP rises (2026-12-01 capture).</summary>
    [SettingKey("speech", "battleRewardExp", "Reward EXP", Order = 1079, Description = "As the " +
        "results close, adds the EXP and archetype EXP a won battle gave to the money line: \"Gained 1067 " +
        "experience, 467 archetype experience, 1559 MAG, and 444 money\". Needs `battleRewards`.")]
    BattleRewardExp,

    /// <summary>The rewards line from the results screen's own numbers, said while the screen is up (#1092), instead of
    /// from the purse's rise after it closes.</summary>
    [SettingKey("speech", "battleResultsScreen", "Results while shown", Order = 1089, Description =
        "Says the rewards line while the results screen is up, from the screen's own numbers, instead of after " +
        "it closes. Needs `battleRewards`; the EXP needs `battleRewardExp`.")]
    BattleResultsScreen,

    /// <summary>The results screen's text after a won battle (#921), from the messages it fetches by serial.</summary>
    [SettingKey("speech", "battleResultsText", "Results text", Testing = true, Order = 1084, Description =
        "Once said the results screen's text after \"Victory\" and the rewards; says nothing now, as the " +
        "screen shows none of what it fetched.")]
    BattleResultsText,

    /// <summary>"Hulkenberg's archetype ranked up, 9 to 10" after a won battle (#1093), from the units' ranks at its
    /// start and end.</summary>
    [SettingKey("speech", "battleRankUps", "Rank ups", Order = 1085, Description = "After a " +
        "won battle, says each member whose archetype ranked up, with the old and new rank: \"Hulkenberg's " +
        "archetype ranked up, 9 to 10\".")]
    BattleRankUps,

    /// <summary>"Strohl leveled up, 11 to 12" after a won battle (#166), from the units' levels at its start and end.
    /// </summary>
    [SettingKey("speech", "battleLevelUps", "Level ups", Order = 1093, Description = "After a " +
        "won battle, says each member who leveled up, with the old and new level: \"Strohl leveled up, 11 to 12\".")]
    BattleLevelUps,

    /// <summary>How many enemies start a battle stunned (#772, #626), from their condition bits as the start wipe
    /// plays.</summary>
    [SettingKey("speech", "battleStartStun", "Start stun", Order = 1075, Description = "As " +
        "a battle starts, says how many enemies are stunned: \"All 3 enemies stunned\" or \"1 of 3 enemies " +
        "stunned\".")]
    BattleStartStun,

    /// <summary>A condition a hit gives or ends (#164, #1273), by the game's own name for it ("Second enemy, Poison",
    /// "Poison ends, on Second enemy"), else its bit's number, while a by-ear run checks each name.</summary>
    [SettingKey("speech", "battleConditions", "New conditions", Order = 1086, Description = "When " +
        "a hit gives an enemy or party member a new condition, says the game's name for it: \"Second enemy, Poison\". " +
        "When one ends, says which and on whom: \"Poison ends, on Second enemy\". " +
        "Which name goes with which condition is still being checked. A condition the game has no name for is said " +
        "by number, \"Enemy, new condition 3\".")]
    BattleConditions,

    /// <summary>"Battle!" when a battle starts without an ambush (#696), as after a field strike.</summary>
    [SettingKey("speech", "battleBegins", "Battle!", Order = 1094, Description = "Says " +
        "\"Battle!\" when a battle starts without an ambush, as when you strike a field enemy into a battle.")]
    BattleBegins,

    /// <summary>"Auto battle on, Let them decide" and "Auto battle off" as Auto Battle starts and stops (#257), from the
    /// battle Gui's Auto Battle byte and the party's tactic word, both read statically.</summary>
    [SettingKey("speech", "battleAutoBattle", "Auto battle", Testing = true, Order = 1063, Description = "Says " +
        "\"Auto battle on\" and the party's tactic when Auto Battle starts, and \"Auto battle off\" when it stops, " +
        "also when a battle ends with it on.")]
    BattleAutoBattle,

    /// <summary>"Retried to turn 2" after a retry (#262), from the battle package's retry flag and player-turn count.
    /// </summary>
    [SettingKey("speech", "battleRetry", "Retry", Testing = true, Order = 1064, Description = "After a retry, " +
        "says the turn the battle went back to: \"Retried to turn 2\".")]
    BattleRetry,

    /// <summary>A battle's own objective (#2024), from the mission kind and the battle's story flags.</summary>
    [SettingKey("speech", "battleObjective", "Objective", Testing = true, Order = 1065, Description = "In a " +
        "battle with an objective of its own, such as beating one enemy, says it once on your first turn, after " +
        "any scripted battle lines, and again only if it changes: \"Objective:\", then the game's words. The battle " +
        "status key says it again after the HP.")]
    BattleObjective,
}
