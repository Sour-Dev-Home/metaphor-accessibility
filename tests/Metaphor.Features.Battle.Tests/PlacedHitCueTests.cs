using Metaphor.Core.Battle;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The sound before a number-only hit (#855): the side's hit cue, placed left to right by the target's place.
/// </summary>
[Trait("Category", "Unit")]
public sealed class PlacedHitCueTests
{
    [Fact]
    public void AnEnemyHitIsTheEnemyCuePlacedByItsPlace()
    {
        var cues = new Recording();
        new PlacedHitCue(cues).Play(BattleSide.Enemy, 0, 3);

        Assert.Equal((Cue.EnemyHit, HitLines.Pan(0, 3)), Assert.Single(cues.Played));
    }

    [Fact]
    public void APartyHitIsTheAllyCuePlacedByItsSlot()
    {
        var cues = new Recording();
        new PlacedHitCue(cues).Play(BattleSide.Ally, 1, HitLines.PartySlots);

        Assert.Equal((Cue.AllyHit, HitLines.Pan(1, HitLines.PartySlots)), Assert.Single(cues.Played));
    }

    private sealed class Recording : ICuePlayer
    {
        public List<(Cue Cue, double Pan)> Played { get; } = [];

        public void Play(Cue cue) => Play(cue, 0);

        public void Play(Cue cue, double pan) => Played.Add((cue, pan));

        public void Play(Cue cue, double pan, bool headShadow, CueSample? sample) => Played.Add((cue, pan));

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }
}
