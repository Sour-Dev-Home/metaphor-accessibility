using Metaphor.Core.Settings;

namespace Metaphor.Core.Cues;

/// <summary>Core's sound setting that both the field and the battle read; the field project lists it, beside the sound
/// set it refines.</summary>
public enum SampledSoundSetting
{
    /// <summary>Sound set 3's sampled sounds (ADR 0033, #636), tested: see <see cref="SampledSounds"/>.</summary>
    [SettingKey("field", "sampledSounds", "Sampled sounds", Order = 2125, Description = "In sound " +
        "set 3 (`field.soundSet` in `limits`), recorded sounds from free-licensed packs play in place of the generated " +
        "ones where the mod has one: the battle hit sounds, the blocked bump, and the sonar's people and exits " +
        "(the sonar and bump also need `soundFiles`). Every other sound stays generated, and the meanings don't change.")]
    SampledSounds,
}

/// <summary>Sound set 3's sampled sounds (ADR 0033, #636): recorded sounds under CC0 or another licence the ADR allows,
/// shipped in <c>data/sounds/</c> as <c>sampled-</c> and the name of the generated file they stand in for
/// (<c>sampled-bump.wav</c> for <c>bump.wav</c>), each credited in <c>CREDITS.md</c> with its licence and source note
/// in <c>licenses/sampled-sounds/</c>. A sound without a sampled file keeps the generated one, so sets 1 and 2 fill
/// every gap.</summary>
/// <remarks>The samples come from Kenney's Impact Sounds 1.0 (https://kenney.nl, CC0 1.0; the objects' glass chime
/// from Interface Sounds was dropped for #1713, heard as the pickup sound),
/// and the person sonar's from a marimba note in Versilian Studios' VSCO 2: Community Edition
/// (https://github.com/sgossner/VSCO-2-CE, Sam Gossner, CC0 1.0, master at commit 44030090), trimmed, levelled and converted
/// to 16-bit mono WAV; see <c>SOURCE.md</c> in <c>licenses/sampled-sounds/kenney/</c> and
/// <c>licenses/sampled-sounds/vsco-2-ce/</c>.</remarks>
public static class SampledSounds
{
    /// <summary>The sound set whose sounds may be sampled.</summary>
    public const int Set = 3;

    /// <summary>What every sampled file's name starts with.</summary>
    public const string Prefix = "sampled-";

    /// <summary>The settings file's <c>limits.field.soundSet</c> (#928): 1 for set A, 2 for set B (<c>-b.wav</c>), 3 for
    /// set C (<c>-c.wav</c>, #1085 round 2: the sonar, and any one-shot cue with its own <c>-c</c> file, #649; its other
    /// sounds are set A's; and the sampled sounds when <see cref="SampledSoundSetting.SampledSounds"/> is on). Core's,
    /// so the battle's hit sounds read it too; the field lists it.</summary>
    public static SliderLimit SoundSet { get; } = new("field", "soundSet", 3, 1, 3, 1)
    {
        Spoken = "Sound set",
        Description = "Which navigation sound set (`soundFiles`) plays: 1 is the first designed sounds (a mallet for people, " +
            "a bell for objects, a plucked string for exits, and a bending give-up cue), 2 the earlier ones, and 3 " +
            "set 1 with layered sonar sounds an octave apart (a long low tone for exits, a swelling bell hum for " +
            "objects, two mallet notes for people), the default. With `sampledSounds` on, set 3 also plays the " +
            "recorded sounds.",
        Order = 95,
    };

    /// <summary>The battle's sampled files: the hit sounds (#855).</summary>
    public static IReadOnlySet<string> BattleFiles { get; } =
        new HashSet<string>([FileName(Cue.AllyHit)!, FileName(Cue.EnemyHit)!], StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether <paramref name="settings"/> play the sampled sounds: sound set 3 with
    /// <see cref="SampledSoundSetting.SampledSounds"/> on.</summary>
    public static bool On(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return SoundSet.From(settings) == Set && settings.IsOn(SampledSoundSetting.SampledSounds);
    }

    /// <summary>The sampled file standing in for the generated <paramref name="generated"/>: <c>sampled-bump.wav</c>
    /// for <c>bump.wav</c>.</summary>
    public static string FileName(string generated) => Prefix + generated;

    /// <summary>The sampled file of a one-shot cue played from its notes rather than from a generated file, or null when
    /// it has none: the battle hits.</summary>
    public static string? FileName(Cue cue) => cue switch
    {
        Cue.AllyHit => FileName("ally-hit.wav"),
        Cue.EnemyHit => FileName("enemy-hit.wav"),
        _ => null,
    };

    /// <summary>The sampled sound <paramref name="cue"/> plays from <paramref name="bank"/> while
    /// <paramref name="on"/>, or null for its notes.</summary>
    public static CueSample? For(Cue cue, SoundBank bank, bool on)
    {
        ArgumentNullException.ThrowIfNull(bank);
        return on && FileName(cue) is { } name ? bank.Find(name) : null;
    }
}
