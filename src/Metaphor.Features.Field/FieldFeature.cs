using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field project's features, each with its own on/off key in the settings file (#661, #784). A new
/// feature gets a member here as <c>DialogueFeature</c> describes, and a gate in <see cref="FieldModule"/>.</summary>
public enum FieldFeature
{
    /// <summary>The nearby list and its pad steps (#181).</summary>
    [SettingKey("field", "nearby", "Nearby list", Order = 2000, Description = "The nearby list: N, or LB with Down " +
        "and Up on the D-pad.")]
    Nearby,

    /// <summary>The nearby list's categories and their keys (#697, #661).</summary>
    [SettingKey("field", "nearbyCategories", "Nearby categories", Order = 2010, Description = "The nearby list's " +
        "categories: `]` and `[`, or `RB` held with D-pad `Down` and `Up`.")]
    NearbyCategories,

    /// <summary>"Where am I" (#181).</summary>
    [SettingKey("field", "whereAmI", "Where am I", Order = 2020, Description = "\"Where am I\": L, or LB with Left " +
        "on the D-pad.")]
    WhereAmI,

    /// <summary>The guidance beep toward a nearby thing, and its keys (#183).</summary>
    [SettingKey("field", "guidance", "Guidance beep", Order = 2030, Description = "The guidance beep toward a nearby " +
        "thing: Y, or LB with Right on the D-pad.")]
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

    /// <summary>The continuous field sonar for nearby people, objects and exits (#827, #928).</summary>
    [SettingKey("field", "sonar", "Sonar", Order = 2090, Description = "Continuous steady sounds " +
        "fixed in the stereo field for up to the 3 nearest people, objects and exits (at most 2 of a kind) within " +
        "`field.nearbyRadius`: with `soundFiles`, a mallet note for people you can talk to (never passers-by; someone you have talked to goes quiet until the story moves on or you enter the area again, except shopkeepers, and stays in the nearby list; the tip names the keys to pick and guide to them), a bell for objects and a plucked string " +
        "for exits in sound set 1, " +
        "quieter and duller farther off, higher above you and lower below, silent on another floor (`limits.field.sonarMode` chooses " +
        "always, held chord or off; the settings menu's one Sonar row sets both).")]
    Sonar,

    /// <summary>The sonar's quick on/off key and pad chord (#1727, <see cref="SonarToggle"/>).</summary>
    [SettingKey("field", "sonarToggle", "Sonar quick toggle", Order = 2091, Description = "In free " +
        "roam, End, or LB with B on the pad, turns the sonar (`sonar`) on or off and says \"Sonar on\" or \"Sonar " +
        "off\". It changes the setting itself, as the settings menu's Sonar row does, so it stays that way; turning " +
        "it on keeps a held mode, and sets always when the mode was off.")]
    SonarToggle,

    /// <summary>The wall tones ahead, behind, left and right of the camera (#830).</summary>
    [SettingKey("field", "wallTones", "Wall tones", Order = 2100, Description = "A low steady tone " +
        "for each wall near you, ahead, behind, left and right of the screen, louder as the wall nears. Silent on maps " +
        "the mod has no walking map for, which it says once. The range and volume are in `limits`.")]
    WallTones,

    /// <summary>The openings, forks and dead ends said while walking (#2170, <see cref="SidePaths"/>).</summary>
    [SettingKey("field", "sidePaths", "Side paths", Testing = true, Order = 2102, Description = "While you walk " +
        "along a corridor, says \"Opening on the left\" or \"Opening on the right\" where a way leads off it, \"Path " +
        "forks\" at a junction and \"Dead end ahead\" where the floor ends a few steps ahead, once per spot until you " +
        "leave it. Quiet in open rooms, while anything is being said, and in battles and menus. It reads the " +
        "area's walking map, which leaves out some boxes and props. `sidePathSound` plays a short sound instead.")]
    SidePaths,

    /// <summary>The route ping toward the place the nearby list steps to (#831).</summary>
    [SettingKey("field", "routePings", "Route pings", Order = 2110, Description = "A ping from the " +
        "direction of each place the nearby list steps to: two high notes when the way is straight, two rising notes " +
        "from the next corner when the way bends, one low note when there is no path. Its volume is in `limits`.")]
    RoutePings,

    /// <summary>The sonar, wall tones and route pings playing the mod's sound files instead of plain tones (#841,
    /// #928).</summary>
    [SettingKey("field", "soundFiles", "Navigation sound files", Order = 2120, Description = "The " +
        "sonar, wall tones, route pings and enemy noticed and gave-up sounds play the mod's generated sound sets (`field.soundSet` " +
        "in `limits`, F5 to " +
        "reload) from `data/sounds` in the mod folder instead of plain tones. A missing or damaged file plays its " +
        "plain tone.")]
    SoundFiles,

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

    /// <summary>Routes over the gaps between areas to stairs or a drop into the target's area (#1580).</summary>
    [SettingKey("field", "routeGapBridges", "Routes to a ledge past other areas", Testing = true, Order = 2147,
        Description = "When the guidance beep's target is on a ledge or floor reached only by stairs or a drop the " +
        "walking map leaves out, and you're in an area further away, the route leads on through the areas between " +
        "and down or up to it, instead of saying there's no path and pointing straight.")]
    RouteGapBridges,

    /// <summary>Routes over the game's own spots that cross a break in the floor (#2054), and over a narrow hole in it
    /// (#1580).</summary>
    [SettingKey("field", "routeCrossings", "Routes across breaks in the floor", Order = 2148,
        Description = "When a break in a dungeon's floor is the only thing between you and the guidance beep's target, " +
        "the route leads to the spot where the game lets you cross. There the mod says \"" + Beacon.CrossingText +
        "\", or that it's a jump up or down, the beep plays from the other side, and guidance carries on once you're over. If the break is only a narrow " +
        "gap in level floor, the beep leads straight on over it, with nothing to press.")]
    RouteCrossings,

    /// <summary>The callouts when a strike of yours lands on a field enemy (#696).</summary>
    [SettingKey("field", "fieldStrikes", "Field strike callouts", Order = 2150, Description = "\"Defeated\" " +
        "when a strike of yours takes the last HP of a field enemy near you, and \"Chain hit, defeated\" when an " +
        "enemy's explosion after your strike does. A hit that leaves HP isn't said: the game plays a sound.")]
    FieldStrikes,

    /// <summary>The field Result box's numbers after a field defeat (#696).</summary>
    [SettingKey("field", "fieldResult", "Field Result box", Order = 2152, Description = "After " +
        "you defeat a field enemy, says what the Result box gave: \"Result: 47 experience, 23 archetype experience, " +
        "92 MAG and 63 money\". Its items are their own setting, `fieldResultItems`.")]
    FieldResult,

    /// <summary>The field Result box's items after a field defeat (#696), from the reward grant hook.</summary>
    [SettingKey("field", "fieldResultItems", "Field Result items", Testing = true, Order = 2153, Description = "With " +
        "the Field Result box on, adds the items a field defeat gave to its line: \"Items: Healing Herb, 2 Copper " +
        "Ore\".")]
    FieldResultItems,

    /// <summary>The cue when a field enemy comes within the strike's reach in front of you (#186).</summary>
    [SettingKey("field", "strikeReach", "Strike in reach", Order = 2155, Description = "A short " +
        "bright cue from the enemy's side when a field enemy comes within reach of your strike in front of you, so " +
        "attacking now lands the first strike. Once per approach: again only after it has left your reach. Its " +
        "sound has its own key in `sounds`.")]
    StrikeReach,

    /// <summary>The cue when a field enemy comes within reach of the game's Squad Battle engage (#1583).</summary>
    [SettingKey("field", "squadBattleCue", "Squad Battle cue", Testing = true, Order = 2156, Description = "A low " +
        "call of three notes from the enemy's side when a field enemy comes close enough to start a Squad Battle " +
        "with the engage button (Y on the pad), stunned or not. Once per approach: again only after it has moved " +
        "away. The distance is in `limits`; its sound has its own key in `sounds`.")]
    SquadBattleCue,

    /// <summary>Field enemies in the sonar, with their own voice (#1583).</summary>
    [SettingKey("field", "enemyVoice", "Enemy sonar voice", Order = 2157, Description = "The sonar " +
        "(`sonar`) sounds field enemies near you with a high, fluttering hiss of their own, so you know where they " +
        "are. Awareness only: nothing locks on. Only enemies within the range in `limits` sound, so a crowded dungeon " +
        "isn't constant noise; the volume is in `limits` too. An enemy the enemy pulse " +
        "(`sightZones`, 20 steps, 3 at most) is sounding gets only the pulse; the hiss is for the rest.")]
    EnemyVoice,

    /// <summary>"Enemy close" with its side, pausing auto-walk while it lasts (#2144).</summary>
    [SettingKey("field", "enemyClose", "Enemy close warning", Testing = true, Order = 2158, Description = "Says " +
        "\"Enemy close, left\" when a field enemy that isn't stunned comes within the range in `limits`, or is about " +
        "to see you, so you can stop before a sneaking section's enemy spots you. Once per approach, then \"Clear\" " +
        "when every one has moved away. Auto-walk pauses while it lasts (\"Auto-walk paused, enemy close\") and " +
        "walks on by itself after (\"Clear, auto-walk on\"); the walk key or chord still stops it. Works on every " +
        "field with enemies.")]
    EnemyClose,

    /// <summary>The top-left corner advice from Gallica and the party (#587).</summary>
    [SettingKey("field", "cornerAdvice", "Corner advice", Order = 2160, Description = "The advice " +
        "Gallica and the party give in the top-left corner as you roam, with the speaker's name, after the line " +
        "before it.")]
    CornerAdvice,

    /// <summary>The navigation sounds muffled when they come from behind the camera (#903).</summary>
    [SettingKey("field", "behindMuffle", "Behind muffle", Order = 2170, Description = "The sonar, " +
        "route pings, wall tones and guidance beep sound duller and a little quieter when they come from behind " +
        "the screen's facing, so front and back differ. The angle is in `limits`.")]
    BehindMuffle,

    /// <summary>A recent route ping playing again when the camera turns (#831).</summary>
    [SettingKey("field", "turnPings", "Turn pings", Order = 2180, Description = "When you turn the " +
        "camera, a recent route ping plays again from its new side, so turning tells you whether a sound is ahead or " +
        "behind. The angle is in `limits`.")]
    TurnPings,

    /// <summary>The navigation sounds moving toward the centre the farther above or below you they are (#650).</summary>
    [SettingKey("field", "heightPan", "Height pan", Testing = true, Order = 2190, Description = "The sonar, route " +
        "pings and guidance beep sit nearer the centre the farther above or below you their source is.")]
    HeightPan,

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

    /// <summary>Scan by direction: RB and the right stick, or the scan key (#701).</summary>
    [SettingKey("field", "stickScan", "Scan by direction", Order = 2220, Description = "Hold RB " +
        "and push the right stick: the nearest thing that way is said, such as \"Left: Chest, 3 steps left\", and " +
        "the camera stays still. U says the nearest thing ahead, left, right and behind.")]
    StickScan,

    /// <summary>Auto-walk toward the guidance beep (#184).</summary>
    [SettingKey("field", "autoWalk", "Auto-walk", Order = 2230, Description = "H, or LB " +
        "with Y on the pad, walks you to the thing picked on the nearby list (else what the beep guides to, else the " +
        "objective) with the beep, pushing the left stick; the right stick turns the camera. A button, key or left " +
        "stick stops it, as do arriving, a line, a menu, a battle or a new area. No pad: needs `keyboardWalk`.")]
    AutoWalk,

    /// <summary>Auto-walk along the guidance route's corners, recovering when stuck (#2143).</summary>
    [SettingKey("field", "autoWalkRoute", "Auto-walk follows the route", Testing = true, Order = 2232,
        Description = "Auto-walk steers along the guidance route, turning at each corner instead of cutting toward " +
        "the next one. When it stops making progress, such as against something the walking map leaves out, it " +
        "backs off, steps aside and plans the route around the spot, three tries before it says \"Auto-walk " +
        "stuck\". Off, or with no route, it heads where the beep points.")]
    AutoWalkRoute,

    /// <summary>Auto-walk with no controller sending the game's movement keys (#1502).</summary>
    [SettingKey("field", "keyboardWalk", "Auto-walk by keyboard", Order = 2235, Description = "With " +
        "no controller connected, auto-walk presses the game's movement keys for you (W, A, S and D unless " +
        "`field.moveUpKey`, `moveLeftKey`, `moveDownKey` and `moveRightKey` name others), one or two at a time " +
        "toward the beep; a movement key you hold wins. Off, auto-walk with no controller says \"Auto-walk needs a " +
        "controller\".")]
    KeyboardWalk,

    /// <summary>The map cursor with bookmarks (#877): a cursor the player moves over the map to hear what is where.
    /// </summary>
    [SettingKey("field", "mapCursor", "Map cursor", Order = 2240, Description = "Hold V and use " +
        "the arrow keys, or hold LB and push the right stick, to move a cursor over the map 5 steps at a time: it " +
        "says what is there, open floor or wall, and how far and which way it is from you. Let go and it is back on " +
        "you. While it is out, B (LB with R3) bookmarks the spot for this map, K and J (LB with D-pad Down and Up) " +
        "jump to this map's bookmarks, and Y (LB with D-pad Right) guides you there with the beep.")]
    MapCursor,

    /// <summary>The blocked-bump thud when move input is held in free roam with no position change (#929).</summary>
    [SettingKey("field", "blockedBump", "Blocked bump sound", Order = 2250, Description = "A low " +
        "thud when you hold a move key or the left stick in the field and go nowhere for 0.4 seconds, at most once " +
        "a second.")]
    BlockedBump,

    /// <summary>The blocked bump as a controller rumble too (#915, <see cref="BlockedBump"/>).</summary>
    [SettingKey("field", "bumpRumble", "Blocked bump rumble", Testing = true, Order = 2255, Description = "A short " +
        "low rumble on the controller when you push against something in the field, at the same moment as the " +
        "blocked bump sound; works with that sound off too. The mod drives the controller itself, so the game's " +
        "Controller Vibration setting may not turn it off.")]
    BumpRumble,

    /// <summary>Near-field lateral pan glide (#1035).</summary>
    [SettingKey("field", "nearFieldPan", "Near-field pan glide", Order = 2260, Description = "Softens " +
        "left-right pan within close range so a nearby person, chest or door glides smoothly across the stereo " +
        "field as you walk past instead of jumping ear to ear.")]
    NearFieldPan,

    /// <summary>Steeper centre pan slope near straight ahead (#1035).</summary>
    [SettingKey("field", "sharpCentrePan", "Sharper centre pan", Order = 2270, Description = "Steepens " +
        "stereo pan near straight ahead so a sound slightly off-centre moves onto its side sooner, making " +
        "straight-ahead alignment easier to hear.")]
    SharpCentrePan,

    /// <summary>Head-shadow far ear with HRTF off (#1035).</summary>
    [SettingKey("field", "headShadow", "Head-shadow far ear", Order = 2280, Description = "Keeps the " +
        "far ear quieter, sub-millisecond delayed and low-passed instead of silent at full pan, like a head's " +
        "shadow when HRTF is off.")]
    HeadShadow,

    /// <summary>The continuous field sounds through the HRTF instead of the stereo pan (#834, ADR 0032).</summary>
    [SettingKey("field", "hrtf", "3D audio for headphones", Order = 2285, Description = "For " +
        "headphones only. The beacon, the sonar, the route ping and the sight zone sound as if from around your " +
        "head, in front, behind and above, filtered through a measured head (MIT's KEMAR). Off, they pan left and " +
        "right as before; switch it to compare.")]
    Hrtf,

    /// <summary>The map cursor moves on the map's compass axes, not the camera's (#1028).</summary>
    [SettingKey("field", "cursorNorthUp", "Map cursor north up", Testing = true, Order = 2290, Description = "The " +
        "map cursor's arrow keys move it north, west, south and east whatever the camera does, and it says which " +
        "way it is from you as a compass point.")]
    CursorNorthUp,

    /// <summary>The sonar and the wall tones heard from the map cursor (#1028).</summary>
    [SettingKey("field", "cursorListener", "Hear from the map cursor", Testing = true, Order = 2300, Description =
        "While the map cursor is out, the sonar and the wall tones sound as if you stood where it is.")]
    CursorListener,

    /// <summary>Walls stop the map cursor (#1028).</summary>
    [SettingKey("field", "cursorWalls", "Walls stop the map cursor", Testing = true, Order = 2310, Description = "A " +
        "map cursor move stops just short of a wall on the walking map and says Wall first.")]
    CursorWalls,

    /// <summary>Auto-walk to the map cursor (#1028).</summary>
    [SettingKey("field", "cursorWalk", "Auto-walk to the map cursor", Testing = true, Order = 2320, Description =
        "While the map cursor is out, the auto-walk key H (or the auto-walk chord) starts the guidance beep toward " +
        "the cursor and walks you there. Needs auto-walk on, and with no controller `keyboardWalk` too.")]
    CursorWalk,

    /// <summary>A quiet chime from the map's nearest exits, far or near (#905, <see cref="Field.Landmarks"/>).
    /// </summary>
    [SettingKey("field", "landmarks", "Landmarks", Order = 2340, Description = "A quiet chime " +
        "from each of the 4 nearest named exits on the map, however far, one at a time every few seconds, so you " +
        "can tell which way they are. A map with no named exit has none.")]
    Landmarks,

    /// <summary>The landmark chime on the beat of the playing music, and in its key once keys are known (#1615,
    /// <see cref="Core.Music.MusicSync"/>); danger cues never wait for a beat.</summary>
    [SettingKey("field", "musicSync", "Cues follow the music", Testing = true, Order = 2341, Description = "The " +
        "landmark chime lands on a beat of the music playing, for the tracks whose tempo the game's files give. " +
        "Warnings never wait for a beat. Off, the chime keeps its own fixed timing.")]
    MusicSync,

    /// <summary>Pickups (gather points) in the nearby list and the sonar as items, taken ones left out (#949, #950,
    /// <see cref="OptInListsGate"/>).</summary>
    [SettingKey("field", "pickups", "Pickups", Order = 2350, Description = "Things to pick up " +
        "on the ground in the nearby list, as \"Item\" under chests and items, and in the sonar. One you " +
        "have taken drops out on the next press or scan.")]
    Pickups,

    /// <summary>Pickups' own sonar voice (#1584), so one beside people isn't masked.</summary>
    [SettingKey("field", "pickupVoice", "Pickup sonar voice", Order = 2351, Description = "The sonar (`sonar`) " +
        "sounds things to pick up (`pickups`) with a bright two-note chime of their own, unlike people and " +
        "objects, and so do chests not yet opened. Off, they sound as objects. The volume is in `limits`.")]
    PickupVoice,

    /// <summary>The sonar's shared beat grid (#1085, <see cref="SonarGrid"/>).</summary>
    [SettingKey("field", "sonarGrid", "Sonar beat grid", Order = 2360, Description = "The sonar " +
        "(`sonar`) gives people, objects and exits their own turns in one round, packed one spacing apart, so no " +
        "two of its sounds play at once and a round is only as long as the sounds in it. Replaces the loop length " +
        "(`sonarLoop`).")]
    SonarGrid,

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

    /// <summary>The pulse from every nearby field enemy, faster once it can see you (#693, #1704,
    /// <see cref="SightZoneWarning"/>).</summary>
    [SettingKey("field", "sightZones", "Enemy pulse", Order = 2400, Description = "Every field " +
        "enemy within 20 steps gives a quiet, slow pulse (`sightZoneSound`) from where it stands, the 3 nearest at " +
        "once, so you know where enemies are without looking. One that can see you (you're inside what it can see " +
        "with no wall between, or it has noticed you) pulses louder and three times as fast, and takes a place " +
        "first. Not heard from another floor (`sightZoneHeight`). Follows `sonarVolume`.")]
    SightZones,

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

    /// <summary>The area description key (#698, <see cref="AreaDescriptionControl"/>).</summary>
    [SettingKey("field", "areaDescription", "Area description", Order = 2025, Description = "P " +
        "says a short, hand-written description of the place you are in, or its name when it has no description " +
        "yet.")]
    AreaDescription,

    /// <summary>The area overview key (#2169, <see cref="AreaOverviewControl"/>), testing until a by-ear session hears
    /// it in the mine and in town.</summary>
    [SettingKey("field", "areaOverview", "Area overview", Testing = true, Order = 2026, Description = "6, or RB " +
        "with Y, says what the whole area holds, not only what is near: \"This area: 2 doors, 1 not visited; 3 " +
        "chests, 1 opened; 4 people.\" F3, or RB with X, then says each door and exit, nearest first, with where it " +
        "leads when known and whether you have been through it. Doors you go through are remembered between " +
        "sessions, per area; the mod can't tell one save from another. Chests count as opened only with " +
        "`openedChests` on.")]
    AreaOverview,

    /// <summary>The chests and items keys (#2171, <see cref="CollectablesControl"/>), testing until a by-ear session
    /// hears them on a mine floor with a chest out of range.</summary>
    [SettingKey("field", "collectables", "Chests and items in the area", Testing = true, Order = 2027, Description =
        "F4, or RB with B, guides you with the guidance beep to the nearest chest not yet opened or item not yet " +
        "taken anywhere in the area, however far, or says \"Nothing left to find here\". Then the auto-walk key " +
        "walks you there. F10, or RB with L3, says them all, nearest first, with distance and direction. Chests count " +
        "as opened only with `openedChests` on.")]
    Collectables,

    /// <summary>What the timed run on map 146 asks, said as it starts, and the field's other sounds quiet through it
    /// (#2042, <see cref="TimedRunLine"/>, <see cref="TimedRunQuietGate"/>). Passed by ear on 2026-12-17 (#1165).</summary>
    [SettingKey("field", "timedRun", "Timed run", Order = 2490, Description = "As the game's " +
        "timed run starts, and again on each retry, says that you run on your own and what your movement control does. The " +
        "guidance beep, sonar, wall tones and other field sounds keep quiet until the run ends.")]
    TimedRun,

    /// <summary>The dev-mode map jump (#2055, ADR 0036, <see cref="MapJumpControl"/>): off even in a session that turns
    /// the testing features on, so only someone who means to use it has it.</summary>
    [SettingKey("field", "mapJump", "Map jump", Testing = true, OnlyByHand = true, Order = 2495, Description = "For " +
        "testing the mod only: it does nothing in a player's install, even when on.")]
    MapJump,
}
