using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>The generated navigation sounds (#841, #928, #929): every committed file across sets A and B loads, each
/// kind finds its active set's file, reload swaps the bank live, and missing or disabled files return null so features
/// fall back to their tones.</summary>
[Trait("Category", "Unit")]
public sealed class NavSamplesTests
{
    /// <summary>The bank of the repository's <c>data/sounds/</c>, read as the mod reads its folder.</summary>
    internal static SoundBank Shipped { get; } = SoundBank.Load(
        Path.Combine(RepositoryRoot(), "data", "sounds"), problem => throw new InvalidOperationException(problem));

    [Fact]
    public void EveryKindFindsItsOwnCommittedFileAcrossBothSoundSets()
    {
        var activeSet = 1;
        var samples = new NavSamples(Shipped, () => true, () => activeSet);
        var setA = AllForCurrentSet(samples);
        activeSet = 2;
        var setB = AllForCurrentSet(samples);

        Assert.All(setA, Assert.NotNull);
        Assert.All(setB, Assert.NotNull);
        Assert.Equal("A", new NavSamples(Shipped, () => true, () => 1).ActiveSetName);
        Assert.Equal("B", samples.ActiveSetName);
        Assert.Equal(setA.Count, setA.Distinct().Count());
        Assert.Equal(setB.Count, setB.Distinct().Count());
        Assert.Empty(setA.Intersect(setB));
        Assert.Equal(Sonar.LoopMilliseconds, samples.For(SonarKind.People)!.Milliseconds);
        Assert.Equal(2000, samples.For(WallDirection.Left)!.Milliseconds);
        Assert.Equal(BlockedBump.ThudMilliseconds, samples.Bump()!.Milliseconds);
        Assert.Equal(RoutePings.Steps(RoutePingKind.Straight).Sum(step => step.Milliseconds),
            samples.For(RoutePingKind.Straight)!.Milliseconds);
    }

    [Fact]
    public void TheEnemyCuesHaveADesignedSoundAndNotInSetTwo()
    {
        // #1085, #186, #649: set 1 is the designed set; set 2 is today's, where the cues play their notes.
        var activeSet = 1;
        var on = true;
        var samples = new NavSamples(Shipped, () => on, () => activeSet);

        Assert.Equal(NavSamples.EnemyGaveUpFileName, samples.For(Cue.EnemyGaveUp)?.Name);
        Assert.Equal(NavSamples.EnemyNoticedFileName, samples.For(Cue.EnemyNoticed)?.Name);
        Assert.Equal(NavSamples.StrikeInReachFileName, samples.For(Cue.StrikeInReach)?.Name);
        Assert.Null(samples.For(Cue.EnemyHit));
        activeSet = 2;
        Assert.Null(samples.For(Cue.EnemyNoticed));
        Assert.Null(samples.For(Cue.EnemyGaveUp));
        Assert.Null(samples.For(Cue.StrikeInReach));
        activeSet = 1;
        on = false;
        Assert.Null(samples.For(Cue.EnemyGaveUp));
        Assert.Null(samples.For(Cue.StrikeInReach));
    }

    [Fact]
    public void SetThreePlaysACuesOwnFileWhenItHasOneAndSetOnesOtherwise()
    {
        // #649, proposed ADR 0033: a sampled set-3 cue drops in as "<name>-c.wav"; until then set 3 plays set 1's.
        var folder = Directory.CreateTempSubdirectory("nav-samples-set3-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(folder, NavSamples.EnemyNoticedFileName), SineWav());
            File.WriteAllBytes(Path.Combine(folder, "enemy-noticed-c.wav"), SineWav());
            File.WriteAllBytes(Path.Combine(folder, NavSamples.EnemyGaveUpFileName), SineWav());
            var samples = new NavSamples(SoundBank.Load(folder, _ => { }), () => true, () => 3);

            Assert.Equal("enemy-noticed-c.wav", samples.For(Cue.EnemyNoticed)?.Name);
            Assert.Equal(NavSamples.EnemyGaveUpFileName, samples.For(Cue.EnemyGaveUp)?.Name);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void SetThreeWithSampledSoundsPlaysTheRecordedFilesAndTheGeneratedOnesForTheRest()
    {
        // #636, ADR 0033: the shipped samples come first in set 3; sets 1 and 2, and every sound without one, are generated.
        var activeSet = 3;
        var sampled = true;
        var samples = new NavSamples(Shipped, () => true, () => activeSet) { Sampled = () => sampled };

        Assert.Equal("sampled-sonar-people.wav", samples.For(SonarKind.People)?.Name);
        Assert.Equal(NavSamples.FileName(SonarKind.Objects, 3), samples.For(SonarKind.Objects)?.Name);
        Assert.Equal("sampled-sonar-exits.wav", samples.For(SonarKind.Exits)?.Name);
        Assert.Equal("sampled-bump.wav", samples.Bump()?.Name);
        Assert.Equal(NavSamples.FileName(SonarKind.Pickups, 3), samples.For(SonarKind.Pickups)?.Name);
        Assert.Equal(NavSamples.FileName(WallDirection.Ahead), samples.For(WallDirection.Ahead)?.Name);
        Assert.Equal(NavSamples.EnemyNoticedFileName, samples.For(Cue.EnemyNoticed)?.Name);
        sampled = false;
        Assert.Equal(NavSamples.FileName(SonarKind.People, 3), samples.For(SonarKind.People)?.Name);
        Assert.Equal(NavSamples.BumpFileName(), samples.Bump()?.Name);
        sampled = true;
        activeSet = 1;
        Assert.Equal(NavSamples.FileName(SonarKind.People), samples.For(SonarKind.People)?.Name);
        activeSet = 2;
        Assert.Equal(NavSamples.BumpFileName(2), samples.Bump()?.Name);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TheObjectSoundIsNotThePickupSoundInAnySet(int set)
    {
        // #1713: by ear 2026-12-05 (run 3, set 3 with sampled sounds) an object's sound was heard as the item sound.
        // In every set, with sampled sounds on, objects play their own file and sit lower: their crossings of zero, a
        // rough pitch, at most three quarters of the pickups' (a fourth or more below).
        var samples = new NavSamples(Shipped, () => true, () => set) { Sampled = () => true };
        var objects = samples.For(SonarKind.Objects)!;
        var pickups = samples.For(SonarKind.Pickups)!;

        Assert.NotEqual(objects.Name, pickups.Name);
        Assert.False(objects.Samples.SequenceEqual(pickups.Samples));
        Assert.True(CrossingRate(objects) <= 0.75 * CrossingRate(pickups),
            $"set {set}: {objects.Name} {CrossingRate(objects):0} Hz, {pickups.Name} {CrossingRate(pickups):0} Hz");
    }

    // Zero crossings a second, halved, from the first to the last sample above a tenth of the peak: a rough fundamental.
    private static double CrossingRate(CueSample sample)
    {
        var values = sample.Samples.ToArray();
        var floor = values.Max(Math.Abs) * 0.1;
        var first = Array.FindIndex(values, v => Math.Abs(v) > floor);
        var last = Array.FindLastIndex(values, v => Math.Abs(v) > floor);
        var crossings = Enumerable.Range(first, last - first).Count(i => values[i] < 0 != values[i + 1] < 0);
        return crossings / 2.0 / ((last - first) / (double)CueWave.SampleRate);
    }

    [Fact]
    public void ReloadSwapsTheBankInPlaceAndBumpWorksWithSoundFilesOff()
    {
        var samples = new NavSamples(SoundBank.Empty, () => false, () => 2);
        Assert.Null(samples.Bump());

        var count = samples.Reload(() => Shipped);

        Assert.True(count > 10);
        Assert.Null(samples.For(SonarKind.People));
        Assert.NotNull(samples.Bump());
    }

    [Fact]
    public void OffOrMissingGivesNoSound()
    {
        var on = false;
        var samples = new NavSamples(Shipped, () => on);
        Assert.Null(samples.For(SonarKind.Exits));
        on = true;
        Assert.NotNull(samples.For(SonarKind.Exits));
        Assert.Null(new NavSamples(SoundBank.Empty, () => true).For(SonarKind.Exits));
        Assert.Null(NavSamples.None.For(WallDirection.Ahead));
    }

    [Fact]
    public void AWallFileFoldsBackToItsCentredLoopPreservingItsGeneratedGain()
    {
        // Left wall was written panned left at WallGain (< 1), so folding recovers its mono loop below full scale
        // without peak-normalising it up to 1.
        var left = new NavSamples(Shipped, () => true).For(WallDirection.Left)!;
        var peak = left.Samples.ToArray().Max(Math.Abs);
        Assert.InRange(peak, 0.25f, 0.60f);

        // Reloading from a temporary bank replaces the sample reference live.
        var custom = Path.Combine(Path.GetTempPath(), "metaphor-reload-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(custom);
        try
        {
            File.WriteAllBytes(Path.Combine(custom, "sonar-people.wav"), SineWav());
            var reloaded = new NavSamples(SoundBank.Empty, () => true);
            Assert.Equal(1, reloaded.Reload(() => SoundBank.Load(custom, _ => { })));
            Assert.NotNull(reloaded.For(SonarKind.People));
        }
        finally
        {
            Directory.Delete(custom, recursive: true);
        }
    }

    private static List<CueSample?> AllForCurrentSet(NavSamples samples)
    {
        var found = new List<CueSample?>();
        found.AddRange(Enum.GetValues<SonarKind>().Select(samples.For));
        found.AddRange(Enum.GetValues<WallDirection>().Select(samples.For));
        found.AddRange(Enum.GetValues<RoutePingKind>().Select(samples.For));
        found.Add(samples.Bump());
        return found;
    }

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

    /// <summary>A short mono 16-bit 44.1 kHz sine WAV (RIFF/WAVE PCM header, 44-byte layout).</summary>
    private static byte[] SineWav()
    {
        const int rate = 44100;
        const int count = 4410;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + (count * 2));
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(count * 2);
        for (var i = 0; i < count; i++)
        {
            writer.Write((short)(8000 * Math.Sin(2 * Math.PI * 441 * i / rate)));
        }
        writer.Flush();
        return stream.ToArray();
    }
}
