using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The settings menu's sound library (#906, #651): lists every <see cref="Cue"/> and navigation sound cue,
/// plays it on focus and on Enter/A with its spoken name and meaning, and silences preview channels on move or close.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SoundLibraryTests
{
    private const int F2 = 0x71;
    private const int Down = 0x28;
    private const int PageUp = 0x21;
    private const int Enter = 0x0D;
    private const int F = 0x72;
    private const int Escape = 0x1B;

    private readonly RecordingAnnouncer said = new();
    private readonly RecordingCues cues = new();
    private bool libraryOn = true;

    private SettingsMenu MakeMenu()
    {
        var library = new SoundLibrary(cues);
        var rows = library.Rows();
        var settings = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
        return new SettingsMenu(
            () => PlayerSettings.GeneralSettings,
            () => settings.Current,
            (_, _) => true,
            said,
            () => SettingsMenuBindings.Default,
            () => MenuBindings.Default,
            () => true,
            _ => true)
        {
            MillisecondsNow = () => Environment.TickCount64,
            ExtraRows = () => libraryOn ? rows : [],
            QuietPreview = library.Quiet,
        };
    }

    private static void Press(SettingsMenu menu, int key)
    {
        menu.Keys([key]);
        menu.Keys([]);
    }

    [Fact]
    public void NoDescriptionNamesTheMarkKeyForItCanBeRebound()
    {
        // #1506: the mark key is bindable (keys.report.markKey), so its sound's line says "the mark key", not F8.
        var mark = Assert.Single(SoundLibraryEntries.All, entry => entry.Cue == Cue.Mark);

        Assert.DoesNotContain("F8", mark.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryCueInTheCatalogueIsListedAndPlayable()
    {
        var listedCues = SoundLibraryEntries.All.Select(entry => entry.Cue).OfType<Cue>().ToList();

        Assert.Equal(Enum.GetValues<Cue>(), listedCues);
        Assert.Throws<ArgumentOutOfRangeException>(() => SoundLibraryEntries.ForCue((Cue)999));

        var library = new SoundLibrary(cues);
        foreach (var entry in SoundLibraryEntries.All)
        {
            var before = cues.PlayedCues.Count + cues.HeldTones.Count;
            library.Play(entry);
            Assert.Equal(before + 1, cues.PlayedCues.Count + cues.HeldTones.Count);
        }
    }

    [Fact]
    public void TheAwarenessCuesPlayTheirDesignedFilesWhenTheFolderHasThem()
    {
        // #1085, #649: the library plays set 1's designed give-up and notice sounds; a cue with no file plays its notes.
        var folder = Directory.CreateTempSubdirectory("sound-library-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "enemy-gave-up.wav"), MonoWav(4410));
            File.WriteAllBytes(Path.Combine(folder, "enemy-noticed.wav"), MonoWav(4410));
            var library = new SoundLibrary(cues, () => SoundBank.Load(folder, _ => { }));

            library.Play(SoundLibraryEntries.ForCue(Cue.EnemyGaveUp));
            library.Play(SoundLibraryEntries.ForCue(Cue.EnemyNoticed));
            library.Play(SoundLibraryEntries.ForCue(Cue.EnemyHit));

            Assert.Equal([Cue.EnemyGaveUp, Cue.EnemyNoticed, Cue.EnemyHit], cues.PlayedCues);
            Assert.Equal(["enemy-gave-up.wav", "enemy-noticed.wav", null], cues.Samples);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static byte[] MonoWav(int frames)
    {
        var wav = new byte[44 + (frames * 2)];
        "RIFF"u8.CopyTo(wav);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), wav.Length - 8);
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 1);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), CueWave.SampleRate);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), CueWave.SampleRate * 2);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        "data"u8.CopyTo(wav.AsSpan(36));
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), frames * 2);
        for (var i = 0; i < frames; i++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + (i * 2)), 8000);
        }
        return wav;
    }

    [Fact]
    public void EverySoundIsARowInHearTheSoundsInSoundsAndVolumeAfterTheLayout()
    {
        var rows = SettingsLayout.Arrange(new SoundLibrary(cues).Rows(), advanced: false);

        Assert.Equal(SoundLibraryEntries.All.Select(entry => entry.Spoken), rows.Select(row => row.Spoken));
        Assert.All(rows, row =>
        {
            Assert.Equal(SettingsLayout.Sounds, row.Section);
            Assert.Equal("Hear the sounds", row.SubGroup);
        });
    }

    [Fact]
    public void FocusingAndActivatingSoundLibraryRowsPlaysCuesSpeaksMeaningAndSilencesOnMoveOrClose()
    {
        var menu = MakeMenu();
        Press(menu, F2);

        // PageUp from General jumps to the last section: Hear the sounds (this menu has no layout).
        Press(menu, PageUp);
        Assert.Equal(
            $"Hear the sounds. Ally hit, someone in your party was hit, 1 of {SoundLibraryEntries.All.Count}",
            said.Said[^1].Text);
        Assert.Equal([Cue.AllyHit], cues.PlayedCues);

        // Enter replays the cue and repeats its name and meaning without saving to settings.json.
        Press(menu, Enter);
        Assert.Equal("Ally hit, someone in your party was hit", said.Said[^1].Text);
        Assert.Equal([Cue.AllyHit, Cue.AllyHit], cues.PlayedCues);

        // Details key reads the fuller description including what it sounds like.
        Press(menu, F);
        Assert.Contains("Two low notes going down", said.Said[^1].Text, StringComparison.Ordinal);

        // Step down past the 5 Cue enum rows to Guidance beep (held tone preview).
        for (var i = 0; i < Enum.GetValues<Cue>().Length; i++)
        {
            Press(menu, Down);
        }
        Assert.Contains("Guidance beep, points toward what the mod is guiding you to", said.Said[^1].Text, StringComparison.Ordinal);
        Assert.Contains(cues.HeldTones, item => item.Channel == ToneChannel.Guidance && !item.Tone.Loops && item.Tone.Sample is not null);

        // Moving to the next row silences the Guidance preview channel before playing Sonar.
        Press(menu, Down);
        Assert.Contains(ToneChannel.Guidance, cues.Silenced);
        Assert.Contains(cues.HeldTones, item => item.Channel == ToneChannel.Sonar);

        // Closing silences the active preview channel.
        Press(menu, Escape);
        Assert.Contains(ToneChannel.Sonar, cues.Silenced);
    }

    [Theory]
    [InlineData(ToneChannel.Wall)]
    [InlineData(ToneChannel.WallBehind)]
    [InlineData(ToneChannel.WallLeft)]
    [InlineData(ToneChannel.WallRight)]
    public void AWallToneRowPlaysOnceThroughAsLoudAsTheOtherRows(ToneChannel channel)
    {
        var entry = SoundLibraryEntries.All.Single(e => e.Channel == channel);

        new SoundLibrary(cues).Play(entry);

        var (_, tone) = Assert.Single(cues.HeldTones);
        Assert.False(tone.Loops);
        Assert.Equal(100, tone.Volume);
        Assert.NotNull(tone.Sample);
    }

    [Fact]
    public void TheEnemyPulseTheLandmarkChimeAndTheBlockedBumpHaveRows()
    {
        // #2067: the three sounds the audit found missing; the bump and the landmark hold on their own channels.
        var names = SoundLibraryEntries.All.Select(entry => entry.Spoken).ToList();

        Assert.Contains("Enemy pulse", names);
        Assert.Contains("Landmark chime", names);
        Assert.Contains("Blocked bump", names);
        Assert.Equal(ToneChannel.Bump, SoundLibraryEntries.All.Single(e => e.Spoken == "Blocked bump").Channel);
        Assert.Equal(ToneChannel.Landmark, SoundLibraryEntries.All.Single(e => e.Spoken == "Landmark chime").Channel);
        Assert.Equal(ToneChannel.SightZone, SoundLibraryEntries.All.Single(e => e.Spoken == "Enemy pulse").Channel);
    }

    [Fact]
    public void ARowPlaysWhatTheFieldPlaysNowAndFollowsAChangeMadeWhileTheMenuIsOpen()
    {
        // #2067: the row asks the field's source on each preview, so a settings change is heard at the next press.
        var first = CueSample.FromSamples("sonar-people-c.wav", [0.1f, 0.2f]);
        var second = CueSample.FromSamples("sampled-sonar-people.wav", [0.3f, 0.4f]);
        var source = new FakeSource { Answer = first };
        var library = new SoundLibrary(cues, source: () => source);
        var people = SoundLibraryEntries.All.Single(e => e.Spoken == "Sonar: person");

        library.Play(people);
        source.Answer = second;
        library.Play(people);

        Assert.Equal(["sonar-people.wav", "sonar-people.wav"], source.Asked);
        Assert.Same(first, cues.HeldTones[0].Tone.Sample);
        Assert.Same(second, cues.HeldTones[1].Tone.Sample);
    }

    [Fact]
    public void ARowWithNoFileFromTheFieldPlaysItsToneAndNotTheSetOneFile()
    {
        var source = new FakeSource { Answer = null };
        var folder = Directory.CreateTempSubdirectory("sound-library-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "sonar-people.wav"), MonoWav(4410));
            var library = new SoundLibrary(cues, () => SoundBank.Load(folder, _ => { }), () => source);

            library.Play(SoundLibraryEntries.All.Single(e => e.Spoken == "Sonar: person"));

            var held = Assert.Single(cues.HeldTones).Tone;
            Assert.NotNull(held.Sample);
            Assert.NotEqual("sonar-people.wav", held.Sample.Name);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TheScanPulseRowPlaysTheSonarsSoundsInTurnEachQuieterOnItsOwnChannel()
    {
        // #2287: a person, a door, a pickup and an enemy, one spacing apart, as a scan pings them nearest first.
        var source = new FakeSource { Answer = CueSample.FromSamples("one", [.. Enumerable.Repeat(0.5f, 44100)]) };
        var library = new SoundLibrary(cues, source: () => source);

        library.Play(SoundLibraryEntries.All.Single(e => e.Spoken == "Scan pulse"));

        var held = Assert.Single(cues.HeldTones);
        Assert.Equal(ToneChannel.ScanPulse, held.Channel);
        Assert.Equal(["sonar-people.wav", "sonar-exits.wav", "sonar-pickups.wav", "sight-zone.wav"], source.Asked);
        var samples = held.Tone.Sample!.Samples.ToArray();
        var spacing = SoundLibrary.SequenceSpacingMilliseconds * CueWave.SampleRate / 1000;
        Assert.Equal(4 * spacing, samples.Length);
        var starts = Enumerable.Range(0, 4).Select(n => samples[(n * spacing) + (spacing / 8)]).ToList();
        Assert.Equal(starts.OrderDescending(), starts);
        Assert.True(starts[3] > 0);
    }

    [Fact]
    public void TheEnemyPulseRowPlaysTheChosenSoundUnseenThenSeenAtTheFieldsVolumesAndRates()
    {
        var file = CueSample.FromSamples("sight-zone-pulse.wav", [.. Enumerable.Repeat(0.5f, CueWave.SampleRate)]);
        var library = new SoundLibrary(cues, source: () => new FakeSource { Answer = file });

        library.Play(SoundLibraryEntries.All.Single(e => e.Spoken == "Enemy pulse"));

        var (channel, tone) = Assert.Single(cues.HeldTones);
        Assert.Equal(ToneChannel.SightZone, channel);
        Assert.False(tone.Loops);
        Assert.Equal(EnemyPulse.SeenVolume, tone.Volume);
        var samples = tone.Sample!.Samples.ToArray();
        // 100 ms into each pulse, two of an unaware enemy beside you, then three of one that sees you; silence between.
        double At(int milliseconds) => samples[milliseconds * CueWave.SampleRate / 1000];
        var near = 0.5 * EnemyPulse.NearVolume * EnemyPulse.NearVolume / 10000;
        Assert.Equal(near, At(100), 3);
        Assert.Equal(near, At(1300), 3);
        Assert.Equal(0.5, At(2500), 3);
        Assert.Equal(0.5, At(3200), 3);
        Assert.Equal(0.5, At(3900), 3);
        Assert.Equal(0, At(10));
        Assert.Equal(0, At(1000));
        Assert.Equal(0, At(3000));
    }

    // #2487: "Enemy noticed", "Enemy gave up" and "Strike in reach" are off by default and their rows were silent. Through
    // the real player at the default settings, every row reaches the device.
    [Fact]
    public void EveryRowIsHeardAtTheDefaultSettings()
    {
        foreach (var entry in SoundLibraryEntries.All)
        {
            var device = new CountingDevice();
            using (var player = new CuePlayer(device, () => ModSettings.Defaults, problem => Assert.Fail(problem)))
            {
                new SoundLibrary(player).Play(entry);
                Assert.True(device.Heard.Wait(TimeSpan.FromSeconds(10)), $"{entry.Spoken} is silent");
            }
        }
    }

    // Plays instantly, and says when anything but silence was written.
    private sealed class CountingDevice : IWaveDevice, IWaveOut
    {
        public ManualResetEventSlim Heard { get; } = new();

        public IWaveOut Open(int slots, int framesPerSlot) => this;

        public void Write(int slot, ReadOnlySpan<short> frames)
        {
            if (frames.ContainsAnyExcept((short)0))
            {
                Heard.Set();
            }
        }

        public SlotState Release(int slot) => SlotState.Released;

        public void Reset()
        {
        }

        public void Close()
        {
        }
    }

    [Fact]
    public void ARowSaysWhenItsSoundIsOffOrAVolumeSilencesIt()
    {
        string Value(string name, string file)
        {
            var settings = ModSettings.Parse(file, SettingCatalogue.Of<MenusFeature>(), _ => { });
            return new SoundLibrary(cues, catalogue: SettingCatalogue.Of<MenusFeature>()).Rows()
                .Single(row => row.Spoken == name).Value(settings);
        }

        Assert.Equal("off, a field enemy near you noticed you", Value("Enemy noticed", "{}"));
        Assert.Equal("a field enemy near you noticed you",
            Value("Enemy noticed", """{ "sounds": { "enemyNoticed": { "on": true } } }"""));
        Assert.StartsWith("off, ", Value("New archetype", """{ "speech": { "newArchetype": false } }"""), StringComparison.Ordinal);
        Assert.StartsWith("silent while Sound cue volume is 0, ",
            Value("Enemy noticed", """{ "soundCues": false }"""), StringComparison.Ordinal);
        Assert.StartsWith("silent while Mark sound volume is 0, ",
            Value("Mark", """{ "sounds": { "mark": { "volume": 0 } } }"""), StringComparison.Ordinal);
        Assert.StartsWith("silent while Sonar volume is 0, ",
            Value("Enemy pulse", """{ "limits": { "cues": { "sonarVolume": 0 } } }"""), StringComparison.Ordinal);
    }

    [Fact]
    public void TheBattleHitRowsPlayTheRecordedFilesUnderSampledSoundsAndNotesWithout()
    {
        // #2067, #855: the battle plays sampled-ally-hit.wav and sampled-enemy-hit.wav in set 3 with sampled sounds on.
        var folder = Directory.CreateTempSubdirectory("sound-library-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "sampled-ally-hit.wav"), MonoWav(4410));
            File.WriteAllBytes(Path.Combine(folder, "sampled-enemy-hit.wav"), MonoWav(4410));
            var sampledOff = ModSettings.Parse(
                """{ "field": { "sampledSounds": false } }""",
                SettingCatalogue.From([SampledSoundSetting.SampledSounds]), _ => { });
            var on = new SoundLibrary(cues, () => SoundBank.Load(folder, _ => { }), settings: () => ModSettings.Defaults);
            var off = new SoundLibrary(cues, () => SoundBank.Load(folder, _ => { }), settings: () => sampledOff);

            on.Play(SoundLibraryEntries.ForCue(Cue.AllyHit));
            on.Play(SoundLibraryEntries.ForCue(Cue.EnemyHit));
            off.Play(SoundLibraryEntries.ForCue(Cue.AllyHit));

            Assert.Equal(["sampled-ally-hit.wav", "sampled-enemy-hit.wav", null], cues.Samples);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class FakeSource : INavSoundSource
    {
        public CueSample? Answer { get; set; }

        public List<string> Asked { get; } = [];

        public (CueSample? Sample, string? File) Resolve(string setOneFile)
        {
            Asked.Add(setOneFile);
            return (Answer, Answer?.Name);
        }
    }

    [Fact]
    public void WithSoundLibraryOffItsSectionIsOmitted()
    {
        libraryOn = false;
        var menu = MakeMenu();

        Press(menu, F2);
        Press(menu, PageUp);

        Assert.StartsWith("General.", said.Said[^1].Text, StringComparison.Ordinal);
        Assert.Empty(cues.PlayedCues);
        Assert.Empty(cues.HeldTones);
    }

    private sealed class RecordingCues : ICuePlayer
    {
        public List<Cue> PlayedCues { get; } = [];

        public List<(ToneChannel Channel, HeldTone Tone)> HeldTones { get; } = [];

        public List<ToneChannel> Silenced { get; } = [];

        public void Play(Cue cue) => PlayedCues.Add(cue);

        public void Play(Cue cue, double pan) => PlayedCues.Add(cue);

        public List<string?> Samples { get; } = [];

        public void Play(Cue cue, double pan, bool headShadow, CueSample? sample)
        {
            Samples.Add(sample?.Name);
            PlayedCues.Add(cue);
        }

        public void Preview(Cue cue, CueSample? sample) => Play(cue, 0, headShadow: false, sample);

        public void Hold(ToneChannel channel, HeldTone tone) => HeldTones.Add((channel, tone));

        public void Silence(ToneChannel channel) => Silenced.Add(channel);
    }

    // #2067: a preview plays at the volume the field plays the sound at, from the same constant.
    [Theory]
    [InlineData("Landmark chime", FieldToneVolumes.LandmarkChime)]
    [InlineData("Enemy pulse", EnemyPulse.NearVolume)]
    public void APreviewPlaysAtTheFieldsOwnVolume(string name, int volume) =>
        Assert.Equal(volume, SoundLibraryEntries.All.Single(entry => entry.Spoken == name).Volume);
}
