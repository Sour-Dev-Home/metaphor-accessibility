using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field project's features, each with its own on/off key in the settings file (#661, #784). A new
/// feature gets a member here as <c>DialogueFeature</c> describes, and a gate in <see cref="FieldModule"/>. The sound
/// settings are in <see cref="SoundFeature"/>, the walking ones in <see cref="WalkFeature"/> and the examine and naming
/// ones in <see cref="ExamineFeature"/>, so a new setting goes in the one for its area (#2185).</summary>
public enum FieldFeature
{
    /// <summary>The nearby list and its pad steps (#181).</summary>
    [SettingKey("field", "nearby", "Nearby list", Order = 2000, Description = "The nearby list: N, or LB with Right " +
        "and Left on the D-pad.")]
    Nearby,

    /// <summary>The nearby list's categories and their keys (#697, #661).</summary>
    [SettingKey("field", "nearbyCategories", "Nearby categories", Order = 2010, Description = "The nearby list's " +
        "categories: `]` and `[`, or `RB` held with D-pad `Down` and `Up`. Everything leaves enemies out; they are " +
        "in Enemies.")]
    NearbyCategories,

    /// <summary>The nearby list's category of the whole area's doors and exits (#2525, <see cref="AreaPlaces"/>), testing
    /// until a by-ear session walks to a shop the map shows only as an icon.</summary>
    [SettingKey("field", "nearbyPlaces", "Places in this area", Testing = true, Order = 2011, Description =
        "One more nearby category, \"Places in this area\": every door and exit however far, nearest first, with a " +
        "town shop's kind and whether you have been through it (\"Door to Old Anvil, weapon shop, not visited, 40 " +
        "steps ahead\"). Step to one and press the guidance key to be guided there. Needs `field.nearbyCategories`.")]
    NearbyPlaces,

    /// <summary>"Where am I" (#181).</summary>
    [SettingKey("field", "whereAmI", "Where am I", Order = 2020, Description = "\"Where am I\": L, or LB with Up " +
        "on the D-pad.")]
    WhereAmI,

    /// <summary>The guidance beep toward a nearby thing, and its keys (#183).</summary>
    [SettingKey("field", "guidance", "Guidance beep", Order = 2030, Description = "The guidance beep toward a nearby " +
        "thing: Y, or LB with Down on the D-pad.")]
    Guidance,

    /// <summary>The guidance beep pausing while the game has control and settling before it returns (#702, #709), not
    /// ending. Separate from the beep while it is tested.</summary>
    [SettingKey("field", "guidancePause", "Guidance pause", Order = 2040, Description = "The beep " +
        "pausing, not ending, while the game has control (a cutscene or a line), and coming back once free roam has " +
        "held. Needs `guidance`.")]
    GuidancePause,

    /// <summary>Guidance carrying on by itself after a battle, menu, line or scene, or on another map (#2073,
    /// <see cref="BeaconSource"/>).</summary>
    [SettingKey("field", "guidanceResume", "Guidance carries on", Order = 2041, Description = "After " +
        "a battle, menu, scene or way to another map, guidance carries on by itself once you can walk again: \"Guiding " +
        "to the objective again\", with a new route from where you stand. A thing you picked carries on only on the same " +
        "map and while it's still there; otherwise \"Guidance off\". Guidance to the objective carries on past an exit " +
        "that leads on, and waits quietly through an area with no objective. Loading a save or the title screen ends it. " +
        "A guide key pressed while guidance is coming back keeps it on. While it waits, guide to objective says why. " +
        "Off, a scene or another map ends guidance. Needs `guidancePause`.")]
    GuidanceResume,

    /// <summary>The callout when a door or chest comes into reach (#644).</summary>
    [SettingKey("field", "reach", "Reach callouts", Order = 2050, Description = "The callout when a door, chest " +
        "or thing to pick up comes into reach: \"Door, in reach\", \"Item, in reach\".")]
    Reach,

    /// <summary>The callout when a field enemy is stunned (#772).</summary>
    [SettingKey("field", "stunCallouts", "Stun callouts", Order = 2060, Description = "The callout " +
        "when a field enemy near you is stunned: \"Enemy stunned\".")]
    StunCallouts,

    /// <summary>LB and RB held back in free roam until let go, then tapped to the game if no chord came (#811).
    /// </summary>
    [SettingKey("field", "shoulderHold", "Shoulder hold or tap", Order = 2070, Description = "In " +
        "the field, LB and RB reach the game when you let go, so LB with RB (the reader) and LB with the D-pad open " +
        "neither the popularity ranking nor the map. Tapped alone, they still open them.")]
    ShoulderHold,

    /// <summary>The camera-tilt warning and the tilt line in "where am I" (#828).</summary>
    [SettingKey("field", "cameraTilt", "Camera tilt", Order = 2080, Description = "\"Camera looking " +
        "down\" or \"Camera looking up\" when the camera tilts past a limit, \"Camera level\" when it comes back, and " +
        "the camera's tilt at the end of \"where am I\". The limits are in `limits`.")]
    CameraTilt,

    /// <summary>The sound and line when a field enemy notices you, and the sound when it gives up (#649).</summary>
    [SettingKey("field", "enemyAwareness", "Enemy awareness", Order = 2130, Description = "A sharp " +
        "sound from the enemy's side and \"Enemy noticed you\" when a field enemy near you notices you, and a softer " +
        "falling sound when it gives up the search. Each sound has its own key in `sounds`.")]
    EnemyAwareness,

    /// <summary>"Guide me to the objective": the guidance beep toward the current objective's marker (#652).</summary>
    [SettingKey("field", "objectiveGuidance", "Objective guidance", Order = 2140, Description = "O " +
        "starts the guidance beep toward the current objective's marker on this map, or a waypoint the mod's data " +
        "gives; G stops it. Says \"Objective guidance isn't ready for this area\" on a map the game gives no minimap, " +
        "where the mod can't place the marker.")]
    ObjectiveGuidance,

    /// <summary>The objective key guiding to the exit that leads on when the area has no marker (#1215).</summary>
    [SettingKey("field", "objectiveExits", "Objective exits", Order = 2145, Description = "When " +
        "the current objective has no marker in this area, O guides to the exit that leads on instead, from the " +
        "game's own area triggers (not doors): \"Guiding to the exit that leads on\", the nearest such trigger that " +
        "works at this point in the story. Where they go to different places, the one into an area with the " +
        "objective's marker, once that area's markers are read (from the second press); with none, O says there's " +
        "no marker as before. The sonar's exit sound plays this " +
        "trigger ahead of the nearest door.")]
    ObjectiveExits,

    /// <summary>The objective key guessing from the story flags when the area has no marker (#652).</summary>
    [SettingKey("field", "objectiveStoryTriggers", "Objective story triggers", Order = 2146,
        Description = "When the current objective has no marker or waypoint in this area, O guides to the next " +
        "story trigger the game's own scripts say is open at this point in the story: the nearest one in this area, " +
        "or, when it's in an area next to this one, the exit into that area. On a step the mod's data lists as advanced by a menu (a guess from the game's scripts), " +
        "such as the rest area's, O says \"Use the rest menu\". Otherwise O works as before.")]
    ObjectiveStoryTriggers,

    /// <summary>The objective key leading to a lift into the objective's area (#2224).</summary>
    [SettingKey("field", "objectiveLifts", "Objective lifts", Testing = true, Order = 2146, Description = "Where " +
        "`objectiveExits` or `objectiveStoryTriggers` looks for the way on, a dungeon lift that stops in the area the " +
        "objective is in counts too, once the story has turned it on: O says \"Guiding to the lift\", and auto-walk " +
        "stops there. At the lift the mod says \"Lift here. Interact and choose\" and the area's name, or \"" +
        FieldLifts.HereText + FieldLifts.UnnamedStop + "\" when the name isn't known yet. Off, O works as before.")]
    ObjectiveLifts,

    /// <summary>The objective key leading to a ferry that lands in the objective's area (#2440).</summary>
    [SettingKey("field", "objectiveFerries", "Objective ferries", Testing = true, Order = 2146, Description = "Where " +
        "`objectiveExits` or `objectiveStoryTriggers` looks for the way on, a ferry ride that lands in the area the " +
        "objective is in counts too: O says \"Guiding to the ferry\", and auto-walk stops there. At the ferry the " +
        "mod says \"" + FerryRides.RideToText + "\" and the stop's name, or \"" + FerryRides.HereText + "\" when " +
        "the name isn't known yet; talk to the ferry's person and pick that stop. Only boat rides between areas the " +
        "mod covers count. Read from the game's files and not yet checked by ear. Off, O works as " +
        "before.")]
    ObjectiveFerries,

    /// <summary>The objective key leading to a person the game hasn't loaded yet, from where the game's people tables
    /// place them (#2247).</summary>
    [SettingKey("field", "objectivePeople", "Objective people not in sight", Testing = true, Order = 2146,
        Description = "When the objective's marker stands at a person the game hasn't loaded yet, such as one too far " +
        "away to be read, O guides to where the game's people tables place them now. When they stand there only at " +
        "another time, O says so after the target, such as \"Guiding to the objective, there at night\". When the mod " +
        "can't tell, or the person is in sight, O works as before.")]
    ObjectivePeople,

    /// <summary>The objective key naming a loud looping sound by its target, from the field's placed sound emitters
    /// (#2259).</summary>
    [SettingKey("field", "objectiveSoundLandmarks", "Objective sound landmarks", Testing = true, Order = 2146,
        Description = "When the objective's target is within about 5 steps of a fire or running water the game places " +
        "on the map, O says so after the target, such as \"Guiding to the objective, by the fire\", so you can listen " +
        "for it on the way. Where those sounds sit is read from the game's files and not yet checked by ear.")]
    ObjectiveSoundLandmarks,

    /// <summary>The objective key leading to what a dungeon stage still needs done (#2410).</summary>
    [SettingKey("field", "objectiveNeeds", "Objective levers, talks and enemies", Testing = true, Order = 2147,
        Description = "In a few dungeon stages something must be done before the objective: levers to pull, people to " +
        "talk to, or enemies to sneak up on. O then leads to the nearest one left and says how many, such as \"Lever, " +
        "2 left\". Where they are is read from the game's files and not yet checked by ear.")]
    ObjectiveNeeds,

    /// <summary>The objective key in a side dungeon (#2420, #2421, #2422): with its quest accepted, into the floor from
    /// the entrance and on to the floor's boss door; else the game's kind-6 icon points there (<see cref="SideDungeonGuide"/>).
    /// </summary>
    [SettingKey("field", "objectiveSideDungeons", "Objective in side dungeons", Testing = true, Order = 2147,
        Description = "In the optional dungeons a quest sends you to, where the story's objective has no marker, O " +
        "leads, once you have accepted the dungeon's quest, from the entrance into the dungeon and on to the door " +
        "where its final battle starts. Without such a door, it leads to the point the game's map marks on the " +
        "floor. Read from the game's files and not yet checked by ear.")]
    ObjectiveSideDungeons,

    /// <summary>The follow key on the game's quest list (#2239, #2240): O follows the quest chosen there instead of the
    /// story (<see cref="FollowedQuest"/>, <see cref="QuestFollowGuide"/>, <see cref="QuestFollowKey"/>).</summary>
    [SettingKey("field", "followQuest", "Follow a quest", Testing = true, Order = 2148,
        Description = "On the game's quest list, P, or LB with X on the pad, follows the highlighted quest: O then leads " +
        "to its next step instead of the story's. Not yet taken, its giver; taken, its target, or the area it is in; " +
        "ready, whoever takes it in. Press it again on that quest to go back to the story; when the quest is done, O goes " +
        "back by itself and says so. Kept until the game closes. Read from the game's files and not yet checked by ear.")]
    FollowQuest,

    /// <summary>The callouts when a strike of yours lands on a field enemy (#696).</summary>
    [SettingKey("field", "fieldStrikes", "Field strike callouts", Order = 2150, Description = "\"Defeated\" " +
        "when a strike of yours takes the last HP of a field enemy near you, and \"Chain hit, defeated\" when an " +
        "enemy's explosion after your strike does. A hit that leaves HP isn't said: the game plays a sound.")]
    FieldStrikes,

    /// <summary>The field Result box's numbers after a field defeat (#696).</summary>
    [SettingKey("field", "fieldResult", "Field Result box", Order = 2153, Description = "After " +
        "you defeat a field enemy, says what the Result box gave: \"Result: 47 experience, 23 archetype experience, " +
        "92 MAG and 63 money\". Its items are their own setting, `fieldResultItems`.")]
    FieldResult,

    /// <summary>The field Result box's items after a field defeat (#696), from the reward grant hook.</summary>
    [SettingKey("field", "fieldResultItems", "Field Result items", Testing = true, Order = 2154, Description = "With " +
        "the Field Result box on, adds the items a field defeat gave to its line: \"Items: Healing Herb, 2 Copper " +
        "Ore\".")]
    FieldResultItems,

    /// <summary>The cue when a field enemy comes within the strike's reach in front of you (#186).</summary>
    [SettingKey("field", "strikeReach", "Strike in reach", Order = 2155, Description = "A short " +
        "bright cue from the enemy's side when a field enemy comes within reach of your strike in front of you, so " +
        "attacking now lands the first strike. Once per approach: again only after it has left your reach. Silent " +
        "until you turn on its sound, `sounds.strikeInReach`, which is off by default.")]
    StrikeReach,

    /// <summary>The cue when a field enemy comes within reach of the game's Squad Battle engage (#1583).</summary>
    [SettingKey("field", "squadBattleCue", "Squad Battle cue", Testing = true, Order = 2156, Description = "A low " +
        "call of three notes from the enemy's side when a field enemy comes close enough to start a Squad Battle " +
        "with the engage button (Y on the pad), stunned or not. Once per approach: again only after it has moved " +
        "away. The distance is in `limits`; its sound has its own key in `sounds`.")]
    SquadBattleCue,

    /// <summary>"Enemy close" with its side, pausing auto-walk while it lasts (#2144).</summary>
    [SettingKey("field", "enemyClose", "Enemy close warning", Testing = true, Order = 2158, Description = "Says " +
        "\"Enemy close, left\" when a field enemy that isn't stunned comes within the range in `limits`, or is about " +
        "to see you, so you can stop before a sneaking section's enemy spots you. Once per approach, then \"Clear\" " +
        "when every one has moved away. Auto-walk pauses while it lasts (\"Auto-walk paused, enemy close\") and " +
        "walks on by itself after (\"Clear, auto-walk on\"); the walk key or chord still stops it. For now only " +
        "in the mine's sneak-past (map 145), where being seen sends you back, and in three later sneaking " +
        "stretches (maps 212, 215 and 217), where being seen starts a fight.")]
    EnemyClose,

    /// <summary>The top-left corner advice from Gallica and the party (#587).</summary>
    [SettingKey("field", "cornerAdvice", "Corner advice", Order = 2160, Description = "The advice " +
        "Gallica and the party give in the top-left corner as you roam, with the speaker's name, after the line " +
        "before it.")]
    CornerAdvice,

    /// <summary>"Above" or "below" in the nearby list for a thing on another level (#650).</summary>
    [SettingKey("field", "nearbyHeight", "Nearby height", Testing = true, Order = 2200, Description = "The nearby " +
        "list says \"above\" or \"below\" after the direction of a thing well above or below you, such as on " +
        "another floor.")]
    NearbyHeight,

    /// <summary>Compass points in the nearby list instead of directions from the screen (#700).</summary>
    [SettingKey("field", "compass", "Compass directions", Order = 2210, Description = "The nearby " +
        "list says compass points, such as \"north-east\", from the map's own axes instead of directions from the " +
        "screen, so they stay the same however the camera turns. North is the top of the game's map.")]
    Compass,

    /// <summary>Directions from the player's facing as clock hours (#2450, <see cref="Directions"/>).</summary>
    [SettingKey("field", "clockHours", "Clock directions", Testing = true, Order = 2215, Description = "Directions " +
        "from where you face are said as clock hours, 12 ahead, 3 right, 6 behind and 9 left, such as \"Door, 2 " +
        "o'clock, 5 steps\" or \"Opening at 9 o'clock\"; off, as words such as \"5 steps ahead-left\" or \"Opening on " +
        "the left\". In the four-way and stick scans, the nearby list, the area overview, the map cursor, the enemy " +
        "warning, the side path, drop and stairs callouts and what a door waits for. Compass directions (`compass`), " +
        "when on, still take the nearby list's rows.")]
    ClockHours,

    /// <summary>A quiet chime from the map's nearest exits, far or near (#905, <see cref="Field.Landmarks"/>).
    /// </summary>
    [SettingKey("field", "landmarks", "Landmarks", Order = 2340, Description = "A quiet chime " +
        "from each of the 4 nearest named exits on the map, however far, one at a time every few seconds, so you " +
        "can tell which way they are. A map with no named exit has none.")]
    Landmarks,

    /// <summary>Pickups (gather points) in the nearby list and the sonar as items, taken ones left out (#949, #950,
    /// <see cref="OptInListsGate"/>).</summary>
    [SettingKey("field", "pickups", "Pickups", Order = 2350, Description = "Things to pick up " +
        "on the ground in the nearby list, as \"Item\" under chests and items, and in the sonar. One you " +
        "have taken drops out on the next press or scan.")]
    Pickups,

    /// <summary>People in the reach callout (#1168, <see cref="ReachCallouts"/>).</summary>
    [SettingKey("field", "peopleReach", "People reach callouts", Order = 2370, Description = "The " +
        "reach callout (`reach`) says people too when the game's talk prompt comes onto them, by name when the " +
        "nearby list knows it: \"Testa, in reach\", or \"Person, in reach\". It's meant to say only people you can talk " +
        "to, each time the prompt moves to someone else; still being checked by ear.")]
    PeopleReach,

    /// <summary>People the game never lets the player talk to left out of the nearby list (#1405,
    /// <see cref="PassersBy"/>); off shows them again.</summary>
    [SettingKey("field", "hidePassersBy", "Leave out passers-by", Order = 2375, Description = "The " +
        "nearby list leaves out passers-by, the people the game never lets you talk to, so People holds only people " +
        "you may be able to talk to. Turn it off to list passers-by again.")]
    HidePassersBy,

    /// <summary>Field sounds also going quiet while the player's input-lock word is non-zero, as in a door's walk to the
    /// next map (#702, <see cref="InputLockGate"/>).</summary>
    [SettingKey("field", "lockPause", "Quiet while locked", Order = 2380, Description = "Field " +
        "sounds and call-outs also go quiet while the game locks your controls, as it does when a door walks you to " +
        "the next map, and come back when the lock ends.")]
    LockPause,

    /// <summary>Things to examine in the reach callout (#1406, <see cref="ReachCallouts"/>). Stays here, not in
    /// <see cref="ExamineFeature"/>, since <see cref="ReachCallouts"/> names its settings from one enum.</summary>
    [SettingKey("field", "examineReach", "Examine reach callouts", Order = 2480, Description = "The " +
        "reach callout (`reach`) also says a thing to examine by its name as you come up to it, such as \"Shop " +
        "Igniter, in reach\": when the game's prompt comes onto it, or for an examine point when you are near it and " +
        "facing it.")]
    ExamineReach,

    /// <summary>The HUD's date panel (#192, <see cref="HudDate"/>).</summary>
    [SettingKey("field", "hudDate", "Date and time of day", Order = 2485, Description = "Says the " +
        "date panel on the right of the screen: the weekday, the month and day, and the time of day, such as " +
        "\"Watersday, month 6, day 2, afternoon\". Said when you take control after loading, and again whenever the " +
        "day or the time of day changes. \"Where am I\" ends with it too.")]
    HudDate,

    /// <summary>The story deadline's countdown after the date (#192, <see cref="Deadlines"/>), testing until a by-ear
    /// session hears it match the game's.</summary>
    [SettingKey("field", "deadlineCountdown", "Deadline countdown", Testing = true, Order = 2486, Description = "While " +
        "a story deadline runs, the date (`hudDate`) ends with the days left to it, such as \"8 days left\", when you " +
        "take control after loading, on each new day or time of day, and in \"Where am I\". Not yet checked by ear.")]
    DeadlineCountdown,

    /// <summary>The weather after the date (#192, <see cref="SpokenWeather"/>), testing until a by-ear session hears it
    /// match the date panel's icon.</summary>
    [SettingKey("field", "weather", "Weather", Testing = true, Order = 2487, Description = "The date (`hudDate`) " +
        "ends with the weather, such as \"rain\", when you take control after loading, on each new day or time of " +
        "day, and in \"Where am I\". Not yet checked by ear.")]
    Weather,

    /// <summary>The area description key (#698, <see cref="AreaDescriptionControl"/>).</summary>
    [SettingKey("field", "areaDescription", "Area description", Order = 2025, Description = "P " +
        "says a short, hand-written description of the place you are in, or its name when it has no description " +
        "yet. F3, or RB with X, the \"tell me more\" key, says it too, then the doors and exits with " +
        "`areaOverview` on.")]
    AreaDescription,

    /// <summary>The area description on arrival (#1037, <see cref="AreaArrival"/>), testing until a by-ear session
    /// hears it on arriving in a new area and not over a scene.</summary>
    [SettingKey("field", "areaArrival", "Area description on arrival", Testing = true, Order = 2024, Description =
        "The first time you arrive in an area, once you can move, its hand-written description is said, once. The " +
        "areas you have arrived in are remembered between sessions; the mod can't tell one save from another. " +
        "Areas with no description yet say nothing, and are described once one is written.")]
    AreaArrival,

    /// <summary>The area overview key (#2169, <see cref="AreaOverviewControl"/>), on since the door list passed by
    /// ear in a town on 2026-12-30 (#2526).</summary>
    [SettingKey("field", "areaOverview", "Area overview", Order = 2026, Description = "6, or RB " +
        "with Y, says what the whole area holds, not only what is near: \"This area: 2 doors, 1 not visited; 3 " +
        "chests, 1 opened; 4 people.\" F3, or RB with X, the \"tell me more\" key, says the area's " +
        "description, then each door and exit, nearest first, with where it leads and what kind of shop it is when " +
        "known (\"weapon shop\", \"armour shop\", \"general store\" or \"magic shop\"), and whether you have " +
        "been through it; it needs `areaDescription` on. Doors you go through are remembered between sessions, " +
        "per area; the mod can't tell one save from another. Chests count as opened only with " +
        "`openedChests` on.")]
    AreaOverview,

    /// <summary>The area overview's shopkeepers (#2169, <see cref="AreaShopkeepers"/>), testing until a by-ear session
    /// hears them at the stalls they mark.</summary>
    [SettingKey("field", "areaOverviewShops", "Shopkeepers in the area overview", Testing = true, Order = 2029,
        Description = "With `areaOverview` on, the overview also says how many of the people are shopkeepers: \"4 " +
        "people, 1 of them a shopkeeper\": a person standing where someone whose talk opens a shop stands, by the " +
        "game's own scripts. With the shopkeeper away, someone else standing at the stall may be counted.")]
    AreaOverviewShops,

    /// <summary>Quest givers and turn-ins in the nearby list and the area overview (#2429, <see cref="QuestPeople"/>),
    /// testing until a by-ear session hears a giver in a town and the clerk in a barracks.</summary>
    [SettingKey("field", "questPeople", "Quest givers in the nearby list", Testing = true, Order = 2031,
        Description = "In the nearby list and the area overview, a person who gives a quest you can take now says " +
        "\"quest giver\" after their name, and one you turn in a quest you're on to says \"takes a quest\": " +
        "\"4 people, 1 quest giver\" in the overview. The bounty clerk is named so too, for bounties. From the " +
        "game's quest data and the quest's state now; when the mod can't read them, nothing is added. Someone else " +
        "standing where the giver stands may be named instead.")]
    QuestPeople,

    /// <summary>The chests and items keys (#2171, <see cref="CollectablesControl"/>), testing until a by-ear session
    /// hears them on a mine floor with a chest out of range.</summary>
    [SettingKey("field", "collectables", "Chests and items in the area", Testing = true, Order = 2027, Description =
        "F4 or comma, or RB with B, guides you with the guidance beep to the nearest chest not yet opened or item not yet " +
        "taken anywhere in the area, however far, or says \"Nothing left to find here\". Then the auto-walk key " +
        "walks you there. F10 or 5, or RB with L3, says them all, nearest first, with distance and direction. Chests count " +
        "as opened only with `openedChests` on.")]
    Collectables,

    /// <summary>The enemy weaknesses key (#2211, <see cref="EnemyWeaknessesControl"/>), testing until a by-ear session
    /// hears it match three chapter 1 fights.</summary>
    [SettingKey("field", "enemyWeaknesses", "Enemy weaknesses before a fight", Testing = true, Order = 2028,
        Description = "Home, or LB with A, says the nearest field enemy's fight before you start it: each enemy in it, " +
        "its level and what it is weak to, resists, nulls, repels or drains, weaknesses first: \"Enemy, level 6, " +
        "weak to Fire.\" Every affinity is said, found or not. The name is said once the game has shown it.")]
    EnemyWeaknesses,

    /// <summary>What the timed run on map 146 asks, said as it starts, and the field's other sounds quiet through it
    /// (#2042, <see cref="TimedRunLine"/>, <see cref="TimedRunQuietGate"/>). Passed by ear on 2026-12-17 (#1165).</summary>
    [SettingKey("field", "timedRun", "Timed run", Order = 2490, Description = "As the game's " +
        "timed run starts, and again on each retry, says that you run on your own and what your movement control does. The " +
        "guidance beep, sonar, wall tones and other field sounds keep quiet until the run ends.")]
    TimedRun,
}
