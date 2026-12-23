using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The travel map's quests (#2242), composed as the mod composes them: the destination panel and the list keys
/// say a quest by its state and name only while <c>travelMapQuests</c> is on, from the built-in quest and travel data.
/// Made-up names; the serials are build 548ddc95's.</summary>
[Trait("Category", "Unit")]
public sealed class TravelMapQuestsWiringTests
{
    private const int Names = 4;

    // Quest 8's target is the field of this destination (data/travel/grand.json row 7).
    private const int Quest = 8;

    private readonly RecordingAnnouncer announcer = new();

    private ComposedMod Compose(bool on)
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        // Both tips heard already: saying one writes the settings file, which these tests have none of.
        settings.Load($$"""
            { "tipsHeard": ["{{WorldMapTip.Id}}", "{{TravelMapList.TipId}}"],
              "speech": { "travelMapList": true, "travelMapQuests": {{(on ? "true" : "false")}} } }
            """);
        var composed = ModComposition.Compose(
            modules,
            FakeReads.Make() with { QuestState = quest => quest == Quest ? 2 : 4, StoryFlag = _ => false },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings,
            report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        composed.Events.Compiled(new MessageFileCompiled(
            "EN/message/MapName.msg", Names, "@Map_Grand_SPOT_NAME_07\n{\nHarbour\n}"));
        ArchetypeDetailsWiringTests.Compiled(
            composed, MessageSerials.QuestNames, 136, (Quest + 1, "QuestName_008", "Errand"));
        return composed;
    }

    [Theory]
    [InlineData(true, "Harbour. quest in progress: Errand")]
    [InlineData(false, "Harbour")]
    public void ThePanelSaysAQuestByNameWhileTheSettingIsOn(bool on, string said)
    {
        Compose(on).Context.Find<TravelMapDestination>()!.Shown(new MessageReference(Names, 0), null);

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    [Theory]
    [InlineData(true, "First. Harbour, quest in progress: Errand, 1 of 1")]
    [InlineData(false, "First. Harbour, no quests, 1 of 1")]
    public void TheListSaysItInPlaceOfTheCountWhileTheSettingIsOn(bool on, string said)
    {
        var list = Compose(on).Context.Find<TravelMapList>()!;
        var view = new OnePlace();
        list.Frame(view);

        list.Step(1);
        list.Frame(view);

        Assert.Equal(said, announcer.Said[^1].Text);
    }

    private sealed class OnePlace : ITravelMapView
    {
        public (int Kind, int Id)? Pin => (0, 0);

        public bool TakesInput => true;

        public IReadOnlyList<TravelMapPlace> Places(int kind) =>
            [new(0, 0, 0, 0, new MessageReference(Names, 0), 0, true)];

        public void Jump(TravelMapPlace place)
        {
        }
    }
}
