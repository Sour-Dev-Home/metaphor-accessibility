using System.Buffers.Binary;
using Metaphor.Core.Cues;
using Metaphor.NavSounds;

namespace Metaphor.Features.Field.Tests;

/// <summary>The generated navigation sounds (#839, #928, #929): the committed files in <c>data/sounds/</c> are exactly
/// what the generator writes across sets A and B, each sound keeps its explicit per-sound gain, and the generator gives
/// the same bytes every time.</summary>
[Trait("Category", "Unit")]
public sealed class NavSoundFilesTests
{
    [Fact]
    public void TheCommittedFilesAreWhatTheGeneratorWrites()
    {
        var folder = Path.Combine(RepositoryRoot(), NavSoundSet.RelativeFolder);
        var sounds = NavSoundSet.Render();

        Assert.Equal(
            sounds.Select(sound => sound.Name),
            Directory.GetFiles(folder, "*.wav").Select(Path.GetFileName)
                // The sampled sounds (#636, ADR 0033) are recorded, not generated; SampledSoundsTests checks them.
                .Where(name => !name!.StartsWith(SampledSounds.Prefix, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal));
        Assert.All(sounds, sound => Assert.True(
            File.ReadAllBytes(Path.Combine(folder, sound.Name)).AsSpan().SequenceEqual(sound.Wav),
            $"{sound.Name} is stale: {NavSoundSet.Regenerate}"));
    }

    [Fact]
    public void TheSideAndBehindWallTonesAndTheBumpAreRaisedFiveDecibelsAndAheadStays()
    {
        // #1200: by ear the left, right and behind tones were quiet and the bump a little soft. Peaks before: behind
        // 0.235, ahead 0.234, bump 0.454 (A-weighted RMS: sides -29.6 dB, behind -33.5, ahead -27.1, people -23.3).
        var sounds = NavSoundSet.Render().ToDictionary(sound => sound.Name, sound => sound.Wav);

        Assert.InRange(Peak(sounds["wall-behind.wav"]), 0.40, 0.44);
        Assert.InRange(Peak(sounds["wall-left.wav"]), 0.56, 0.62);
        Assert.InRange(Peak(sounds["wall-right.wav"]), 0.56, 0.62);
        Assert.InRange(Peak(sounds["wall-ahead.wav"]), 0.22, 0.25);
        Assert.InRange(Peak(sounds["bump.wav"]), 0.55, 0.62);
        Assert.Equal(100, BlockedBump.ThudVolume);
    }

    private static double Peak(byte[] wav)
    {
        var peak = 0;
        for (var at = 44; at + 1 < wav.Length; at += 2)
        {
            peak = Math.Max(peak, Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(at))));
        }
        return peak / 32768.0;
    }

    [Fact]
    public void TheSameParametersGiveTheSameBytes()
    {
        var first = NavSoundSet.Render();
        var second = NavSoundSet.Render();

        Assert.Equal(first.Select(sound => sound.Name), second.Select(sound => sound.Name));
        Assert.All(first.Zip(second), pair => Assert.Equal(pair.First.Wav, pair.Second.Wav));
    }

    [Fact]
    public void EveryKindAndBothSetsHaveFilesIncludingTheBumpThud()
    {
        var names = NavSoundSet.Render().Select(sound => sound.Name).ToHashSet(StringComparer.Ordinal);

        foreach (var set in new[] { 1, 2 })
        {
            Assert.All(Enum.GetValues<SonarKind>(), kind => Assert.Contains(NavSamples.FileName(kind, set), names));
            Assert.All(Enum.GetValues<WallDirection>(), direction => Assert.Contains(NavSamples.FileName(direction, set), names));
            Assert.All(Enum.GetValues<RoutePingKind>(), kind => Assert.Contains(NavSamples.FileName(kind, set), names));
            Assert.Contains(NavSamples.BumpFileName(set), names);
        }
        Assert.Contains("sight-zone.wav", names);
    }

    [Fact]
    public void EachFileIsSixteenBitStereoAtTheCuePlayersRate()
    {
        Assert.All(NavSoundSet.Render(), sound =>
        {
            var wav = sound.Wav.AsSpan();
            Assert.True(wav[..4].SequenceEqual("RIFF"u8) && wav[8..16].SequenceEqual("WAVEfmt "u8), sound.Name);
            Assert.Equal(2, BinaryPrimitives.ReadInt16LittleEndian(wav[22..]));
            Assert.Equal(Synth.SampleRate, BinaryPrimitives.ReadInt32LittleEndian(wav[24..]));
            Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(wav[34..]));
            Assert.Equal(wav.Length - 44, BinaryPrimitives.ReadInt32LittleEndian(wav[40..]));
        });
    }

    [Fact]
    public void SetTwosSonarLoopsLastALoopAndBumpMatchesThudDuration()
    {
        var rendered = NavSoundSet.Render().ToDictionary(sound => sound.Name, sound => sound.Wav);

        Assert.Equal(Sonar.LoopMilliseconds * Synth.SampleRate / 1000 * 4, rendered["sonar-people-b.wav"].Length - 44);
        Assert.Equal(BlockedBump.ThudMilliseconds * Synth.SampleRate / 1000 * 4, rendered["bump.wav"].Length - 44);
    }

    [Fact]
    public void AWallFileIsPannedToItsSideAndRoutePingsHaveHigherGainThanWallPads()
    {
        var rendered = NavSoundSet.Render().ToDictionary(sound => sound.Name, sound => sound.Wav);
        var left = rendered["wall-left.wav"];
        var leftChannel = Left(left);
        var rightChannel = Right(left);

        Assert.True(leftChannel.Max(s => Math.Abs((int)s)) > 4000);
        Assert.All(rightChannel, s => Assert.Equal(0, s));

        // Explicit per-sound gain (#928): route pings peak higher than warm ambient wall pads.
        var routePeak = Left(rendered["route-straight.wav"]).Max(s => Math.Abs((int)s));
        var wallPeak = Left(rendered["wall-ahead.wav"]).Max(s => Math.Abs((int)s));
        Assert.True(routePeak > wallPeak);
    }

    [Fact]
    public void SonarAndWallLoopsWrapWithoutAClickAndBumpStartsAndEndsSilent()
    {
        var sounds = NavSoundSet.Render().ToDictionary(sound => sound.Name, sound => Left(sound.Wav));

        foreach (var loopName in new[] { "sonar-people-b.wav", "sonar-objects-b.wav", "sonar-exits-b.wav", "wall-ahead.wav",
            "wall-pad-ahead.wav", "wall-pad-behind.wav", "wall-pad-left.wav", "wall-pad-right.wav" })
        {
            var loop = sounds[loopName];
            Assert.True(Math.Abs(loop[0] - loop[^1]) < 2500, $"{loopName} loop seam jumped by {loop[0] - loop[^1]}");
        }
        var bump = sounds["bump.wav"];
        Assert.Equal(0, bump[0]);
        Assert.Equal(0, bump[^1]);
        Assert.True(bump.Max(s => Math.Abs((int)s)) > 8000);
        Assert.All(sounds.Values, samples => Assert.DoesNotContain(samples, s => Math.Abs((int)s) >= short.MaxValue));
    }

    [Theory]
    [InlineData("sonar-people.wav", Recipes.SonarMilliseconds)]
    [InlineData("sonar-objects.wav", Recipes.SonarMilliseconds)]
    [InlineData("sonar-exits.wav", Recipes.SonarMilliseconds)]
    [InlineData("enemy-noticed.wav", Recipes.EnemyNoticedMilliseconds)]
    [InlineData("enemy-gave-up.wav", Recipes.EnemyGaveUpMilliseconds)]
    [InlineData("strike-in-reach.wav", Recipes.StrikeInReachMilliseconds)]
    public void EachRecipeLastsItsLengthStartsAndEndsSilentAndPeaksAtItsPeakUnclipped(string name, int milliseconds)
    {
        // #1085: a sonar sound lasts field.sonarLength's 500 ms default; nothing reaches full scale.
        var recipe = Recipes.All.Single(r => r.Name == name);
        var samples = recipe.Render();

        Assert.Equal(milliseconds * Synth.SampleRate / 1000, samples.Length);
        Assert.Equal(0, samples[0]);
        Assert.Equal(0, samples[^1]);
        Assert.Equal(recipe.Peak, samples.Max(Math.Abs), 9);
        Assert.InRange(recipe.Peak, 0.1, 0.8);
        // A sonar sound's soft attack and release: its first and last 5 ms stay well under the peak.
        var edge = 5 * Synth.SampleRate / 1000;
        if (name.StartsWith("sonar-", StringComparison.Ordinal))
        {
            Assert.All(samples[..edge].Concat(samples[^edge..]), s => Assert.True(Math.Abs(s) < recipe.Peak / 2));
        }
    }

    [Fact]
    public void SetOneIsTheDesignedSonarAndSetTwoTheSteadyLoopsItReplaced()
    {
        var rendered = NavSoundSet.Render().ToDictionary(sound => sound.Name, sound => sound.Wav);

        Assert.Equal(
            ["sonar-people.wav", "sonar-objects.wav", "sonar-exits.wav", "sonar-pickups.wav", "sonar-enemies.wav",
                "enemy-noticed.wav", "enemy-gave-up.wav", "strike-in-reach.wav", "squad-battle-in-reach.wav"],
            Recipes.All.Select(recipe => recipe.Name));
        Assert.Equal(NavSamples.SquadBattleInReachFileName, Recipes.SquadBattleInReach.Name);
        Assert.Equal(NavSamples.EnemyNoticedFileName, Recipes.EnemyNoticed.Name);
        Assert.Equal(NavSamples.EnemyGaveUpFileName, Recipes.EnemyGaveUp.Name);
        Assert.Equal(NavSamples.StrikeInReachFileName, Recipes.StrikeInReach.Name);
        foreach (var kind in Enum.GetValues<SonarKind>())
        {
            var recipe = Recipes.All.Single(r => r.Name == NavSamples.FileName(kind, 1));
            Assert.Equal(Synth.Wav(recipe.Render(), 0), rendered[NavSamples.FileName(kind, 1)]);
            Assert.Equal(Sonar.LoopMilliseconds * Synth.SampleRate / 1000 * 4, rendered[NavSamples.FileName(kind, 2)].Length - 44);
        }
        // Set 2 plays the give-up and strike-in-reach cues' notes, so they have no file there.
        Assert.DoesNotContain("enemy-gave-up-b.wav", rendered.Keys);
        Assert.DoesNotContain("enemy-noticed-b.wav", rendered.Keys);
        Assert.DoesNotContain("strike-in-reach-b.wav", rendered.Keys);
        Assert.DoesNotContain("squad-battle-in-reach-b.wav", rendered.Keys);
    }

    [Fact]
    public void TheSquadBattleCueIsLevelMatchedToTheGaveUpCueAndUnlikeTheStrikeBell()
    {
        // #1583: as loud as the other one-shot enemy cues, within 1.5 dB RMS, but lower than the strike bell throughout.
        static double Rms(double[] samples) => Math.Sqrt(samples.Sum(s => s * s) / samples.Length);
        var squad = Recipes.SquadBattleInReach.Render();
        var gap = 20 * Math.Log10(Rms(squad) / Rms(Recipes.EnemyGaveUp.Render()));
        static int Crossings(double[] samples) => Enumerable.Range(0, samples.Length - 1)
            .Count(i => samples[i] < 0 != samples[i + 1] < 0) * 1000 / samples.Length;

        // By ear 2026-12-05 (run 2, #636) the gave-up was made 3 dB quieter, so the others sit 3 dB above it.
        Assert.InRange(gap, 1.5, 4.5);
        Assert.True(Crossings(squad) * 2 < Crossings(Recipes.StrikeInReach.Render()), "the squad call sits far below the bell");
    }

    [Fact]
    public void ThePickupAndEnemyVoicesAreTheirOwnAndKeepTheMixUnderFullScale()
    {
        // #1584, #1583: sets 1 and 3 share the enemy voice; set 3's pickups have their own drop (#1704). Each peak is
        // at most a third, as the other sonar voices.
        Assert.Equal(Recipes.SonarEnemies.Render(), SetThreeRecipes.Enemies.Render());
        Assert.All(
            [Recipes.SonarPickups, SetThreeRecipes.Pickups, Recipes.SonarEnemies],
            recipe => Assert.InRange(recipe.Peak, 0.1, 0.34));
        var rendered = NavSoundSet.Render().ToDictionary(sound => sound.Name, sound => sound.Wav);
        foreach (var set in new[] { 1, 2, 3 })
        {
            var pickups = rendered[NavSamples.FileName(SonarKind.Pickups, set)];
            Assert.All(
                new[] { SonarKind.People, SonarKind.Objects, SonarKind.Exits, SonarKind.Enemies },
                kind => Assert.NotEqual(pickups, rendered[NavSamples.FileName(kind, set)]));
        }
    }

    [Fact]
    public void TheStrikeInReachCueIsLevelMatchedToTheGaveUpCue()
    {
        // #186: the two designed one-shot enemy cues sound equally loud, within 1.5 dB of each other's RMS.
        static double Rms(double[] samples) => Math.Sqrt(samples.Sum(s => s * s) / samples.Length);
        var gap = 20 * Math.Log10(Rms(Recipes.StrikeInReach.Render()) / Rms(Recipes.EnemyGaveUp.Render()));

        // The gave-up was made 3 dB quieter by ear 2026-12-05 (run 2, #636), so the strike sits 3 dB above it.
        Assert.InRange(gap, 1.5, 4.5);
    }

    [Fact]
    public void TheStrikeInReachCueRisesThroughItsNotes()
    {
        // Zero crossings per 30 ms: each later strike is higher, so the end crosses more often than the start.
        var samples = Recipes.StrikeInReach.Render();
        int Crossings(int fromMs) => Enumerable.Range(fromMs * 441 / 10, 30 * 441 / 10)
            .Count(i => samples[i] < 0 != samples[i + 1] < 0);

        Assert.True(Crossings(10) < Crossings(100), $"{Crossings(10)} at the start, {Crossings(100)} at the top");
    }

    [Fact]
    public void TheEnemyVoiceIsAFlutteringHissAboveTheMusicsBusyRangeAsLoudAsThePickups()
    {
        // #1159: the music is busiest from 100 Hz to 1 kHz and quietest from 2.5 to 4 kHz (maintainer-run analysis,
        // 2026-12-05), so the throb left A2 for a noise band there, with no pitch to clash with any key.
        var enemies = Recipes.SonarEnemies.Render();
        var rate = (double)Synth.SampleRate;
        double Band(double from, double to) => Enumerable.Range(0, 16).Select(k => from + ((to - from) * k / 15))
            .Average(hertz => Power(enemies, rate, hertz));

        var inBand = Band(2600, 3800);
        Assert.True(inBand > 30 * Band(100, 1000), "the throb has energy in the music's busy range");
        Assert.True(inBand > 10 * Band(6000, 10000), "the throb has bright air above its band");
        // Its 5 Hz flutter stays: the flutter's crest (0.4 s) is well over its troughs (0.3, 0.5 s).
        double Window(double seconds) =>
            Rms(enemies.Skip((int)((seconds - 0.01) * rate)).Take((int)(0.02 * rate)).ToArray());
        Assert.True(Window(0.4) > 1.8 * Math.Max(Window(0.3), Window(0.5)), "the throb lost its flutter");
        // Loudness near the pickups', the other voice this high. At the sonar's peak cap of a third, noise's higher
        // crest costs it about 3 dB of RMS against struck notes, which a band several critical bands wide (about
        // 1.6 kHz against the ear's few hundred hertz here) makes up in loudness; so 3.5 dB under to 1 dB over.
        Assert.InRange(Recipes.SonarEnemies.Peak, 0.32, 0.34);
        var gap = 20 * Math.Log10(Rms(enemies) / Rms(Recipes.SonarPickups.Render()));
        Assert.InRange(gap, -3.5, 1);

        static double Rms(double[] samples) => Math.Sqrt(samples.Sum(s => s * s) / samples.Length);
    }

    // Signal power at one frequency (a single-bin Goertzel-style sum).
    private static double Power(double[] samples, double rate, double hertz)
    {
        double re = 0, im = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            var angle = 2 * Math.PI * hertz * i / rate;
            re += samples[i] * Math.Cos(angle);
            im += samples[i] * Math.Sin(angle);
        }
        return ((re * re) + (im * im)) / samples.Length;
    }

    [Fact]
    public void ThreeSonarVoicesAtOnceStayBelowFullScale()
    {
        // #1085: the mixer sums the sonar's voices; even the loudest set the limits allow (sonarVoices' maximum, at
        // most sonarPerKind's maximum of a kind) struck together at full volume can't clip.
        var voices = new[] { Recipes.SonarPeople, Recipes.SonarObjects, Recipes.SonarExits }.Select(r => r.Render()).ToList();
        var loudest = voices.Select(v => v.Max(Math.Abs))
            .SelectMany(peak => Enumerable.Repeat(peak, SonarLimits.PerKindSlider.Max))
            .OrderDescending().Take(SonarLimits.VoicesSlider.Max).Sum();

        Assert.True(loudest < 1, $"the loudest sonar voices sum to {loudest}");
        Assert.All(Enumerable.Range(0, voices[0].Length), i => Assert.True(Math.Abs(voices.Sum(v => v[i])) < 1));
    }

    [Fact]
    public void TheGaveUpCueFallsInPitchAcrossItsWholeLength()
    {
        // By ear 2026-12-05: the give-up should sound like falling away. Measured on the committed file by zero
        // crossings: the pitch falls from each 40 ms window to the next, start to end, with no flat stretch, and by the
        // release it is under 2200 Hz even with the higher notes still ringing over the last (the old cue, which bent
        // only over its last 140 ms, measured 2275 Hz there). The bend starts at once, so already at 100 to 140 ms it is
        // under 2700 Hz (the old cue: 2812.5 Hz).
        var wav = File.ReadAllBytes(Path.Combine(RepositoryRoot(), NavSoundSet.RelativeFolder,
            NavSamples.EnemyGaveUpFileName));
        var samples = CueSample.Parse(NavSamples.EnemyGaveUpFileName, wav, out var problem)!.Samples.ToArray();
        double Hertz(int fromMs) => Enumerable.Range(fromMs * 441 / 10, 40 * 441 / 10)
            .Count(i => samples[i] < 0 != samples[i + 1] < 0) / 2.0 / 0.04;
        var windows = Enumerable.Range(0, 7).Select(n => Hertz(10 + (n * 45))).ToArray();

        Assert.Null(problem);
        Assert.True(windows.Zip(windows.Skip(1)).All(p => p.Second < p.First), string.Join(", ", windows));
        Assert.True(Hertz(100) < 2700, $"{Hertz(100)} Hz at 100 ms");
        Assert.True(Hertz(290) < 2200, $"{Hertz(290)} Hz at the release");
    }

    [Theory]
    [InlineData("enemy-noticed.wav")]
    [InlineData("enemy-gave-up.wav")]
    public void TheAwarenessCuesSitInTheMusicsQuietRange(string name)
    {
        // #649, #1159: the music is busiest from 100 Hz to 1 kHz and quietest from 2.5 to 4 kHz (maintainer-run
        // analysis, 2026-12-05), so both awareness cues ring between 2 and 4 kHz (zero crossings give the pitch), and a
        // 1 ms moving average, which passes 1 kHz and lower, keeps little of them.
        var samples = Recipes.All.Single(r => r.Name == name).Render();
        var loud = samples.Where(s => Math.Abs(s) > 0.01).Count();
        var crossings = Enumerable.Range(0, samples.Length - 1)
            .Count(i => Math.Abs(samples[i]) > 0.01 && samples[i] < 0 != samples[i + 1] < 0);
        var hertz = crossings / 2.0 * Synth.SampleRate / loud;
        const int Width = 44;
        var smoothed = Enumerable.Range(0, samples.Length - Width)
            .Select(i => new ArraySegment<double>(samples, i, Width).Average()).ToArray();

        Assert.InRange(hertz, 2000, 4000);
        Assert.True(Rms(smoothed) < 0.1 * Rms(samples), $"{name} keeps {Rms(smoothed) / Rms(samples):0.00} below 1 kHz");

        static double Rms(double[] values) => Math.Sqrt(values.Sum(s => s * s) / values.Length);
    }

    [Fact]
    public void SetThreesPickupSoundIsUnlikeTheNoticeInTimbreContourAndRegister()
    {
        // By ear 2026-12-05, run 3 (#1704): in set 3 the pickup sound and the notice were too alike. Set 3 plays the
        // notice's own file (it has no -c one), so the pickups' -c file must differ from it in more than level.
        var rendered = NavSoundSet.Render().ToDictionary(sound => sound.Name, sound => sound.Wav);
        Assert.NotEqual(rendered[NavSamples.FileName(SonarKind.Pickups, 3)], rendered[NavSamples.EnemyNoticedFileName]);
        Assert.NotEqual(rendered[NavSamples.FileName(SonarKind.Pickups, 1)], rendered[NavSamples.FileName(SonarKind.Pickups, 3)]);

        var pickups = SetThreeRecipes.Pickups.Render();
        var notice = Recipes.EnemyNoticed.Render();
        static int Crossings(double[] samples, int fromMs, int lengthMs) =>
            Enumerable.Range(fromMs * 441 / 10, lengthMs * 441 / 10).Count(i => samples[i] < 0 != samples[i + 1] < 0);

        // Contour: the drop rises smoothly through its glide, every 20 ms window higher than the last; the notice
        // see-saws (TheNoticeSeeSawsAndIsLouderThanTheGaveUpCue).
        var glide = Enumerable.Range(0, 5).Select(n => Crossings(pickups, 10 + (n * 20), 20)).ToArray();
        Assert.True(glide.Zip(glide.Skip(1)).All(p => p.Second > p.First), string.Join(", ", glide));
        // Register: the drop stays under 1.4 kHz, the notice above 2.7 kHz, both after its glide or strike.
        Assert.True(Crossings(pickups, 200, 30) / 2.0 / 0.030 < 1400);
        Assert.True(Crossings(notice, 10, 30) / 2.0 / 0.030 > 2700);
        // Timbre: the drop is softly attacked, still under half its peak 3 ms in, where the notice's ping is over it.
        static double At(double[] samples, int fromMs, int lengthMs) =>
            Enumerable.Range(fromMs * 441 / 10, lengthMs * 441 / 10).Max(i => Math.Abs(samples[i])) / samples.Max(Math.Abs);
        Assert.True(At(pickups, 0, 3) < 0.5, $"{At(pickups, 0, 3):0.00}");
        Assert.True(At(notice, 0, 3) > 0.5, $"{At(notice, 0, 3):0.00}");
    }

    [Fact]
    public void TheNoticeSeeSawsAndIsLouderThanTheGaveUpCue()
    {
        // #649: the notice turns at every note, high-low-high-low, where the give-up falls; and it is the sharper of
        // the two, at least 1 dB over the give-up's RMS, as the maintainer's "softer falling sound" asks.
        var samples = Recipes.EnemyNoticed.Render();
        int Crossings(int fromMs) => Enumerable.Range(fromMs * 441 / 10, 30 * 441 / 10)
            .Count(i => samples[i] < 0 != samples[i + 1] < 0);
        var notes = Enumerable.Range(0, 4).Select(n => Crossings(10 + (n * Recipes.EnemyNoticedStepMilliseconds)))
            .ToArray();
        static double Rms(double[] values) => Math.Sqrt(values.Sum(s => s * s) / values.Length);
        var gap = 20 * Math.Log10(Rms(samples) / Rms(Recipes.EnemyGaveUp.Render()));

        Assert.True(notes[0] > notes[1] && notes[1] < notes[2] && notes[2] > notes[3], string.Join(", ", notes));
        Assert.True(gap > 1, $"the notice is {gap:0.0} dB over the give-up");
        // By ear 2026-12-01d the notice was mistaken for the strike bell: even its low note sits over a whole tone
        // (12%) above the strike's top note, D7 (2349 Hz), which crosses zero twice a cycle.
        const double D7Crossings = 2 * 2349.318 * 0.030;
        Assert.True(notes.Min() > 1.12 * D7Crossings, $"the notice's low note {notes.Min()} against D7's {D7Crossings:0}");
    }

    [Fact]
    public void ARoutePingIsStruckANoiseBurstAtEachNotesStartOnly()
    {
        var steps = RoutePings.Steps(RoutePingKind.Straight);
        var plain = Synth.Notes(steps, 90, Timbre.Bright);
        var struck = Synth.Notes(steps, 90, Timbre.Bright, struck: true, seed: 7);
        var strike = 12 * Synth.SampleRate / 1000;
        var starts = new List<int>();
        var at = 0;
        foreach (var step in steps)
        {
            if (step.Hertz > 0)
            {
                starts.Add(at);
            }
            at += step.Milliseconds * Synth.SampleRate / 1000;
        }

        var changed = Enumerable.Range(0, plain.Length).Where(i => plain[i] != struck[i]).ToList();
        Assert.All(changed, i => Assert.Contains(starts, start => i >= start && i < start + strike));
        Assert.All(starts, start => Assert.Contains(changed, i => i >= start && i < start + strike));
        Assert.Equal(struck, Synth.Notes(steps, 90, Timbre.Bright, struck: true, seed: 7));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.4)]
    [InlineData(0.75)]
    [InlineData(123.456)]
    [InlineData(-2.3)]
    public void TheGeneratorsSineIsTheSine(double turns) =>
        Assert.Equal(Math.Sin(2 * Math.PI * turns), Synth.Sin(turns), 10);

    private static short[] Left(byte[] wav) =>
        [.. Enumerable.Range(0, (wav.Length - 44) / 4).Select(i => BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(44 + (i * 4))))];

    private static short[] Right(byte[] wav) =>
        [.. Enumerable.Range(0, (wav.Length - 44) / 4).Select(i => BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(46 + (i * 4))))];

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
