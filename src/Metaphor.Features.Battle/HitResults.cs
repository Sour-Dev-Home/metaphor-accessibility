using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>What a hit came to, past its number, as the mod reads it today (#2284): the results an earcon can stand for.
/// Listed from the least notable to the most, so the larger value wins (<see cref="HitResults.MostNotable"/>). Repel
/// and drain aren't here: the mod reads no hit as either yet (<see cref="HitWords.ResultWord"/>).</summary>
public enum HitResult
{
    /// <summary>The hit missed (<see cref="BattleHit.MissKind"/>): chance, and says nothing about the target.</summary>
    Missed,

    /// <summary>The target resisted (<see cref="BattleHit.ResistKind"/>): about half damage, a fact about the target.
    /// </summary>
    Resist,

    /// <summary>The target nulled it (<see cref="BattleHit.NullKind"/>): no damage at all, a fact about the target.
    /// </summary>
    Nulled,

    /// <summary>A critical (<see cref="BattleHit.CriticalStyle"/>): extra damage, by chance.</summary>
    Critical,

    /// <summary>A weakness (<see cref="BattleHit.WeakStyle"/>): extra damage, a fact about the target the player can use
    /// again, and it turned a full turn icon half (docs/findings/battle-hit-style-critical-weak-logged.md).</summary>
    Weak,
}

/// <summary>A battle hit's result (#2284) and the one earcon an action plays for it (the maintainer's decision of
/// 2026-12-19: one per attack, the most notable result, not one per target).</summary>
public static class HitResults
{
    /// <summary>What <paramref name="hit"/> came to, or null for a plain hit or one whose result is unknown (the
    /// unseen kind, <see cref="BattleHit.UnseenKind"/>). The popup's style comes first, as
    /// <see cref="HitWords.Style"/> reads it.</summary>
    public static HitResult? Of(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        return (hit.Style, hit.Kind) switch
        {
            (BattleHit.CriticalStyle, _) => HitResult.Critical,
            (BattleHit.WeakStyle, _) => HitResult.Weak,
            (_, BattleHit.ResistKind) => HitResult.Resist,
            (_, BattleHit.MissKind) => HitResult.Missed,
            (_, BattleHit.NullKind) => HitResult.Nulled,
            _ => null,
        };
    }

    /// <summary>The most notable result among <paramref name="hits"/>, or null when none has one.</summary>
    public static HitResult? MostNotable(IEnumerable<BattleHit> hits)
    {
        ArgumentNullException.ThrowIfNull(hits);
        return hits.Select(Of).Max();
    }

    /// <summary>The word the action line says for <paramref name="result"/>, as <see cref="HitWords"/> says it.</summary>
    public static string Word(HitResult result) => result switch
    {
        HitResult.Missed => "missed",
        HitResult.Resist => "resist",
        HitResult.Nulled => "nulled",
        HitResult.Critical => "critical",
        HitResult.Weak => "weak",
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };

    /// <summary>The earcon for <paramref name="result"/>.</summary>
    public static Cue CueOf(HitResult result) => result switch
    {
        HitResult.Missed => Cue.HitMissed,
        HitResult.Resist => Cue.HitResist,
        HitResult.Nulled => Cue.HitNulled,
        HitResult.Critical => Cue.HitCritical,
        HitResult.Weak => Cue.HitWeak,
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };
}

/// <summary>Plays an action's hit result earcon (#2284), in the middle, after the placed hit sounds
/// (<see cref="ActionLineCues.ResultAfterMilliseconds"/>).</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleHitSounds)]
public sealed class HitResultCue(ICuePlayer cues)
{
    /// <summary>Plays <paramref name="result"/>'s earcon.</summary>
    public void Play(HitResult result) => cues.Play(HitResults.CueOf(result), 0, headShadow: false, sample: null);

    /// <summary>Whether <paramref name="result"/>'s earcon would be heard under <paramref name="now"/>: sound cues on,
    /// its own cue on and above 0 (<see cref="CuePlayer.VolumeOf"/>).</summary>
    public static bool Heard(ModSettings now, HitResult result) =>
        CuePlayer.VolumeOf(now, HitResults.CueOf(result)) > 0;
}
