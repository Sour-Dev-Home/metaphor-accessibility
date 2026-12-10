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
        var mark = Assert.Single(SoundLibrary.Entries, entry => entry.Cue == Cue.Mark);

        Assert.DoesNotContain("F8", mark.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryCueInTheCatalogueIsListedAndPlayable()
    {
        var listedCues = SoundLibrary.Entries.Select(entry => entry.Cue).OfType<Cue>().ToList();

        Assert.Equal(Enum.GetValues<Cue>(), listedCues);
        Assert.Throws<ArgumentOutOfRangeException>(() => SoundLibrary.ForCue((Cue)999));

        var library = new SoundLibrary(cues);
        foreach (var entry in SoundLibrary.Entries)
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

            library.Play(SoundLibrary.ForCue(Cue.EnemyGaveUp));
            library.Play(SoundLibrary.ForCue(Cue.EnemyNoticed));
            library.Play(SoundLibrary.ForCue(Cue.EnemyHit));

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

        Assert.Equal(SoundLibrary.Entries.Select(entry => entry.Spoken), rows.Select(row => row.Spoken));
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
            $"Hear the sounds. Ally hit, someone in your party was hit, 1 of {SoundLibrary.Entries.Count}",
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
        var entry = SoundLibrary.Entries.Single(e => e.Channel == channel);

        new SoundLibrary(cues).Play(entry);

        var (_, tone) = Assert.Single(cues.HeldTones);
        Assert.False(tone.Loops);
        Assert.Equal(100, tone.Volume);
        Assert.NotNull(tone.Sample);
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

        public void Hold(ToneChannel channel, HeldTone tone) => HeldTones.Add((channel, tone));

        public void Silence(ToneChannel channel) => Silenced.Add(channel);
    }
}
