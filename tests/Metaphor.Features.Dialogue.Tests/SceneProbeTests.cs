using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The scene descriptions' capture probe (#1019) and what they tell the flag key (#1021): ids, line indexes
/// and anchors as a scene plays. Scenes, labels and text are made up.</summary>
[Trait("Category", "Unit")]
public sealed class SceneProbeTests
{
    private const string EventCard = """
        {"scene": "e90_001_001", "kind": "evt", "entries": [
          {"type": "orientation", "brief": "Dusk at a mill."},
          {"type": "box", "label": "@MES_e90_001_001_002", "brief": "A lamp flickers."},
          {"type": "box", "label": "MES_e90_001_001_002", "occurrence": 2, "brief": "The lamp dies."}]}
        """;

    private const string MovieCard = """
        {"scene": "e90_002_001m", "kind": "movie", "entries": [
          {"type": "card", "brief": "A cliff."}, {"type": "recap", "brief": "They ride away."}]}
        """;

    private readonly List<string> probe = [];
    private readonly List<(string Scene, string Anchors)> said = [];
    private readonly Messages messages = new();
    private readonly SceneDescriptions descriptions;

    public SceneProbeTests()
    {
        var cards = new Dictionary<string, SceneCard>(StringComparer.OrdinalIgnoreCase)
        {
            ["e90_001_001"] = SceneCards.Parse(EventCard, "x")!,
            ["e90_002_001m"] = SceneCards.Parse(MovieCard, "x")!,
        };
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => null);
        descriptions = new SceneDescriptions(
            cards, messages, text, new RecordingAnnouncer(), new RecordingAnnouncer(), new DialogueHistory())
        {
            Probe = probe.Add,
            Said = (scene, entries) => said.Add((scene, string.Join(',', entries.Select(SceneProbe.Anchor)))),
        };
    }

    private void Compile(string scene) => descriptions.Observe(new MessageFileCompiled($"event/{scene}.msg", 7, ""));

    private void Show(string label)
    {
        messages.Add(new GameMessage(label, null, "Words."));
        descriptions.Observe(new LineRequested(0, label));
    }

    [Fact]
    public void AnInEngineSceneLogsItsCardThenEachLineWithTheAnchorItFires()
    {
        Compile("e90_001_001");
        Show("MES_e90_001_001_001");
        Show("MES_e90_001_001_002");
        Show("MES_e90_001_001_002");
        Show("MES_e90_009_001_001");

        Assert.Equal(
            [
                "scene-card scene=e90_001_001 kind=evt anchors=orientation,box:MES_e90_001_001_002:1,box:MES_e90_001_001_002:2",
                "scene-line scene=e90_001_001 line=001 showing=1 anchor=-",
                "scene-line scene=e90_001_001 line=002 showing=1 anchor=box:MES_e90_001_001_002:1",
                "scene-line scene=e90_001_001 line=002 showing=2 anchor=box:MES_e90_001_001_002:2",
            ],
            probe);
    }

    [Fact]
    public void AnEventSceneWithNoCardStillLogsItsFileSoACoverageGapShowsInAPlayThrough()
    {
        Compile("e90_777_001");
        descriptions.Observe(new MessageFileCompiled("common/f01_001.msg", 7, ""));
        Compile("e90_001_001");

        Assert.Equal(
            ["scene-file scene=e90_777_001 card=none", "scene-card scene=e90_001_001 kind=evt anchors=orientation,box:MES_e90_001_001_002:1,box:MES_e90_001_001_002:2"],
            probe);
    }

    [Fact]
    public void AMovieLogsItsCardAndItsEnd()
    {
        Compile("e90_002_001m");
        Compile("f01_001");
        Show("MES_f01_001_003");

        Assert.Equal(
            ["scene-card scene=e90_002_001m kind=movie anchors=card,recap", "scene-file scene=f01_001 card=none", "scene-movie-over scene=e90_002_001m anchor=recap"],
            probe);
    }

    [Fact]
    public void EachDescriptionSaidIsToldWithItsSceneAndAnchors()
    {
        Compile("e90_001_001");
        Show("MES_e90_001_001_001");
        Show("MES_e90_001_001_002");
        descriptions.Details();
        Compile("e90_002_001m");

        Assert.Equal(
            [("e90_001_001", "orientation"), ("e90_001_001", "box:MES_e90_001_001_002:1"), ("e90_002_001m", "card")],
            said);
    }

    [Fact]
    public void DescriptionsOffTellTheFlagKeyNothing()
    {
        var cards = new Dictionary<string, SceneCard> { ["e90_002_001m"] = SceneCards.Parse(MovieCard, "x")! };
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => null);
        var off = new SceneDescriptions(
            cards, messages, text, new RecordingAnnouncer(), new RecordingAnnouncer(), new DialogueHistory())
        {
            On = () => false,
            Said = (scene, _) => said.Add((scene, "")),
        };

        off.Observe(new MessageFileCompiled("event/e90_002_001m.msg", 7, ""));

        Assert.Empty(said);
    }

    [Theory]
    [InlineData("MES_e01_007_001_005", "005")]
    [InlineData("MES_E01_007_001_005_1", "005_1")]
    [InlineData("MES_e01_007_001", "-")]
    [InlineData("MES_e02_001_001_001", "-")]
    public void TheLineIndexIsWhatTheLabelHoldsAfterTheScene(string label, string index) =>
        Assert.Equal(index, SceneProbe.LineIndex("e01_007_001", label));

    private sealed class Messages : IMessageLookup
    {
        private readonly Dictionary<string, GameMessage> byLabel = new(StringComparer.Ordinal);

        public void Add(GameMessage message) => byLabel[message.Label] = message;

        public GameMessage? Find(string label) => byLabel.GetValueOrDefault(label);

        public GameMessage? FindByLabelHash(string labelHash) => byLabel.GetValueOrDefault(labelHash);
    }
}
