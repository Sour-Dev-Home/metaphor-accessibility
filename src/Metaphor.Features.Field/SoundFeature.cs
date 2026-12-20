using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field's sounds and where they sit: the sonar, wall tones, route pings, sound files, stereo placement,
/// and the enemy and pickup sounds (#2185), each with its own on/off key in the settings file. Split from
/// <see cref="FieldFeature"/> to keep that file short, as <see cref="ExamineFeature"/> was; the keys, their order and
/// their defaults are unchanged. A new sound setting goes here.</summary>
public enum SoundFeature
{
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

    /// <summary>The scan pulse: one press pings what is around (#2287, <see cref="ScanPulseControl"/>).</summary>
    [SettingKey("field", "scanPulse", "Scan pulse", Testing = true, Order = 2092, Description = "In free roam, Page " +
        "Down, or LT and RT held then X on the pad, sends one ring out to the sonar's range (`limits.field.sonarRange`) " +
        "over about 2 seconds. Each thing it reaches pings once from its direction, nearer things first, with the " +
        "sonar's sound for its kind: people, objects, exits, pickups and enemies, the wall's sound for a drop, and " +
        "the guidance beep's note for the objective, which is always in. At most 8 pings, at least 0.3 seconds " +
        "apart: the nearest of each kind first, then the rest, nearest first. The continuous sonar goes quiet while " +
        "it plays. \"Nothing nearby\" when there is nothing. The time and the most pings are in `limits`.")]
    ScanPulse,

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

    /// <summary>Drops ahead, and the game's own drops and jumps, said while walking (#2215, <see cref="EdgeCallouts"/>).
    /// </summary>
    [SettingKey("field", "dropCallouts", "Drops ahead", Testing = true, Order = 2104, Description = "While you " +
        "walk, by hand or with auto-walk, says \"Drop ahead\", \"High drop ahead\" or \"Edge ahead\" (no floor below, " +
        "maybe the map's border) as you walk toward a ledge a few steps off. Where the game lets you jump down, up or " +
        "across instead, it says that as a way to take: \"Jump down ahead\", \"Jump across on the left\". Each is " +
        "said once until you walk away from it; quiet while anything is being said, and in battles and menus. With " +
        "`sidePaths` on in words, an opening also names a drop beside it: \"Opening on the left, drop beside it\". It " +
        "reads the area's shipped edges data.")]
    DropCallouts,

    /// <summary>Stairs nearby, said while walking (#2216, <see cref="EdgeCallouts"/>).</summary>
    [SettingKey("field", "stairsCallouts", "Stairs nearby", Testing = true, Order = 2106, Description = "While " +
        "you walk, by hand or with auto-walk, says \"Stairs up on the right\", \"Stairs down ahead\" and so on as you " +
        "come within a few steps of the bottom or top of a run of stairs, ahead or to a side. Each end is said once " +
        "until you walk away from it; quiet while anything is being said, and in battles and menus. Towns' stairs " +
        "may be missing: the data finds few there.")]
    StairsCallouts,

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

    /// <summary>Field enemies in the sonar, with their own voice (#1583).</summary>
    [SettingKey("field", "enemyVoice", "Enemy sonar voice", Order = 2157, Description = "The sonar " +
        "(`sonar`) sounds field enemies near you with a high, fluttering hiss of their own, so you know where they " +
        "are. Awareness only: nothing locks on. Only enemies within the range in `limits` sound, so a crowded dungeon " +
        "isn't constant noise; the volume is in `limits` too. An enemy the enemy pulse " +
        "(`sightZones`, 20 steps, 3 at most) is sounding gets only the pulse; the hiss is for the rest.")]
    EnemyVoice,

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

    /// <summary>The blocked-bump thud when move input is held in free roam with no position change (#929).</summary>
    [SettingKey("field", "blockedBump", "Blocked bump sound", Order = 2250, Description = "A low " +
        "thud when you hold a move key or the left stick in the field and go nowhere for 0.4 seconds, at most once " +
        "a second.")]
    BlockedBump,

    /// <summary>The blocked bump as a controller rumble too (#915, <see cref="BlockedBump"/>).</summary>
    [SettingKey("field", "bumpRumble", "Blocked bump rumble", Testing = true, Order = 2255, Description = "A short " +
        "low rumble on the controller when you push against something in the field, at the same moment as the " +
        "blocked bump sound; works with that sound off too. The mod drives the controller itself, so the game's " +
        "Controller Vibration setting may not turn it off. Needs `rumble` on too.")]
    BumpRumble,

    /// <summary>A drop said (#2215) as a controller rumble too (#2288, <see cref="EdgeCallouts"/>).</summary>
    [SettingKey("field", "dropRumble", "Drop rumble", Testing = true, Order = 2256, Description = "A short " +
        "rumble on the controller when a drop ahead is said (`dropCallouts`), at the same moment and never without " +
        "the words: one low thump for a drop, two harder ones for a high drop, a short high buzz for an edge with no " +
        "floor below. Needs `rumble` on too.")]
    DropRumble,

    /// <summary>The beacon's distance as a heartbeat on the controller (#2296, <see cref="BeaconHeartbeat"/>).</summary>
    [SettingKey("field", "beaconRumble", "Guidance heartbeat rumble", Testing = true, Order = 2257, Description =
        "While guidance beeps toward something, a soft low pulse on the controller beside the beep, never instead: " +
        "one every 2.4 seconds when the target is farther than 30 steps, every 1.2 seconds within 30, every 0.6 " +
        "seconds within 10, so it quickens as you near it, and stops on arrival or when guidance stops. A drop, edge " +
        "or bump rumble always comes first. Needs `rumble` on too.")]
    BeaconRumble,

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

    /// <summary>The landmark chime on the beat of the playing music, and in its key where the key is known (#1615,
    /// <see cref="Core.Music.MusicSync"/>); danger cues never wait for a beat.</summary>
    [SettingKey("field", "musicSync", "Cues follow the music", Testing = true, Order = 2341, Description = "The " +
        "landmark chime lands on a beat of the music playing, for the tracks whose tempo is known, and moves into " +
        "the music's key where that is known too. Warnings never wait for a beat. Off, the chime keeps its own " +
        "fixed timing and pitch.")]
    MusicSync,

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

    /// <summary>The pulse from every nearby field enemy, faster once it can see you (#693, #1704,
    /// <see cref="SightZoneWarning"/>).</summary>
    [SettingKey("field", "sightZones", "Enemy pulse", Order = 2400, Description = "Every field " +
        "enemy within 20 steps gives a quiet, slow pulse (`sightZoneSound`) from where it stands, the 3 nearest at " +
        "once, so you know where enemies are without looking. One that can see you (you're inside what it can see " +
        "with no wall between, or it has noticed you) pulses louder and three times as fast, and takes a place " +
        "first. Not heard from another floor (`sightZoneHeight`). Follows `sonarVolume`.")]
    SightZones,
}
