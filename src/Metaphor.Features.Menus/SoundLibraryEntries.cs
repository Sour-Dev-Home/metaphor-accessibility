using Metaphor.Core.Cues;

namespace Metaphor.Features.Menus;

/// <summary>One entry in <see cref="SoundLibrary"/> (#906, #651): what it is called, what it means in short on focus,
/// and the fuller description (meaning and sound) on the details key. An entry with a <paramref name="Sequence"/>
/// (#2287) plays the sounds of the entries it names, by their spoken names, one after another. <paramref name="Switches"/>
/// are the settings, besides a cue's own, that the sound needs to play in the game (<see cref="SoundSwitches"/>); a
/// <paramref name="Pulse"/> is the enemy pulse, first of an enemy that can't see the player, then of one that can
/// (#2487).</summary>
public sealed record SoundLibraryEntry(
    string Spoken, string Meaning, string Description, Cue? Cue = null, ToneChannel? Channel = null,
    string? SampleFile = null, IReadOnlyList<ToneStep>? FallbackSteps = null, double Pan = 0, int Volume = 100,
    IReadOnlyList<string>? Sequence = null, IReadOnlyList<string>? Switches = null, bool Pulse = false);

/// <summary>What <see cref="SoundLibrary"/> lists (#906, #651): the entry for each <see cref="Cue"/> and the field
/// navigation sounds. Split from <c>SoundLibrary.cs</c>, which plays them (#2455).</summary>
public static class SoundLibraryEntries
{
    // What an ally's or enemy's hit sound needs (#855): the hits, and a line for each one, from the action lines or the
    // hits' own numbers.
    private static readonly string[] PlacedHitSwitches =
        ["speech.battleHits", "speech.battleActionLines or speech.battleHitSpeech=numbers|both"];

    // What every hit result sound needs (#2284): the hits and their action lines, the switch, and the level.
    private static readonly string[] HitResultSwitches =
    [
        "speech.battleHits", "speech.battleActionLines", "speech.battleHitSounds",
        "speech.battleHitResult=sounds|both",
    ];

    /// <summary>The library entry for a <see cref="Cue"/> (#651, #906). Throws for any unmapped cue so a test catches a
    /// new <see cref="Cue"/> member missing from the library.</summary>
    public static SoundLibraryEntry ForCue(Cue cue) => cue switch
    {
        Cue.AllyHit => new(
            "Ally hit",
            "someone in your party was hit",
            "Someone in your party was hit, just before the damage number is read. Two low notes going down.",
            Cue: Cue.AllyHit,
            Switches: PlacedHitSwitches),
        Cue.EnemyHit => new(
            "Enemy hit",
            "an enemy was hit",
            "An enemy was hit, just before the damage number is read. Two high notes going up, quicker and brighter.",
            Cue: Cue.EnemyHit,
            Switches: PlacedHitSwitches),
        Cue.Mark => new(
            "Mark",
            "the mark key wrote a marker to the report log",
            "You pressed the mark key and the mod wrote a marker to its report log. Two short high clicks on the same note. " +
            "Guidance plays it too, as it moves on to its next target.",
            Cue: Cue.Mark,
            Switches: ["report.markKey or field.guidance or field.objectiveGuidance"]),
        Cue.EnemyNoticed => new(
            "Enemy noticed",
            "a field enemy near you noticed you",
            "A field enemy near you noticed you. Two notes see-sawing twice, high-low-high-low like a short siren, from the enemy's side. " +
            "With navigation sound files on and sound set 1 or 3, they are high, clear pings; this plays that sound.",
            Cue: Cue.EnemyNoticed,
            SampleFile: "enemy-noticed.wav",
            Switches: ["field.enemyAwareness"]),
        Cue.EnemyGaveUp => new(
            "Enemy gave up",
            "a field enemy gave up the search",
            "A field enemy that noticed you gave up the search. Three notes falling, softer than the notice, from the " +
            "enemy's side. With navigation sound files on and sound set 1 or 3, they are high, soft mallet strokes " +
            "that ring into each other and bend down at the end; this plays that sound.",
            Cue: Cue.EnemyGaveUp,
            SampleFile: "enemy-gave-up.wav",
            Switches: ["field.enemyAwareness"]),
        Cue.StrikeInReach => new(
            "Strike in reach",
            "a field enemy is in reach of your strike",
            "A field enemy came within reach of your strike, in front of you: attack now and the strike lands. Three " +
            "quick high notes climbing an octave, from the enemy's side. With navigation sound files on and sound set " +
            "1 or 3 they are bright bell strokes; this plays that sound.",
            Cue: Cue.StrikeInReach,
            SampleFile: "strike-in-reach.wav",
            Switches: ["field.strikeReach"]),
        Cue.SquadBattleInReach => new(
            "Squad Battle in reach",
            "a field enemy is close enough to start a Squad Battle",
            "A field enemy came close enough to start a Squad Battle with the engage button, stunned or not. A low " +
            "note twice, then a fifth up, like a short horn call, from the enemy's side. With navigation sound files " +
            "on and sound set 1 or 3 it is a brassy call; this plays that sound.",
            Cue: Cue.SquadBattleInReach,
            SampleFile: "squad-battle-in-reach.wav",
            Switches: ["field.squadBattleCue"]),
        Cue.SidePath => new(
            "Side path",
            "a way opens off the corridor ahead",
            "A walkable branch leaves the corridor a few steps ahead, with side path sound set to cue: from the " +
            "branch's side, or in the middle where the path forks. Two soft notes going up.",
            Cue: Cue.SidePath,
            Switches: ["field.sidePaths", "field.sidePathSound=cue"]),
        Cue.DeadEnd => new(
            "Dead end",
            "the corridor ends ahead with no way on",
            "The floor ends a few steps ahead with no way on, with side path sound set to cue. Two low notes going " +
            "down.",
            Cue: Cue.DeadEnd,
            Switches: ["field.sidePaths", "field.sidePathSound=cue"]),
        Cue.HitWeak => new(
            "Weak hit",
            "an action hit a weakness",
            "An action hit a weakness, its most notable result, after the hit sound, with hit results set to " +
            "sounds or both. A note leaping an octave up and held, bright.",
            Cue: Cue.HitWeak,
            Switches: HitResultSwitches),
        Cue.HitCritical => new(
            "Critical hit",
            "an action landed a critical",
            "An action landed a critical, after the hit sound, with hit results set to sounds or both. A very " +
            "high quick trill, then a note higher still: the highest sound.",
            Cue: Cue.HitCritical,
            Switches: HitResultSwitches),
        Cue.HitNulled => new(
            "Nulled hit",
            "an action was nulled and did nothing",
            "An action was nulled, after any hit sound, with hit results set to sounds or both. One low flat " +
            "note, cut short.",
            Cue: Cue.HitNulled,
            Switches: HitResultSwitches),
        Cue.HitResist => new(
            "Resisted hit",
            "an action was resisted",
            "An action was resisted, after the hit sound, with hit results set to sounds or both. The weak " +
            "hit's leap made small and low.",
            Cue: Cue.HitResist,
            Switches: HitResultSwitches),
        Cue.HitMissed => new(
            "Missed hit",
            "an action missed",
            "An action missed, after any hit sound, with hit results set to sounds or both. A quick swoop down, " +
            "with no note to hold on to.",
            Cue: Cue.HitMissed,
            Switches: HitResultSwitches),
        Cue.NewArchetype => new(
            "New archetype",
            "a party member gained an archetype",
            "A party member gained an archetype, as the line that names it is queued, with new archetypes on. A " +
            "major chord climbed quickly, a breath, then the top note: a small fanfare.",
            Cue: Cue.NewArchetype,
            Switches: ["speech.newArchetype"]),
        Cue.LinesNotSpoken => new(
            "Lines not spoken",
            "NVDA isn't speaking the mod's lines",
            "NVDA takes the mod's lines but isn't speaking them, most likely because its sleep mode " +
            "is on in the game window. To turn it off, press NVDA, Shift and S in the game window, or NVDA, Shift and " +
            "Z on the laptop layout. Two short rings, like an old telephone, at most once a minute.",
            Cue: Cue.LinesNotSpoken),
        Cue.NothingToRead => new(
            "Nothing to describe",
            "this part of the scene has no description",
            "You pressed the details key in a scene or movie, and there is nothing to read for this part. One short, " +
            "quiet, dull knock.",
            Cue: Cue.NothingToRead,
            Switches: ["speech.sceneDescriptions"]),
        _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, $"Cue.{cue} has no SoundLibrary entry"),
    };

    /// <summary>Every cue in the library: all <see cref="Cue"/> members first, then the field navigation sounds.</summary>
    public static IReadOnlyList<SoundLibraryEntry> All { get; } =
    [
        .. Enum.GetValues<Cue>().Select(ForCue),
        new(
            "Guidance beep",
            "points toward what the mod is guiding you to",
            "The way to what you asked the mod to guide you to in the field: from the side it is on, high ahead and low behind, faster as you near it.",
            Channel: ToneChannel.Guidance,
            FallbackSteps: [new ToneStep(660, 90)],
            Volume: 95,
            Switches: ["field.guidance or field.objectiveGuidance"]),
        new(
            "Sonar: person",
            "a person near you in the field",
            "A person near you in the field: a middle note from the side they are on, louder when nearer.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-people.wav",
            FallbackSteps: [new ToneStep(659, 70)],
            Switches: ["field.sonar", "limits.field.sonarMode"]),
        new(
            "Sonar: object",
            "an object, chest or examine spot near you",
            "An object, chest or examine spot near you in the field: a high note from the side it is on, louder when nearer.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-objects.wav",
            FallbackSteps: [new ToneStep(988, 70)],
            Switches: ["field.sonar", "limits.field.sonarMode"]),
        new(
            "Sonar: exit",
            "a door or exit near you",
            "A door or exit near you in the field: a low note from the side it is on, louder when nearer.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-exits.wav",
            FallbackSteps: [new ToneStep(330, 70)],
            Switches: ["field.sonar", "limits.field.sonarMode"]),
        new(
            "Sonar: pickup",
            "something to pick up near you",
            "Something to pick up near you in the field: two quick bright notes rising, like a coin, from the side it " +
            "is on, louder when nearer. Unlike people and objects, so one beside them isn't missed.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-pickups.wav",
            FallbackSteps: [new ToneStep(1319, 50), new ToneStep(1976, 60)],
            Switches: ["field.sonar", "limits.field.sonarMode", "field.pickupVoice", "limits.field.pickupVoiceVolume"]),
        new(
            "Scan pulse",
            "one press pings what is around you, nearest first",
            "The scan pulse key or chord sends one ring out around you. Each thing it reaches pings once from the side " +
            "it is on, with its sonar sound, so nearer things ping first and farther ones quieter: here a person, a " +
            "door, a pickup and an enemy, each farther than the last. An enemy pings with its enemy pulse, a drop " +
            "with the wall's sound and the objective with the guidance beep's note. Testing, off by default.",
            Channel: ToneChannel.ScanPulse,
            Sequence: ["Sonar: person", "Sonar: exit", "Sonar: pickup", "Enemy pulse"],
            Switches: ["field.scanPulse"]),
        new(
            "Enemy pulse",
            "a field enemy near you, pulsing from where it stands",
            "A field enemy within 30 steps pulses from where it stands, louder as it nears, so you know where enemies are " +
            "without looking. Once it can see you it pulses louder and almost twice as fast, on the same notes. This plays the " +
            "sound chosen under Sight zone sound as an enemy beside you: two pulses before it sees you, then three after.",
            Channel: ToneChannel.SightZone,
            SampleFile: "sight-zone.wav",
            Volume: EnemyPulse.NearVolume,
            Switches: ["field.sightZones"],
            Pulse: true),
        new(
            "Wall ahead",
            "a wall ahead of you in the field",
            "A wall or walkable edge ahead of you in the field, louder as it nears. This plays the sound Wall sound is set to: a pitched tone (the highest of four), a low hum of noise, or a soft pad.",
            Channel: ToneChannel.Wall,
            SampleFile: "wall-ahead.wav",
            FallbackSteps: [new ToneStep(262, 350)],
            Switches: ["field.wallTones", "limits.field.wallVolume"]),
        new(
            "Wall left",
            "a wall to your left in the field",
            "A wall or walkable edge to your left in the field, louder as it nears. This plays the sound Wall sound is set to: a low pitched tone, a low hum of noise, or a soft pad.",
            Channel: ToneChannel.WallLeft,
            SampleFile: "wall-left.wav",
            FallbackSteps: [new ToneStep(196, 350)],
            Pan: -1,
            Switches: ["field.wallTones", "limits.field.wallVolume"]),
        new(
            "Wall right",
            "a wall to your right in the field",
            "A wall or walkable edge to your right in the field, louder as it nears. This plays the sound Wall sound is set to: a low pitched tone, a low hum of noise, or a soft pad.",
            Channel: ToneChannel.WallRight,
            SampleFile: "wall-right.wav",
            FallbackSteps: [new ToneStep(196, 350)],
            Pan: 1,
            Switches: ["field.wallTones", "limits.field.wallVolume"]),
        new(
            "Wall behind",
            "a wall behind you in the field",
            "A wall or walkable edge behind you in the field, louder as it nears. This plays the sound Wall sound is set to: a pitched tone (the lowest of four), a low hum of noise, or a soft pad.",
            Channel: ToneChannel.WallBehind,
            SampleFile: "wall-behind.wav",
            FallbackSteps: [new ToneStep(131, 350)],
            Switches: ["field.wallTones", "limits.field.wallVolume"]),
        new(
            "Landmark chime",
            "a quiet chime from the nearest exit",
            "A quiet, soft round bell from the direction of the nearest exits, the same loudness near or far: the " +
            "direction is what it tells you.",
            Channel: ToneChannel.Landmark,
            SampleFile: "landmark.wav",
            FallbackSteps: [new ToneStep(523, 300)],
            Volume: FieldToneVolumes.LandmarkChime,
            Switches: ["field.landmarks"]),
        new(
            "Blocked bump",
            "you are pushing against something you can't pass",
            "A short low thud when you hold a move key or the left stick for 0.4 seconds without moving.",
            Channel: ToneChannel.Bump,
            SampleFile: "bump.wav",
            FallbackSteps: [new ToneStep(90, 150)],
            Switches: ["field.blockedBump"]),
        new(
            "Route ping: straight",
            "a straight path to the nearby place",
            "The way to the place you stepped to in the nearby list when the route runs straight: two quick high notes.",
            Channel: ToneChannel.Route,
            SampleFile: "route-straight.wav",
            FallbackSteps: [new ToneStep(1319, 50), new ToneStep(0, 30), new ToneStep(1319, 50)],
            Switches: ["field.nearby", "field.routePings", "limits.field.routePingVolume"]),
        new(
            "Route ping: around a corner",
            "a path that bends around a corner",
            "The way to the place you stepped to in the nearby list when the route bends: two rising notes from the next corner.",
            Channel: ToneChannel.Route,
            SampleFile: "route-around.wav",
            FallbackSteps: [new ToneStep(784, 60), new ToneStep(1175, 60)],
            Switches: ["field.nearby", "field.routePings", "limits.field.routePingVolume"]),
        new(
            "Route ping: no path",
            "no walking path found to the place",
            "When the walking map holds no path to the place you stepped to in the nearby list: one low note.",
            Channel: ToneChannel.Route,
            SampleFile: "route-nopath.wav",
            FallbackSteps: [new ToneStep(220, 150)],
            Switches: ["field.nearby", "field.routePings", "limits.field.routePingVolume"]),
    ];
}
