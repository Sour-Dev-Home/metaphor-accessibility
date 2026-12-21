using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The key list (#2074) as the mod composes it: every key a player has is in its order, it opens in the field,
/// it closes on a battle, a scene and another map, and in the timed run the old one line answers.</summary>
[Trait("Category", "Unit")]
public sealed class KeyHelpListWiringTests
{
    private const int F1 = 0x70;

    private static readonly KeyEntry[] All =
        [.. MenuKeys.All, .. DialogueKeys.All, .. FieldKeys.All, .. BattleKeys.All];

    private readonly RecordingAnnouncer announcer = new();
    private readonly Field field = new();
    private readonly Scene scene = new();
    private readonly Store store = new();

    private static IEnumerable<KeyListContext> Contexts(KeyPlaces places) => new (KeyPlaces At, KeyListContext Context)[]
    {
        (KeyPlaces.Field, KeyListContext.Field), (KeyPlaces.Field, KeyListContext.Dungeon),
        (KeyPlaces.Battle, KeyListContext.Battle), (KeyPlaces.Dialogue, KeyListContext.Dialogue),
        (KeyPlaces.Menu, KeyListContext.Menus), (KeyPlaces.SettingsMenu, KeyListContext.SettingsMenu),
    }.Where(each => (places & each.At) != 0).Select(each => each.Context);

    [Fact]
    public void EveryActionAPlayerHasIsInTheOrderOfEachPlaceItWorksIn()
    {
        var everywhere = Enum.GetValues<KeyListContext>().SelectMany(KeyListOrder.Of).ToHashSet();
        var missing = All
            .Where(entry => !entry.Key.Hidden && !entry.Key.ForDevelopers && !entry.Key.IsSecondKey)
            .SelectMany(entry => Contexts(entry.Places)
                .Where(context => !KeyListOrder.Of(context).Contains(KeyListOrder.Id(entry.Key))
                    && !(OneScreen(entry.Feature) && everywhere.Contains(KeyListOrder.Id(entry.Key))))
                .Select(context => $"{context}: {KeyListOrder.Id(entry.Key)}"));

        Assert.Empty(missing.Distinct());
    }

    // On the travel map, the Archetype Tree and the name entry alone, which have orders of their own.
    private static bool OneScreen(Enum feature) => feature is MenusFeature.NameReadBack or CampMenusFeature.TravelMapList
        or CampMenusFeature.ArchetypeTreeList;

    [Fact]
    public void EveryActionInAnOrderExistsAndIsThereOnce()
    {
        var known = All.Select(entry => KeyListOrder.Id(entry.Key)).ToHashSet();

        foreach (var context in Enum.GetValues<KeyListContext>())
        {
            var order = KeyListOrder.Of(context);
            Assert.All(order, id => Assert.Contains(id, known));
            Assert.Empty(order.GroupBy(id => id).Where(same => same.Count() > 1).Select(same => $"{context}: {same.Key}"));
        }
    }

    [Fact]
    public void ItOpensInTheFieldOnTheWayToTheObjectiveAndKeepsTheKeysFromTheGame()
    {
        var composed = Compose();

        Press(composed, F1);

        var opened = Assert.Single(announcer.Said, line => line.Text.StartsWith("Keys in", StringComparison.Ordinal));
        Assert.StartsWith("Keys in the field. ", opened.Text);
        Assert.Contains("objective", opened.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(", 1 of ", opened.Text, StringComparison.Ordinal);
        Assert.True(Block(composed).BlocksKeys);
        Assert.True(Block(composed).BlocksPad);
    }

    [Theory]
    [InlineData("battle")]
    [InlineData("scene")]
    [InlineData("locked")]
    [InlineData("map")]
    public void ItClosesOnABattleASceneAndAnotherMap(string change)
    {
        var composed = Compose();
        Press(composed, F1);
        scene.On = change == "battle";
        field.Roaming = change is "locked" or "map";
        field.Locked = change == "locked";
        field.Map = change == "map" ? 101 : 100;

        Press(composed);

        Assert.Contains(announcer.Said, line => line.Text == KeyHelpList.ClosedText);
        Assert.False(Block(composed).BlocksKeys);
        Assert.False(Block(composed).BlocksPad);
    }

    [Fact]
    public void InTheTimedRunTheOneLineAnswersAndTheGameKeepsItsControls()
    {
        field.Map = TimedRun.Map;
        var composed = Compose();

        Press(composed, F1);

        Assert.Contains(announcer.Said, line => line.Text.StartsWith("Keys in the field. ", StringComparison.Ordinal)
            && !line.Text.Contains(" 1 of ", StringComparison.Ordinal));
        Assert.False(Block(composed).BlocksKeys);
        Assert.False(Block(composed).BlocksPad);
    }

    private ComposedMod Compose()
    {
        var settings = new SettingsReloader(
            announcer, SettingCatalogue.From(FeatureModules.Create()), _ => { }, testingOn: true);
        settings.Load(store.Read());
        return ModComposition.Compose(
            FeatureModules.Create(), FakeReads.Make(scene: scene, field: field),
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"), store: store);
    }

    private static IInputBlock Block(ComposedMod composed) => composed.Context.Find<IInputBlock>()!;

    private static void Press(ComposedMod composed, params int[] keys)
    {
        IReadOnlyList<int> handed = keys;
        foreach (var controls in composed.Context.Controls)
        {
            handed = controls.Keys(handed);
        }
    }

    private sealed class Store : ISettingsStore
    {
        private string text = """{ "speech": { "firstLaunchSetup": false } }""";

        public string? Read() => text;

        public void Write(string text) => this.text = text;
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }

    private sealed class Field : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool Locked { get; set; }

        public int Map { get; set; } = 100;

        public bool InFreeRoam() => Roaming;

        public bool InputLocked() => Locked;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public FieldPose? ReadPose() => null;
    }
}
