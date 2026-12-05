using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The sound before a number-only hit (#855) and before an action line's damage (#636, via
/// <see cref="ActionLineCues"/>): the side's hit cue, placed from left to right by the target's
/// place (<see cref="HitLines.Pan"/>), so a player hears which enemy or party member took it. Per-slot sounds were
/// declined on 2026-12-03; the grouped lines replaced them. In sound set 3 with sampled sounds on (ADR 0033, #636) each
/// side plays its recorded hit (<see cref="SampledSounds"/>: Kenney's Impact Sounds, CC0), else its notes.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleHits)]
public sealed class PlacedHitCue(ICuePlayer cues, Func<Cue, CueSample?>? sample = null)
{
    /// <summary>Plays the hit cue for <paramref name="side"/> at place <paramref name="index"/> of
    /// <paramref name="count"/>.</summary>
    public void Play(BattleSide side, int index, int count)
    {
        var cue = side == BattleSide.Ally ? Cue.AllyHit : Cue.EnemyHit;
        cues.Play(cue, HitLines.Pan(index, count), headShadow: false, sample?.Invoke(cue));
    }
}
