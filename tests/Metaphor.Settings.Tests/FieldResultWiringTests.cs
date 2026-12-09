using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>The field Result line's items (#696), composed as the mod composes it: the grants the hook layer is handed
/// (<see cref="Core.Features.FeatureContext.FieldRewardGrants"/>) are the ones the Result line takes. Fails if that
/// wiring is removed. The item is made up; with no item tables loaded it has no name.</summary>
[Trait("Category", "Unit")]
public sealed class FieldResultWiringTests
{
    private readonly RecordingAnnouncer announcer = new();

    private sealed class StillPurse : IBattlePurse
    {
        public int? Money() => 100;

        public int? Mag() => 5;
    }

    private ComposedMod Compose(bool items)
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{ \"field\": { \"fieldResult\": true, \"fieldResultItems\": " + (items ? "true" : "false") + " } }");
        return ModComposition.Compose(
            modules, FakeReads.Make() with { Purse = new StillPurse() },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
    }

    [Theory]
    [InlineData(true, "Result. Items: 2 unnamed item")]
    [InlineData(false, null)]
    public void AGrantHandedToTheHookLayerIsSaidByTheResultLineWhileItsSettingIsOn(bool items, string? line)
    {
        var composed = Compose(items);
        var result = composed.Context.Find<FieldResult>();
        Assert.NotNull(result);
        var now = Environment.TickCount64;
        result.Step(now, defeated: false);

        composed.Context.FieldRewardGrants.Granted(new FieldRewardGrant([new FieldRewardItem(0x4001, 2)]));
        result.Step(now + 100, defeated: true);

        Assert.Equal(line, result.Step(now + 100 + FieldResult.SettleMilliseconds, defeated: false));
    }
}
