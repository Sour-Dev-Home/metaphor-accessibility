using System.Buffers.Binary;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>A sound library section in the mod's settings menu (#906, #651): lists every mod sound cue (<see cref="Cue"/>
/// and the field navigation sounds from <c>docs/players/reference/sound-cues.md</c>) and plays it on focus, and again on
/// Enter, A, Left or Right, with its spoken name and what it means, so players learn the sounds outside play. A row plays
/// whether or not its own sound is on, and says when it is off (#2487, <see cref="SoundSwitches"/>).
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
    private readonly SoundSwitches switches;
    private readonly Lock gate = new();
    private readonly Dictionary<string, CueSample> fallbackSamples = new(StringComparer.Ordinal);
    private ToneChannel? activeChannel;

    /// <param name="cues">The feature's gated cue player.</param>
    /// <param name="bank">The generated navigation WAV files from <c>data/sounds</c>, loaded when first needed.</param>
    /// <param name="source">What the field plays for each navigation sound under the settings now (#2067), read on each
    /// preview; null before the field provides it, when a row plays the set 1 file from <paramref name="bank"/>.</param>
    /// <param name="settings">The settings in force, read on each preview.</param>
    /// <param name="catalogue">Every module's settings, for what turns each sound on; none when omitted.</param>
    public SoundLibrary(
        ICuePlayer cues, Func<SoundBank>? bank = null, Func<INavSoundSource?>? source = null, Func<ModSettings>? settings = null,
        SettingCatalogue? catalogue = null)
    {
        ArgumentNullException.ThrowIfNull(cues);
        this.cues = cues;
        this.bank = bank ?? (() => SoundBank.Empty);
        this.source = source ?? (() => null);
        this.settings = settings ?? (() => ModSettings.Defaults);
        switches = new SoundSwitches(catalogue ?? SettingCatalogue.Empty);
    }

    /// <summary>The rows to append to <see cref="SettingsMenu"/> while <see cref="MenusFeature.SoundLibrary"/> is on.
    /// </summary>
    public IReadOnlyList<PlayerSetting> Rows() =>
        [.. SoundLibraryEntries.All.Select(entry => (PlayerSetting)new Row(this, entry))];

    /// <summary>Plays <paramref name="entry"/> once, whether or not its sound is on.</summary>
    public void Play(SoundLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Quiet();
        if (entry.Cue is { } cue)
        {
            // The battle hits play their recorded files under sampled sounds, as the battle does (#855); a cue with a
            // designed sound (#1085) plays what the field plays for it, else its notes.
            var hit = SampledSounds.For(cue, bank(), SampledSounds.On(settings()));
            cues.Preview(cue, hit ?? (entry.SampleFile is { } designed ? SampleOf(designed) : null));
            return;
        }
        if (entry.Channel is not { } channel)
        {
            return;
        }
        if (entry.Pulse)
        {
            lock (gate)
            {
                activeChannel = channel;
            }
            // Its real level: the field's own volumes, and through the 3D audio while that is on, as the field plays it.
            cues.Hold(channel, new HeldTone(
                EnemyPulse.Hertz, entry.Pan, EnemyPulse.SeenVolume, EnemyPulse.Preview(PulseOf(entry)),
                Hrtf: switches.IsOn("field.hrtf", settings())));
            return;
        }
        var sample = entry.Sequence is { } sequence
            ? Sequenced(entry.Spoken, sequence)
            : (entry.SampleFile is { } file ? SampleOf(file) : null) ?? SampleFor(entry);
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

    // The enemy pulse's file as the field plays it; null for its tone.
    private CueSample? PulseOf(SoundLibraryEntry entry) => entry.SampleFile is { } file ? SampleOf(file) : null;

    // The named entries' sounds at their own volumes, each cut to the spacing and faded out at its end, one spacing
    // apart, each a little quieter than the one before, as a scan's farther pings are.
    private CueSample? Sequenced(string name, IReadOnlyList<string> names)
    {
        var spacing = SequenceSpacingMilliseconds * CueWave.SampleRate / 1000;
        var fade = spacing / 4;
        var mixed = new float[spacing * names.Count];
        for (var n = 0; n < names.Count; n++)
        {
            var entry = SoundLibraryEntries.All.Single(e => e.Spoken == names[n]);
            var played = entry.Pulse
                ? EnemyPulse.Shaped(PulseOf(entry))
                : (entry.SampleFile is { } file ? SampleOf(file) : null) ?? SampleFor(entry);
            if (played is not { } part)
            {
                continue;
            }
            // Gain is the volume's square, as the mixer's.
            var gain = (1f - (0.15f * n)) * (entry.Volume / 100f) * (entry.Volume / 100f);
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
        : PlayerSetting(SoundLibrary.Section, Entry.Spoken, Entry.Description + Library.switches.Help(Entry)), IPreviewRow
    {
        // In Sounds and volume, "Hear the sounds" (#1174).
        public override string Key => SettingsLayout.HearTheSoundsKey;

        public override string Value(ModSettings settings) =>
            Library.switches.Prefix(Entry, settings) + Entry.Meaning;

        public override SettingChange? Change(ModSettings settings, int steps) => null;

        public void Preview() => Library.Play(Entry);
    }
}

/// <summary>A row in <see cref="SettingsMenu"/> that plays a preview sound when focused or activated (#906).</summary>
internal interface IPreviewRow
{
    void Preview();
}
