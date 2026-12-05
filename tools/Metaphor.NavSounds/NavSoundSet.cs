using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>One generated sound: its file name under <see cref="NavSoundSet.RelativeFolder"/> and its bytes.</summary>
public sealed record NavSound(string Name, byte[] Wav);

/// <summary>Every navigation sound the field kit uses (#839, #928, #929), generated in code under GPL-3.0 like the mod
/// itself, each with an explicit per-sound gain so loudness differences survive without peak normalisation on load:
/// continuous steady loops for the sonar's kinds (#928: voice-like murmur for people, crystalline shimmer for objects,
/// airy filtered draft for exits), pleasant warm pads for the four wall-tone loops (#830, #928), struck notes for the
/// route pings (#831), a low percussive thud for the blocked-bump cue (#929), and set 2's <c>-b</c> files (#928): A/B
/// variants of the walls, route pings and bump, and the earlier sonar. Set 1's sonar and the give-up cue are designed (<see cref="Recipes"/>,
/// #1085, ADR 0030); set 2 keeps the steady sonar loops they replaced.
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
    // Left, right and behind were quiet by ear (#1200): +5 dB (0.42 to 0.75), measured A-weighted (sides -29.6 dB,
    // behind -33.5 against the sonar's people sound at -23.3). Ahead was fine, so it keeps WallGain.
    private const double WallGain = 0.42;
    private const double WallSideGain = 0.75;
    private const double RouteGain = 0.80;
    // The thud's gain tops out at 1; the rest of the +5 dB is BlockedBump.ThudVolume (#1200).
    private const double BumpGain = 1.0;
    private const double LandmarkGain = 0.50;
    private const int SightZoneVolume = 100;

    /// <summary>Every sound across sets A (1), B (2) and C (3), in name order.</summary>
    public static IReadOnlyList<NavSound> Render()
    {
        // Set 1's designed cues (#1085): the sonar's three kinds and the give-up cue, each from its recipe.
        // Set 3's sonar (#1085 round 2) the same way; its other sounds are set 1's.
        // The enemy hit slot sounds (#855), one set.
        var sounds = Recipes.All.Concat(SetThreeRecipes.All).Concat(HitSlotRecipes.All)
            .Select(recipe => new NavSound(recipe.Name, Synth.Wav(recipe.Render(), 0))).ToList();
        foreach (var set in new[] { 1, 2 })
        {
            RenderSet(sounds, set);
        }
        // The walls' pad (#1085, #903), one set: field.wallSound's third voice.
        sounds.AddRange(WallPadRecipes.All());
        // Sight sounds stand in for the cues Arcana's sight/ set covered; nothing plays the hidden ones yet.
        var hidden = Synth.Bursts(Seed, 3, 1000.0 / 80, 0, 260, 60);
        sounds.Add(new("sight-hidden-left.wav", Synth.Wav(hidden, -1)));
        sounds.Add(new("sight-hidden-right.wav", Synth.Wav(hidden, 1)));
        // The sight-zone warning (#693) loops this sizzle; at volume 100 its RMS is about -24 dBFS, near the sonar's
        // people sound (-22.3), where at 60 it was -32.9 and lost under the field's other loops.
        var sizzle = Synth.Bursts(Seed + 1, 3, 1000.0 / 35, 0.5, 0, SightZoneVolume);
        sounds.Add(new(NavSamples.SightZoneFileName, Synth.Wav(sizzle, 0)));
        // Its smoother candidates (#693, field.sightZoneSound), at the sizzle's level.
        sounds.AddRange(SightZoneRecipes.All(sizzle));
        // Landmark chime (#905), one set: a soft sine bell, quieter and rounder than the struck route pings.
        sounds.Add(new(NavSamples.LandmarkFileName, Synth.Wav(Synth.NotesWithGain(Landmarks.Steps, LandmarkGain), 0)));
        return [.. sounds.OrderBy(sound => sound.Name, StringComparer.Ordinal)];
    }

    // Set 2's sonar (#1085): the steady loops set 1 had before the designed sounds, byte for byte (their seeds are
    // still set 1's). The -b variants they were compared with are gone.
    private static void RenderEarlierSonar(List<NavSound> sounds)
    {
        const int set = 2;
        const uint was = 1;
        var sonarSeconds = (int)(Sonar.LoopMilliseconds / 1000);
        // People: synthesized voice-like formant murmur (#928, no recordings).
        var people = Synth.Murmur(
            sonarSeconds, Seed + (was * 10), 138, PeopleGain, firstFormant: 510, secondFormant: 1160);
        sounds.Add(new(NavSamples.FileName(SonarKind.People, set), Synth.Wav(people, 0)));

        // Objects: gentle crystalline shimmer (warm high tone + airy filtered-noise halo).
        var objects = Synth.FilteredNoise(
            sonarSeconds, Seed + (was * 20), 1950, 0.16, (int)Sonar.Hertz(SonarKind.Objects), 0.70, ObjectsGain);
        sounds.Add(new(NavSamples.FileName(SonarKind.Objects, set), Synth.Wav(objects, 0)));

        // Exits: soft doorway breeze of band-passed air blended with a low anchor tone.
        var exits = Synth.FilteredNoise(
            sonarSeconds, Seed + (was * 30), 760, 0.28, (int)Sonar.Hertz(SonarKind.Exits), 0.45, ExitsGain);
        sounds.Add(new(NavSamples.FileName(SonarKind.Exits, set), Synth.Wav(exits, 0)));

        // Pickups (#1584) and enemies (#1583), steady loops in the same style: a high glitter and a low rumble.
        var pickups = Synth.FilteredNoise(
            sonarSeconds, Seed + 40, 3200, 0.12, (int)Sonar.Hertz(SonarKind.Pickups), 0.70, ObjectsGain);
        sounds.Add(new(NavSamples.FileName(SonarKind.Pickups, set), Synth.Wav(pickups, 0)));
        var enemies = Synth.FilteredNoise(
            sonarSeconds, Seed + 41, 260, 0.30, (int)Sonar.Hertz(SonarKind.Enemies), 0.60, ExitsGain);
        sounds.Add(new(NavSamples.FileName(SonarKind.Enemies, set), Synth.Wav(enemies, 0)));
    }

    private static void RenderSet(List<NavSound> sounds, int set)
    {
        var b = set == 2;
        if (b)
        {
            RenderEarlierSonar(sounds);
        }

        // Wall tones: pleasant warm pads (#928), 2-second seamless chorus loops.
        foreach (var direction in Enum.GetValues<WallDirection>())
        {
            var hertz = (int)WallTones.Hertz(direction);
            var gain = direction == WallDirection.Ahead ? WallGain : WallSideGain;
            var pad = Synth.WarmPad(b ? (hertz * 5 / 4) : hertz, 2, gain, detuneCycles: b ? 2 : 1);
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
