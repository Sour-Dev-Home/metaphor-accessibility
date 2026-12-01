using Metaphor.Core.Battle;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The sound before a number-only hit (#855): placed left to right by default, or with
/// <c>battleHitSlotSounds</c> on, the enemy's own slot sound, centred, since the list order isn't the screen order
/// (#750).</summary>
[Trait("Category", "Unit")]
public sealed class PlacedHitCueTests
{
    private static readonly CueSample[] Slots =
        [.. Enumerable.Range(0, PlacedHitCue.SlotSounds).Select(i => CueSample.FromSamples(PlacedHitCue.FileName(i), [0.5f]))];

    [Fact]
    public void OffAnEnemyHitIsTheEnemyCuePlacedByItsPlace()
    {
        var cues = new Recording();
        new PlacedHitCue(cues, () => false, i => Slots[i]).Play(BattleSide.Enemy, 0, 3);

        Assert.Equal((Cue.EnemyHit, HitLines.Pan(0, 3), (CueSample?)null), Assert.Single(cues.Played));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    public void OnAnEnemyHitPlaysItsSlotsSoundCentred(int index)
    {
        var cues = new Recording();
        new PlacedHitCue(cues, () => true, i => Slots[i]).Play(BattleSide.Enemy, index, 6);

        Assert.Equal((Cue.EnemyHit, 0.0, (CueSample?)Slots[index]), Assert.Single(cues.Played));
    }

    [Fact]
    public void OnAPartyHitKeepsThePlacedAllyCue()
    {
        var cues = new Recording();
        new PlacedHitCue(cues, () => true, i => Slots[i]).Play(BattleSide.Ally, 1, HitLines.PartySlots);

        Assert.Equal((Cue.AllyHit, HitLines.Pan(1, HitLines.PartySlots), (CueSample?)null), Assert.Single(cues.Played));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(PlacedHitCue.SlotSounds)]
    public void OnASlotWithNoSoundFallsBackToThePlacedCue(int index)
    {
        var cues = new Recording();
        var asked = new List<int>();
        new PlacedHitCue(cues, () => true, i => { asked.Add(i); return Slots[i]; }).Play(BattleSide.Enemy, index, 8);

        Assert.Empty(asked);
        Assert.Equal((Cue.EnemyHit, HitLines.Pan(index, 8), (CueSample?)null), Assert.Single(cues.Played));
    }

    [Fact]
    public void OnAMissingFileFallsBackToThePlacedCue()
    {
        var cues = new Recording();
        new PlacedHitCue(cues, () => true, _ => null).Play(BattleSide.Enemy, 1, 3);

        Assert.Equal((Cue.EnemyHit, HitLines.Pan(1, 3), (CueSample?)null), Assert.Single(cues.Played));
    }

    [Fact]
    public void EachSlotHasItsOwnFile()
    {
        var names = Enumerable.Range(0, PlacedHitCue.SlotSounds).Select(PlacedHitCue.FileName).ToList();

        Assert.Equal("enemy-hit-slot-1.wav", names[0]);
        Assert.Equal(PlacedHitCue.SlotSounds, names.Distinct().Count());
    }

    private sealed class Recording : ICuePlayer
    {
        public List<(Cue Cue, double Pan, CueSample? Sample)> Played { get; } = [];

        public void Play(Cue cue) => Play(cue, 0);

        public void Play(Cue cue, double pan) => Played.Add((cue, pan, null));

        public void Play(Cue cue, double pan, bool headShadow, CueSample? sample) => Played.Add((cue, pan, sample));

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }
}
