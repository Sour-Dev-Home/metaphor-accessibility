using System.Text.RegularExpressions;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Cues;

/// <summary>Sound set 3's sampled sounds (ADR 0033, #636): on only in set 3 with the testing switch on, the battle hits
/// find their recorded files, and every shipped sample is short, loadable and has its licence, source note and credit.
/// </summary>
[Trait("Category", "Unit")]
public sealed partial class SampledSoundsTests
{
    internal static readonly string Sounds = Path.Combine(RepositoryRoot(), "data", "sounds");
    private static readonly string Licences = Path.Combine(RepositoryRoot(), "src", "Metaphor.Core", "licenses",
        "sampled-sounds");

    [Theory]
    [InlineData(3, true, true)]
    [InlineData(3, false, false)]
    [InlineData(1, true, false)]
    [InlineData(2, true, false)]
    public void TheySoundOnlyInSetThreeWithTheSwitchOn(int set, bool on, bool expected)
    {
        var settings = ModSettings.Parse(
            $$"""{ "field": { "sampledSounds": {{(on ? "true" : "false")}} }, "limits": { "field": { "soundSet": {{set}} } } }""",
            SettingCatalogue.Of<SampledSoundSetting>(), _ => { });

        Assert.Equal(expected, SampledSounds.On(settings));
    }

    // Passed by ear in run 3, 2026-12-05 (#1704), so set 3's sampled sounds ship on (#1165); saved values still win.
    [Fact]
    public void TheyAreOnByDefault()
    {
        Assert.False(SettingKey.Of(SampledSoundSetting.SampledSounds).Testing);
        Assert.True(SampledSounds.On(ModSettings.Defaults));
    }

    [Fact]
    public void TheBattleHitsFindTheirRecordedFilesAndOtherCuesKeepTheirNotes()
    {
        var bank = SoundBank.Load(Sounds, problem => throw new InvalidOperationException(problem),
            SampledSounds.BattleFiles);

        Assert.Equal("sampled-ally-hit.wav", SampledSounds.For(Cue.AllyHit, bank, on: true)?.Name);
        Assert.Equal("sampled-enemy-hit.wav", SampledSounds.For(Cue.EnemyHit, bank, on: true)?.Name);
        Assert.Null(SampledSounds.For(Cue.AllyHit, bank, on: false));
        Assert.Null(SampledSounds.For(Cue.Mark, bank, on: true));
        Assert.Equal(2, bank.Count);
    }

    [Fact]
    public void EverySampleIsShortAndLoads()
    {
        var files = SampleFiles();

        Assert.NotEmpty(files);
        Assert.All(files, path =>
        {
            var sample = CueSample.Parse(Path.GetFileName(path), File.ReadAllBytes(path), out var problem);
            Assert.True(sample is not null, $"{path}: {problem}");
            // At most the generated sonar sounds' 500 ms (the person sample rings for 450, #636 by ear).
            Assert.InRange(sample!.Milliseconds, 1, 500);
        });
    }

    [Fact]
    public void EverySampleHasItsLicenceSourceNoteAndCredit()
    {
        // ADR 0033: a sample enters only with its licence file and a note naming its source, author, version and date.
        var credits = File.ReadAllText(Path.Combine(RepositoryRoot(), "CREDITS.md"));
        var folders = Directory.GetDirectories(Licences);

        Assert.All(SampleFiles().Select(Path.GetFileName), name =>
        {
            var folder = folders.SingleOrDefault(f =>
                File.Exists(Path.Combine(f, "SOURCE.md")) &&
                File.ReadAllText(Path.Combine(f, "SOURCE.md")).Contains($"`{name}`", StringComparison.Ordinal));
            Assert.True(folder is not null, $"{name} is named in no licenses/sampled-sounds/*/SOURCE.md");
            var note = File.ReadAllText(Path.Combine(folder!, "SOURCE.md"));
            Assert.Matches(Url(), note);
            Assert.Matches(Fetched(), note);
            Assert.Contains("**Author:**", note, StringComparison.Ordinal);
            Assert.NotEmpty(Directory.GetFiles(folder!, "*License*"));
            Assert.Contains($"licenses/sampled-sounds/{Path.GetFileName(folder)}/", credits, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void EverySampleStandsInForAGeneratedFileOrAHitCue()
    {
        // A sample's name is "sampled-" and the file it replaces, so set 3 falls back to that file without it.
        var hits = SampledSounds.BattleFiles;

        Assert.All(SampleFiles().Select(Path.GetFileName), name => Assert.True(
            hits.Contains(name!) || File.Exists(Path.Combine(Sounds, name![SampledSounds.Prefix.Length..])),
            $"{name} stands in for no generated file"));
    }

    private static string[] SampleFiles() => Directory.GetFiles(Sounds, SampledSounds.Prefix + "*.wav");

    [GeneratedRegex(@"`https://[^`]+`")]
    private static partial Regex Url();

    [GeneratedRegex(@"fetched \d{4}-\d{2}-\d{2}")]
    private static partial Regex Fetched();

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }
}
