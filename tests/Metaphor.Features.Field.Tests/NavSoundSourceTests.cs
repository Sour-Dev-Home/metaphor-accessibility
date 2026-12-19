using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>What the settings menu's "Hear the sounds" rows play (#2067): for every sound set, the sampled setting, the
/// sound files switch, each wall sound and a missing file, the file a row gets is the one the field's own lookup plays,
/// and the sonar's tips name that file's sound.</summary>
[Trait("Category", "Unit")]
public sealed class NavSoundSourceTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From(
        Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>()).Concat(Enum.GetValues<SampledSoundSetting>().Cast<Enum>()),
        [WallNoise.Choice, SightZoneSounds.Choice]);

    private static ModSettings Settings(int set, bool sampled, bool files, string wall, string pulse = "pulse") => ModSettings.Parse(
        $$"""
        { "field": { "sampledSounds": {{(sampled ? "true" : "false")}}, "soundFiles": {{(files ? "true" : "false")}},
          "wallSound": "{{wall}}", "sightZoneSound": "{{pulse}}" },
          "limits": { "field": { "soundSet": {{set}} } } }
        """,
        Catalogue, _ => { });

    private static NavSamples Samples(ModSettings settings, SoundBank bank) => Samples(() => settings, bank);

    private static NavSamples Samples(Func<ModSettings> settings, SoundBank bank) => new(
        bank, () => settings().IsOn(SoundFeature.SoundFiles), () => NavSamples.SoundSet.From(settings()))
    {
        Sampled = () => SampledSounds.On(settings()),
    };

    public static TheoryData<int, bool, bool, string> Cases()
    {
        var data = new TheoryData<int, bool, bool, string>();
        foreach (var set in new[] { 1, 2, 3 })
        {
            foreach (var sampled in new[] { false, true })
            {
                foreach (var files in new[] { true, false })
                {
                    foreach (var wall in new[] { "tone", "noise", "pad" })
                    {
                        data.Add(set, sampled, files, wall);
                    }
                }
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryRowGetsTheSoundTheFieldPlays(int set, bool sampled, bool files, string wall)
    {
        var settings = Settings(set, sampled, files, wall);
        var samples = Samples(settings, NavSamplesTests.Shipped);
        var source = new NavSoundSource(samples, () => settings);

        foreach (var kind in Enum.GetValues<SonarKind>())
        {
            Assert.Same(samples.For(kind), source.Resolve(NavSamples.FileName(kind)).Sample);
        }
        foreach (var kind in Enum.GetValues<RoutePingKind>())
        {
            Assert.Same(samples.For(kind), source.Resolve(NavSamples.FileName(kind)).Sample);
        }
        foreach (var cue in new[] { Cue.EnemyNoticed, Cue.EnemyGaveUp, Cue.StrikeInReach, Cue.SquadBattleInReach })
        {
            var file = new[]
            {
                NavSamples.EnemyNoticedFileName, NavSamples.EnemyGaveUpFileName,
                NavSamples.StrikeInReachFileName, NavSamples.SquadBattleInReachFileName,
            }[Array.IndexOf([Cue.EnemyNoticed, Cue.EnemyGaveUp, Cue.StrikeInReach, Cue.SquadBattleInReach], cue)];
            Assert.Same(samples.For(cue), source.Resolve(file).Sample);
        }
        Assert.Same(samples.Landmark(), source.Resolve(NavSamples.LandmarkFileName).Sample);
        Assert.Same(samples.Bump(), source.Resolve(NavSamples.BumpFileName()).Sample);
        Assert.Same(
            samples.SightZone(SightZoneSounds.From(settings)), source.Resolve(NavSoundSource.EnemyPulseKey).Sample);
        foreach (var direction in Enum.GetValues<WallDirection>())
        {
            var expected = wall switch
            {
                "noise" => WallNoise.Loop(direction),
                "pad" => samples.Pad(direction) ?? WallNoise.Loop(direction),
                _ => samples.For(direction),
            };
            Assert.Same(expected, source.Resolve(NavSamples.FileName(direction)).Sample);
        }
    }

    [Fact]
    public void TheDefaultSettingsPlayTheSetThreeFilesAndTheNoiseForWalls()
    {
        var settings = ModSettings.Defaults;
        var source = new NavSoundSource(Samples(settings, NavSamplesTests.Shipped), () => settings);

        // Set 1's "sonar-people.wav" is what the rows used to play; the field plays the recorded file by default.
        Assert.Equal("sampled-sonar-people.wav", source.Resolve("sonar-people.wav").File);
        Assert.Equal("sonar-objects-c.wav", source.Resolve("sonar-objects.wav").File);
        Assert.Equal("sonar-pickups-c.wav", source.Resolve("sonar-pickups.wav").File);
        Assert.Equal(NavSamples.EnemyNoticedFileName, source.Resolve("enemy-noticed.wav").File);
        Assert.Same(WallNoise.Loop(WallDirection.Ahead), source.Resolve("wall-ahead.wav").Sample);
        Assert.EndsWith("bump.wav", source.Resolve("bump.wav").File, StringComparison.Ordinal);
    }

    [Fact]
    public void SampledSetThreePlaysTheRecordedFilesAndFallsBackPerFile()
    {
        var settings = Settings(3, sampled: true, files: true, "tone");
        var source = new NavSoundSource(Samples(settings, NavSamplesTests.Shipped), () => settings);

        Assert.Equal("sampled-sonar-people.wav", source.Resolve("sonar-people.wav").File);
        Assert.Equal("sampled-sonar-exits.wav", source.Resolve("sonar-exits.wav").File);
        Assert.Equal("sampled-bump.wav", source.Resolve("bump.wav").File);
        // No recorded object or pickup sound: set 3's own generated ones.
        Assert.Equal("sonar-objects-c.wav", source.Resolve("sonar-objects.wav").File);
        Assert.Equal("sonar-pickups-c.wav", source.Resolve("sonar-pickups.wav").File);
    }

    [Fact]
    public void AMissingFileFallsBackThroughTheSetsAndThenToTheTone()
    {
        var folder = Directory.CreateTempSubdirectory("nav-sound-source-").FullName;
        try
        {
            // Only set 1's people file is in the folder; sampled set 3 asks for sampled, then -c, then set 1's.
            File.Copy(Path.Combine(RepositoryRoot(), "data", "sounds", "sonar-people.wav"), Path.Combine(folder, "sonar-people.wav"));
            var settings = Settings(3, sampled: true, files: true, "tone");
            var source = new NavSoundSource(Samples(settings, SoundBank.Load(folder, _ => { })), () => settings);

            Assert.Equal("sonar-people.wav", source.Resolve("sonar-people.wav").File);
            Assert.Null(source.Resolve("sonar-exits.wav").Sample);
            Assert.Null(source.Resolve("sonar-exits.wav").File);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ASettingChangedAfterTheSourceIsMadeIsHeardAtOnce()
    {
        var settings = Settings(1, sampled: false, files: true, "tone");
        var samples = Samples(() => settings, NavSamplesTests.Shipped);
        var source = new NavSoundSource(samples, () => settings);
        Assert.Equal("sonar-people.wav", source.Resolve("sonar-people.wav").File);

        // The field reads the settings through Func values (F2 saves a change into the live settings).
        settings = Settings(2, sampled: false, files: false, "noise");
        Assert.Null(source.Resolve("sonar-people.wav").File);
        settings = Settings(2, sampled: false, files: true, "noise");
        Assert.Equal("sonar-people-b.wav", source.Resolve("sonar-people.wav").File);
        Assert.Same(WallNoise.Loop(WallDirection.Left), source.Resolve("wall-left.wav").Sample);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    public void EachSonarTipNamesTheSoundOfTheFileTheRowPlays(int set, bool sampled)
    {
        var settings = Settings(set, sampled, files: true, "noise");
        var samples = Samples(settings, NavSamplesTests.Shipped);
        var source = new NavSoundSource(samples, () => settings);

        foreach (var kind in Enum.GetValues<SonarKind>())
        {
            var file = source.Resolve(NavSamples.FileName(kind)).File;
            var name = NavSoundFiles.SoundName(file!);
            Assert.NotNull(name);
            Assert.StartsWith(
                kind == SonarKind.People ? $"That {name} shows where people are" : $"That {name} is ",
                SonarTips.Text(kind, settings, samples.Has));
        }
    }

    [Fact]
    public void EveryNamedSonarFileIsInTheShippedFolder()
    {
        foreach (var kind in Enum.GetValues<SonarKind>())
        {
            foreach (var set in new[] { 1, 2, 3 })
            {
                Assert.NotNull(NavSoundFiles.SoundName(NavSamples.FileName(kind, set)));
                Assert.NotNull(NavSamplesTests.Shipped.Find(NavSamples.FileName(kind, set)));
            }
        }
        Assert.NotNull(NavSamplesTests.Shipped.Find(SampledSounds.FileName(NavSamples.FileName(SonarKind.People))));
        Assert.NotNull(NavSamplesTests.Shipped.Find(SampledSounds.FileName(NavSamples.FileName(SonarKind.Exits))));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Metaphor.slnx")))
        {
            directory = directory.Parent;
        }
        return directory?.FullName ?? throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }
}
