using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Features.Battle;

namespace Metaphor.Settings.Tests;

/// <summary>The battle module's wiring between its features, composed as the mod composes it (ADR 0026).</summary>
[Trait("Category", "Unit")]
public sealed class BattleModuleWiringTests
{
    // #1385: the module tells the hit lines each move or item banner, so the hits after it are a new set, which replaces
    // the earlier action's hit lines still waiting. Without the wiring both actions' hits would share one set.
    [Theory]
    [InlineData(BattleBanners.MoveKind)]
    [InlineData(ItemBanners.ItemKind)]
    public void AMoveOrItemBannerStartsANewHitSet(int kind)
    {
        var announcer = new RecordingAnnouncer();
        var composed = ModCompositionTests.Compose(announcer);
        var hits = composed.Context.Find<IBattleHitObserver>()!;
        var banners = composed.Context.Find<BattleBanners>()!;

        banners.Shown(kind, 5);
        hits.Observe(new BattleHit(0xa0, -10, 50, 1, BattleSide.Enemy, HpMax: 60));
        hits.Observe(new BattleHit(0xb0, -12, 40, 1, BattleSide.Enemy, HpMax: 60));
        banners.Shown(kind, 6);
        hits.Observe(new BattleHit(0xa0, -8, 42, 1, BattleSide.Enemy, HpMax: 60));

        var sets = announcer.Said.Where(said => said.Kind == SpeechKind.BattleEvent).Select(said => said.Set).ToList();
        Assert.Equal(3, sets.Count);
        Assert.NotNull(sets[0]);
        Assert.Same(sets[0], sets[1]);
        Assert.NotSame(sets[1], sets[2]);
    }
}
