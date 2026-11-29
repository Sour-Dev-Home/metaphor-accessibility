using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>One generated sound: its file name under <see cref="NavSoundSet.RelativeFolder"/> and its bytes.</summary>
public sealed record NavSound(string Name, byte[] Wav);

/// <summary>Every navigation sound the field kit uses (#839, #928, #929), generated in code under GPL-3.0 like the mod
/// itself, each with an explicit per-sound gain so loudness differences survive without peak normalisation on load:
/// continuous steady loops for the sonar's kinds (#928: voice-like murmur for people, crystalline shimmer for objects,
/// airy filtered draft for exits), pleasant warm pads for the four wall-tone loops (#830, #928), struck notes for the
/// route pings (#831), a low percussive thud for the blocked-bump cue (#929), and shortlisted A/B variants (<c>-b</c>
/// files) for live in-game comparison (#928).
/// <para>The idea of generating the kit with a script, and the sight sounds' descriptions ("dense steady sizzle" and
/// "dense irregular impulses, 3 ms bursts"), come from Grim Dark's <c>tools/gen_hazard_cues.py</c> (Austin Hicks,
/// https://github.com/ahicks92/grimdark, Zlib, commit <c>1cbe1732e9</c>), as read in
/// docs/raw-sources/arcana-audio-origins-2026-11-23.md; idea only, no code copied, the script never run
/// (CREDITS.md).</para></summary>
public static class NavSoundSet
{
    /// <summary>Where the files go, from the repository root: the mod's data folder.</summary>
    public const string RelativeFolder = "data/sounds";

    /// <summary>How to bring the files up to date.</summary>
    public const string Regenerate =
        "run `dotnet run --project tools/Metaphor.NavSounds -c Release -v q` from the repository root and commit " +
        RelativeFolder;

    /// <summary>The seed of the kit's noise; the same seed gives the same bytes.</summary>
    public const uint Seed = 839;

    // Explicit per-sound gains (#928): route pings and bump stand above steady ambient sonar and wall pads.
    private const double PeopleGain = 0.58;
    private const double ObjectsGain = 0.52;
    private const double ExitsGain = 0.50;
    private const double WallGain = 0.42;
    private const double RouteGain = 0.80;
    private const double BumpGain = 0.78;
    private const double TierGain = 0.60;
    private const double LandmarkGain = 0.50;

    /// <summary>Every sound across sets A (1) and B (2), in name order.</summary>
    public static IReadOnlyList<NavSound> Render()
    {
        var sounds = new List<NavSound>();
        foreach (var set in new[] { 1, 2 })
        {
            RenderSet(sounds, set);
        }
        // Sight sounds stand in for the cues Arcana's sight/ set covered and nothing plays them yet.
        var hidden = Synth.Bursts(Seed, 3, 1000.0 / 80, 0, 260, 60);
        sounds.Add(new("sight-hidden-left.wav", Synth.Wav(hidden, -1)));
        sounds.Add(new("sight-hidden-right.wav", Synth.Wav(hidden, 1)));
        sounds.Add(new("sight-zone.wav", Synth.Wav(Synth.Bursts(Seed + 1, 3, 1000.0 / 35, 0.5, 0, 60), 0)));
        // Landmark chime (#905), one set: a soft sine bell, quieter and rounder than the struck route pings.
        sounds.Add(new(NavSamples.LandmarkFileName, Synth.Wav(Synth.NotesWithGain(Landmarks.Steps, LandmarkGain), 0)));
        // Distance tiers (#904), one set: struck bright pings for the sonar, hollow ones an octave down for the walls.
        foreach (var tier in Enum.GetValues<DistanceTier>())
        {
            var steps = DistanceTiers.Steps(tier);
            var sonarPings = Synth.NotesWithGain(steps, TierGain, Timbre.Bright, struck: true, Seed + 60);
            sounds.Add(new(NavSamples.FileName(tier, wall: false), Synth.Wav(sonarPings, 0)));
            var wallSteps = steps.Select(step => step with { Hertz = step.Hertz / 2 });
            var wallPings = Synth.NotesWithGain(wallSteps, TierGain, Timbre.Hollow, struck: true, Seed + 61);
            sounds.Add(new(NavSamples.FileName(tier, wall: true), Synth.Wav(wallPings, 0)));
        }
        return [.. sounds.OrderBy(sound => sound.Name, StringComparer.Ordinal)];
    }

    private static void RenderSet(List<NavSound> sounds, int set)
    {
        var b = set == 2;
        var sonarSeconds = (int)(Sonar.LoopMilliseconds / 1000);
        // People: synthesized voice-like formant murmur (#928, no recordings).
        var people = Synth.Murmur(
            sonarSeconds, Seed + (uint)(set * 10), b ? 156 : 138, PeopleGain,
            firstFormant: b ? 580 : 510, secondFormant: b ? 1320 : 1160);
        sounds.Add(new(NavSamples.FileName(SonarKind.People, set), Synth.Wav(people, 0)));

        // Objects: gentle crystalline shimmer (warm high tone + airy filtered-noise halo).
        var objects = Synth.FilteredNoise(
            sonarSeconds, Seed + (uint)(set * 20), b ? 2400 : 1950, 0.16,
            (int)Sonar.Hertz(SonarKind.Objects) / (b ? 2 : 1), b ? 0.62 : 0.70, ObjectsGain);
        sounds.Add(new(NavSamples.FileName(SonarKind.Objects, set), Synth.Wav(objects, 0)));

        // Exits: soft doorway breeze of band-passed air blended with a low anchor tone.
        var exits = Synth.FilteredNoise(
            sonarSeconds, Seed + (uint)(set * 30), b ? 950 : 760, 0.28,
            (int)Sonar.Hertz(SonarKind.Exits), b ? 0.35 : 0.45, ExitsGain);
        sounds.Add(new(NavSamples.FileName(SonarKind.Exits, set), Synth.Wav(exits, 0)));

        // Wall tones: pleasant warm pads (#928), 2-second seamless chorus loops.
        foreach (var direction in Enum.GetValues<WallDirection>())
        {
            var hertz = (int)WallTones.Hertz(direction);
            var pad = Synth.WarmPad(b ? (hertz * 5 / 4) : hertz, 2, WallGain, detuneCycles: b ? 2 : 1);
            var pan = direction switch
            {
                WallDirection.Left => -1.0,
                WallDirection.Right => 1.0,
                _ => 0.0,
            };
            sounds.Add(new(NavSamples.FileName(direction, set), Synth.Wav(pad, pan)));
        }

        // Route pings: struck broadband notes, distinct from steady sonar voices.
        foreach (var kind in Enum.GetValues<RoutePingKind>())
        {
            var notes = Synth.NotesWithGain(
                RoutePings.Steps(kind), RouteGain, b ? Timbre.Hollow : Timbre.Bright, struck: true,
                Seed + 2 + (uint)set);
            sounds.Add(new(NavSamples.FileName(kind, set), Synth.Wav(notes, 0)));
        }

        // Blocked-bump cue (#929): low percussive thud.
        var thud = Synth.Thud(
            BlockedBump.ThudMilliseconds, b ? 150 : 132, b ? 54 : 46, Seed + 50 + (uint)set, BumpGain);
        sounds.Add(new(NavSamples.BumpFileName(set), Synth.Wav(thud, 0)));
    }
}
