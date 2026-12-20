using System.Buffers.Binary;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>One entry in <see cref="SoundLibrary"/> (#906, #651): what it is called, what it means in short on focus,
/// and the fuller description (meaning and sound) on the details key. An entry with a <paramref name="Sequence"/>
/// (#2287) plays the sounds of the entries it names, by their spoken names, one after another.</summary>
public sealed record SoundLibraryEntry(
    string Spoken, string Meaning, string Description, Cue? Cue = null, ToneChannel? Channel = null,
    string? SampleFile = null, IReadOnlyList<ToneStep>? FallbackSteps = null, double Pan = 0, int Volume = 100,
    int? ClipMilliseconds = null, IReadOnlyList<string>? Sequence = null);

/// <summary>A sound library section in the mod's settings menu (#906, #651): lists every mod sound cue (<see cref="Cue"/>
/// and the field navigation sounds from <c>docs/players/reference/sound-cues.md</c>) and plays it on focus, and again on
/// Enter, A, Left or Right, with its spoken name and what it means, so players learn the sounds outside play.
/// <para>Idea from Coswars (MERLIN), a blind-accessible shooter, coswars.com, its public blog pages (read 2026-11-24);
/// idea only, no code published or read (CREDITS.md).</para></summary>
[FeatureSetting<MenusFeature>(MenusFeature.SoundLibrary)]
public sealed class SoundLibrary
{
    /// <summary>The settings menu section heading.</summary>
    public const string Section = "Hear the sounds";

    /// <summary>How far apart a sequence's sounds start (#2287): the scan pulse's pings come at least 300 ms apart, and
    /// a little more lets each be told apart here, where the ring's distances can't be heard.</summary>
    public const int SequenceSpacingMilliseconds = 400;

    private readonly ICuePlayer cues;
    private readonly Func<SoundBank> bank;
    private readonly Func<INavSoundSource?> source;
    private readonly Func<ModSettings> settings;
    private readonly Lock gate = new();
    private readonly Dictionary<string, CueSample> fallbackSamples = new(StringComparer.Ordinal);
    private ToneChannel? activeChannel;

    /// <param name="cues">The feature's gated cue player.</param>
    /// <param name="bank">The generated navigation WAV files from <c>data/sounds</c>, loaded when first needed.</param>
    /// <param name="source">What the field plays for each navigation sound under the settings now (#2067), read on each
    /// preview; null before the field provides it, when a row plays the set 1 file from <paramref name="bank"/>.</param>
    /// <param name="settings">The settings in force, read on each preview.</param>
    public SoundLibrary(
        ICuePlayer cues, Func<SoundBank>? bank = null, Func<INavSoundSource?>? source = null, Func<ModSettings>? settings = null)
    {
        ArgumentNullException.ThrowIfNull(cues);
        this.cues = cues;
        this.bank = bank ?? (() => SoundBank.Empty);
        this.source = source ?? (() => null);
        this.settings = settings ?? (() => ModSettings.Defaults);
    }

    /// <summary>The library entry for a <see cref="Cue"/> (#651, #906). Throws for any unmapped cue so a test catches a
    /// new <see cref="Cue"/> member missing from the library.</summary>
    public static SoundLibraryEntry ForCue(Cue cue) => cue switch
    {
        Cue.AllyHit => new(
            "Ally hit",
            "someone in your party was hit",
            "Someone in your party was hit, just before the damage number is read. Two low notes going down.",
            Cue: Cue.AllyHit),
        Cue.EnemyHit => new(
            "Enemy hit",
            "an enemy was hit",
            "An enemy was hit, just before the damage number is read. Two high notes going up, quicker and brighter.",
            Cue: Cue.EnemyHit),
        Cue.Mark => new(
            "Mark",
            "the mark key wrote a marker to the report log",
            "You pressed the mark key and the mod wrote a marker to its report log. Two short high clicks on the same note.",
            Cue: Cue.Mark),
        Cue.EnemyNoticed => new(
            "Enemy noticed",
            "a field enemy near you noticed you",
            "A field enemy near you noticed you. Two notes see-sawing twice, high-low-high-low like a short siren, from the enemy's side. " +
            "With navigation sound files on and sound set 1 or 3, they are high, clear pings; this plays that sound.",
            Cue: Cue.EnemyNoticed,
            SampleFile: "enemy-noticed.wav"),
        Cue.EnemyGaveUp => new(
            "Enemy gave up",
            "a field enemy gave up the search",
            "A field enemy that noticed you gave up the search. Three notes falling, softer than the notice, from the " +
            "enemy's side. With navigation sound files on and sound set 1 or 3, they are high, soft mallet strokes " +
            "that ring into each other and bend down at the end; this plays that sound.",
            Cue: Cue.EnemyGaveUp,
            SampleFile: "enemy-gave-up.wav"),
        Cue.StrikeInReach => new(
            "Strike in reach",
            "a field enemy is in reach of your strike",
            "A field enemy came within reach of your strike, in front of you: attack now and the strike lands. Three " +
            "quick high notes climbing an octave, from the enemy's side. With navigation sound files on and sound set " +
            "1 or 3 they are bright bell strokes; this plays that sound.",
            Cue: Cue.StrikeInReach,
            SampleFile: "strike-in-reach.wav"),
        Cue.SquadBattleInReach => new(
            "Squad Battle in reach",
            "a field enemy is close enough to start a Squad Battle",
            "A field enemy came close enough to start a Squad Battle with the engage button, stunned or not. A low " +
            "note twice, then a fifth up, like a short horn call, from the enemy's side. With navigation sound files " +
            "on and sound set 1 or 3 it is a brassy call; this plays that sound.",
            Cue: Cue.SquadBattleInReach,
            SampleFile: "squad-battle-in-reach.wav"),
        Cue.SidePath => new(
            "Side path",
            "a way opens off the corridor ahead",
            "A walkable branch leaves the corridor a few steps ahead, with side path sound set to cue: from the " +
            "branch's side, or in the middle where the path forks. Two soft notes going up.",
            Cue: Cue.SidePath),
        Cue.DeadEnd => new(
            "Dead end",
            "the corridor ends ahead with no way on",
            "The floor ends a few steps ahead with no way on, with side path sound set to cue. Two low notes going " +
            "down.",
            Cue: Cue.DeadEnd),
        Cue.HitWeak => new(
            "Weak hit",
            "an action hit a weakness",
            "An action hit a weakness, its most notable result, after the hit sound, with hit results set to " +
            "sounds or both. A note leaping an octave up and held, bright.",
            Cue: Cue.HitWeak),
        Cue.HitCritical => new(
            "Critical hit",
            "an action landed a critical",
            "An action landed a critical, after the hit sound, with hit results set to sounds or both. A very " +
            "high quick trill, then a note higher still: the highest sound.",
            Cue: Cue.HitCritical),
        Cue.HitNulled => new(
            "Nulled hit",
            "an action was nulled and did nothing",
            "An action was nulled, after any hit sound, with hit results set to sounds or both. One low flat " +
            "note, cut short.",
            Cue: Cue.HitNulled),
        Cue.HitResist => new(
            "Resisted hit",
            "an action was resisted",
            "An action was resisted, after the hit sound, with hit results set to sounds or both. The weak " +
            "hit's leap made small and low.",
            Cue: Cue.HitResist),
        Cue.HitMissed => new(
            "Missed hit",
            "an action missed",
            "An action missed, after any hit sound, with hit results set to sounds or both. A quick swoop down, " +
            "with no note to hold on to.",
            Cue: Cue.HitMissed),
        Cue.NewArchetype => new(
            "New archetype",
            "a party member gained an archetype",
            "A party member gained an archetype, as the line that names it is queued, with new archetypes on. A " +
            "major chord climbed quickly, a breath, then the top note: a small fanfare.",
            Cue: Cue.NewArchetype),
        _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, $"Cue.{cue} has no SoundLibrary entry"),
    };

    /// <summary>Every cue in the library: all <see cref="Cue"/> members first, then the field navigation sounds.</summary>
    public static IReadOnlyList<SoundLibraryEntry> Entries { get; } =
    [
        .. Enum.GetValues<Cue>().Select(ForCue),
        new(
            "Guidance beep",
            "points toward what the mod is guiding you to",
            "The way to what you asked the mod to guide you to in the field: from the side it is on, high ahead and low behind, faster as you near it.",
            Channel: ToneChannel.Guidance,
            FallbackSteps: [new ToneStep(660, 90)],
            Volume: 95),
        new(
            "Sonar: person",
            "a person near you in the field",
            "A person near you in the field: a middle note from the side they are on, louder when nearer.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-people.wav",
            FallbackSteps: [new ToneStep(659, 70)]),
        new(
            "Sonar: object",
            "an object, chest or examine spot near you",
            "An object, chest or examine spot near you in the field: a high note from the side it is on, louder when nearer.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-objects.wav",
            FallbackSteps: [new ToneStep(988, 70)]),
        new(
            "Sonar: exit",
            "a door or exit near you",
            "A door or exit near you in the field: a low note from the side it is on, louder when nearer.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-exits.wav",
            FallbackSteps: [new ToneStep(330, 70)]),
        new(
            "Sonar: pickup",
            "something to pick up near you",
            "Something to pick up near you in the field: two quick bright notes rising, like a coin, from the side it " +
            "is on, louder when nearer. Unlike people and objects, so one beside them isn't missed.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-pickups.wav",
            FallbackSteps: [new ToneStep(1319, 50), new ToneStep(1976, 60)]),
        new(
            "Sonar: enemy",
            "a field enemy near you",
            "A field enemy near you, within the enemy voice's range: a high, fluttering hiss from the side it is on, " +
            "louder when nearer. Testing, off by default.",
            Channel: ToneChannel.Sonar,
            SampleFile: "sonar-enemies.wav",
            FallbackSteps: [new ToneStep(110, 120), new ToneStep(156, 120)]),
        new(
            "Scan pulse",
            "one press pings what is around you, nearest first",
            "The scan pulse key or chord sends one ring out around you. Each thing it reaches pings once from the side " +
            "it is on, with its sonar sound, so nearer things ping first and farther ones quieter: here a person, a " +
            "door, a pickup and an enemy, each farther than the last. A drop pings with the wall's sound and the " +
            "objective with the guidance beep's note. Testing, off by default.",
            Channel: ToneChannel.ScanPulse,
            Sequence: ["Sonar: person", "Sonar: exit", "Sonar: pickup", "Sonar: enemy"]),
        new(
            "Enemy pulse",
            "a field enemy near you, pulsing from where it stands",
            "A field enemy within 20 steps pulses from where it stands, so you know where enemies are without looking: " +
            "the first 0.4 seconds of the sound chosen under Sight zone sound, from the side it is on. This plays that sound.",
            Channel: ToneChannel.SightZone,
            SampleFile: "sight-zone.wav",
            FallbackSteps: [new ToneStep(330, 400)],
            Volume: FieldToneVolumes.EnemyPulseNearest,
            ClipMilliseconds: 400),
        new(
            "Wall ahead",
            "a wall ahead of you in the field",
            "A wall or walkable edge ahead of you in the field, louder as it nears. This plays the sound Wall sound is set to: a pitched tone (the highest of four), a low hum of noise, or a soft pad.",
            Channel: ToneChannel.Wall,
            SampleFile: "wall-ahead.wav",
            FallbackSteps: [new ToneStep(262, 350)]),
        new(
            "Wall left",
            "a wall to your left in the field",
            "A wall or walkable edge to your left in the field, louder as it nears. This plays the sound Wall sound is set to: a low pitched tone, a low hum of noise, or a soft pad.",
            Channel: ToneChannel.WallLeft,
            SampleFile: "wall-left.wav",
            FallbackSteps: [new ToneStep(196, 350)],
            Pan: -1),
        new(
            "Wall right",
            "a wall to your right in the field",
            "A wall or walkable edge to your right in the field, louder as it nears. This plays the sound Wall sound is set to: a low pitched tone, a low hum of noise, or a soft pad.",
            Channel: ToneChannel.WallRight,
            SampleFile: "wall-right.wav",
            FallbackSteps: [new ToneStep(196, 350)],
            Pan: 1),
        new(
            "Wall behind",
            "a wall behind you in the field",
            "A wall or walkable edge behind you in the field, louder as it nears. This plays the sound Wall sound is set to: a pitched tone (the lowest of four), a low hum of noise, or a soft pad.",
            Channel: ToneChannel.WallBehind,
            SampleFile: "wall-behind.wav",
            FallbackSteps: [new ToneStep(131, 350)]),
        new(
            "Landmark chime",
            "a quiet chime from the nearest exit",
            "A quiet, soft round bell from the direction of the nearest exits, the same loudness near or far: the " +
            "direction is what it tells you.",
            Channel: ToneChannel.Landmark,
            SampleFile: "landmark.wav",
            FallbackSteps: [new ToneStep(523, 300)],
            Volume: FieldToneVolumes.LandmarkChime),
        new(
            "Blocked bump",
            "you are pushing against something you can't pass",
            "A short low thud when you hold a move key or the left stick for 0.4 seconds without moving.",
            Channel: ToneChannel.Bump,
            SampleFile: "bump.wav",
            FallbackSteps: [new ToneStep(90, 150)]),
        new(
            "Route ping: straight",
            "a straight path to the nearby place",
            "The way to the place you stepped to in the nearby list when the route runs straight: two quick high notes.",
            Channel: ToneChannel.Route,
            SampleFile: "route-straight.wav",
            FallbackSteps: [new ToneStep(1319, 50), new ToneStep(0, 30), new ToneStep(1319, 50)]),
        new(
            "Route ping: around a corner",
            "a path that bends around a corner",
            "The way to the place you stepped to in the nearby list when the route bends: two rising notes from the next corner.",
            Channel: ToneChannel.Route,
            SampleFile: "route-around.wav",
            FallbackSteps: [new ToneStep(784, 60), new ToneStep(1175, 60)]),
        new(
            "Route ping: no path",
            "no walking path found to the place",
            "When the walking map holds no path to the place you stepped to in the nearby list: one low note.",
            Channel: ToneChannel.Route,
            SampleFile: "route-nopath.wav",
            FallbackSteps: [new ToneStep(220, 150)]),
    ];

    /// <summary>The rows to append to <see cref="SettingsMenu"/> while <see cref="MenusFeature.SoundLibrary"/> is on.
    /// </summary>
    public IReadOnlyList<PlayerSetting> Rows() =>
        [.. Entries.Select(entry => (PlayerSetting)new Row(this, entry))];

    /// <summary>Plays <paramref name="entry"/> once.</summary>
    public void Play(SoundLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Quiet();
        if (entry.Cue is { } cue)
        {
            // The battle hits play their recorded files under sampled sounds, as the battle does (#855); a cue with a
            // designed sound (#1085) plays what the field plays for it, else its notes.
            var hit = SampledSounds.For(cue, bank(), SampledSounds.On(settings()));
            cues.Play(cue, 0, headShadow: false, hit ?? (entry.SampleFile is { } designed ? SampleOf(designed) : null));
            return;
        }
        if (entry.Channel is not { } channel)
        {
            return;
        }
        var sample = entry.Sequence is { } sequence
            ? Sequenced(entry.Spoken, sequence)
            : (entry.SampleFile is { } file ? SampleOf(file) : null) ?? SampleFor(entry);
        if (sample is not null && entry.ClipMilliseconds is { } clip)
        {
            var kept = Math.Min(sample.Samples.Length, clip * CueWave.SampleRate / 1000);
            sample = CueSample.FromSamples(sample.Name + " (clipped)", sample.Samples[..kept].ToArray());
        }
        var hertz = entry.FallbackSteps is { Count: > 0 } steps && steps[0].Hertz > 0 ? steps[0].Hertz : 440;
        lock (gate)
        {
            activeChannel = channel;
        }
        cues.Hold(channel, new HeldTone(hertz, entry.Pan, entry.Volume, sample, Loops: false, Broadband: true));
    }

    // The sample the field plays for this set 1 file under the settings now; set 1's file from the folder when the field
    // has not provided its source (#2067).
    private CueSample? SampleOf(string setOneFile) =>
        source() is { } field ? field.Resolve(setOneFile).Sample : bank().Find(setOneFile);

    // The named entries' sounds, each cut to the spacing and faded out at its end, one spacing apart, each a little
    // quieter than the one before, as a scan's farther pings are.
    private CueSample? Sequenced(string name, IReadOnlyList<string> names)
    {
        var spacing = SequenceSpacingMilliseconds * CueWave.SampleRate / 1000;
        var fade = spacing / 4;
        var mixed = new float[spacing * names.Count];
        for (var n = 0; n < names.Count; n++)
        {
            var entry = Entries.Single(e => e.Spoken == names[n]);
            if (((entry.SampleFile is { } file ? SampleOf(file) : null) ?? SampleFor(entry)) is not { } part)
            {
                continue;
            }
            var gain = 1f - (0.15f * n);
            var length = Math.Min(spacing, part.Samples.Length);
            for (var i = 0; i < length; i++)
            {
                var tail = Math.Min(1f, (length - i) / (float)fade);
                mixed[(n * spacing) + i] = part.Samples[i] * gain * tail;
            }
        }
        return CueSample.FromSamples(name, mixed);
    }

    /// <summary>Silences any preview channel currently playing.</summary>
    public void Quiet()
    {
        ToneChannel? channel;
        lock (gate)
        {
            channel = activeChannel;
            activeChannel = null;
        }
        if (channel is { } active)
        {
            cues.Silence(active);
        }
    }

    private CueSample? SampleFor(SoundLibraryEntry entry)
    {
        if (entry.FallbackSteps is not { Count: > 0 } steps)
        {
            return null;
        }
        lock (gate)
        {
            if (fallbackSamples.TryGetValue(entry.Spoken, out var cached))
            {
                return cached;
            }
            var rendered = CueWave.Samples(new CueTone(steps), 100);
            var wav = MonoWav(rendered);
            if (CueSample.Parse(entry.Spoken, wav, out _) is { } parsed)
            {
                fallbackSamples[entry.Spoken] = parsed;
                return parsed;
            }
            return null;
        }
    }

    private static byte[] MonoWav(ReadOnlySpan<short> samples)
    {
        var dataBytes = samples.Length * 2;
        var wav = new byte[44 + dataBytes];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4), (uint)(36 + dataBytes));
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), CueWave.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), CueWave.SampleRate * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(34), 16);
        "data"u8.CopyTo(wav.AsSpan(36));
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(40), (uint)dataBytes);
        for (var i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + (i * 2)), samples[i]);
        }
        return wav;
    }

    private sealed record Row(SoundLibrary Library, SoundLibraryEntry Entry)
        : PlayerSetting(SoundLibrary.Section, Entry.Spoken, Entry.Description), IPreviewRow
    {
        // In Sounds and volume, "Hear the sounds" (#1174).
        public override string Key => SettingsLayout.HearTheSoundsKey;

        public override string Value(ModSettings settings) => Entry.Meaning;

        public override SettingChange? Change(ModSettings settings, int steps) => null;

        public void Preview() => Library.Play(Entry);
    }
}

/// <summary>A row in <see cref="SettingsMenu"/> that plays a preview sound when focused or activated (#906).</summary>
internal interface IPreviewRow
{
    void Preview();
}
