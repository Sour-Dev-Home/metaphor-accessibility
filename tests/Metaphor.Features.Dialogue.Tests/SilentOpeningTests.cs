using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>An essential summary said by itself in a scene's silent opening (#2495), never over a voice (ADR 0031).
/// Scenes, labels and text are made up.</summary>
[Trait("Category", "Unit")]
public sealed class SilentOpeningTests
{
    private const string Scene = "e90_001_001";
    private const string Summary = "Dusk at a mill."; // 15 characters: 0.9 s, and 1 s of margin.
    private const string Voiced = """<VOICE "v_e90_001_001_001">Words.""";

    private readonly RecordingAnnouncer said = new();
    private readonly RecordingAnnouncer onKey = new();
    private readonly List<string> probe = [];
    private readonly Messages messages = new();
    private readonly StoppableAnnouncer stoppable;
    private int stops;
    private int tips;
    private long now;
    private bool voice;

    public SilentOpeningTests() => stoppable = new StoppableAnnouncer(said, () => stops++);

    private SceneDescriptions Descriptions(string room, bool on = true)
    {
        var cards = new Dictionary<string, SceneCard>(StringComparer.OrdinalIgnoreCase)
        {
            [Scene] = SceneCards.Parse(
                $$"""
                {"scene": "{{Scene}}", "kind": "evt", "entries": [
                  {"type": "orientation", "brief": "{{Summary}}"{{room}}},
                  {"type": "box", "label": "MES_{{Scene}}_002", "brief": "A lamp flickers."}]}
                """, "x")!,
        };
        var source = stoppable.Source();
        return new SceneDescriptions(
            cards, messages, new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => null), stoppable, onKey,
            new DialogueHistory())
        {
            On = () => on,
            TipMayFollow = () => tips++,
            Opening = new SilentOpening(() => now, () => voice, source.Through(stoppable), () =>
            {
                source.Shown();
                source.StopSpeaking();
            })
            {
                Probe = probe.Add,
            },
        };
    }

    private static void Compile(SceneDescriptions scene, string name = Scene) =>
        scene.Observe(new MessageFileCompiled($"event/{name}.msg", 7, ""));

    private void Show(SceneDescriptions scene, int line, string text)
    {
        var label = $"MES_{Scene}_{line:000}";
        messages.Add(new GameMessage(label, null, text));
        scene.Observe(new LineShown(0, label));
    }

    [Fact]
    public void ASummaryThatFitsTheSilenceIsSaidAsTheSceneOpensAndNotAgain()
    {
        var scene = Descriptions(""", "room": 1.9""");
        Compile(scene);

        Assert.Equal([new Announcement(Summary, Interrupt: false)], said.Said);
        Assert.Equal(0, tips); // A tip would run on into the first voice.
        now = 1_900;
        scene.Poll();
        Show(scene, 1, "Words.");
        Assert.Single(said.Said);
        Assert.Equal(1, stops); // A slower screen reader may still be on it.
        scene.Details();
        Assert.Equal(Summary, Assert.Single(onKey.Said).Text);
        Assert.Equal(1, tips);
        Assert.Equal([$"scene-opening scene={Scene} summary=said"], probe);
    }

    // The quiet choices: the silence is too short, the card doesn't say how long it is, or the summary is a detail.
    [Theory]
    [InlineData(""", "room": 1.8""")]
    [InlineData("")]
    [InlineData(""", "room": 30, "importance": "detail" """)]
    public void OtherwiseItWaitsForTheFirstUnvoicedLineAsBefore(string room)
    {
        var scene = Descriptions(room);
        Compile(scene);
        now = 500;
        scene.Poll();
        Assert.Empty(said.Said);

        Show(scene, 1, Voiced);
        Assert.Empty(said.Said);
        Show(scene, 2, "Words.");
        Assert.Equal(Summary, Assert.Single(said.Said).Text);
    }

    [Fact]
    public void AVoiceStillPlayingDelaysItAndPastTheSilenceItStaysQuiet()
    {
        voice = true;
        var scene = Descriptions(""", "room": 3""");
        Compile(scene);
        now = 1_000;
        scene.Poll();
        Assert.Empty(said.Said);
        voice = false;
        scene.Poll();
        Assert.Single(said.Said);

        voice = true;
        Compile(scene);
        now += 1_101; // Started now, it would end after the silence.
        voice = false;
        scene.Poll();
        Assert.Single(said.Said);
        Assert.Equal($"scene-opening scene={Scene} summary=voice", probe[^1]);
    }

    [Fact]
    public void ALineThatComesEarlyStopsItAndTheKeyStillReadsIt()
    {
        var scene = Descriptions(""", "room": 14""");
        Compile(scene);
        now = 400;
        Show(scene, 2, Voiced);

        Assert.Equal(1, stops);
        Assert.Equal($"scene-opening scene={Scene} summary=cut", probe[^1]);
        // Not said again by itself, but the key owes it.
        Show(scene, 3, "Words.");
        Assert.Single(said.Said);
        scene.Details();
        scene.Details();
        Assert.Equal([$"{Summary} A lamp flickers.", "A lamp flickers."], onKey.Said.Select(line => line.Text));
    }

    // A line the mod has no message for may still be voiced.
    [Fact]
    public void AnUnknownLineOrAVoiceWithNoLineStopsItToo()
    {
        var scene = Descriptions(""", "room": 14""");
        Compile(scene);
        scene.Observe(new LineShown(0, "unknown"));
        Assert.Equal(1, stops);

        Compile(scene);
        voice = true;
        scene.Poll();
        Assert.Equal(2, stops);
    }

    [Fact]
    public void AnotherSceneStopsItButALineLaterSaidByOthersIsNeverCut()
    {
        var scene = Descriptions(""", "room": 14""");
        Compile(scene);
        Compile(scene, "e90_005_001");
        Assert.Equal(1, stops);

        Compile(scene);
        stoppable.Announce(new Announcement("Something else", Interrupt: true));
        Show(scene, 1, Voiced);
        Assert.Equal(1, stops);
    }

    [Fact]
    public void WhatThePlayerAskedForIsNotStoppedAndNotRepeated()
    {
        voice = true;
        var scene = Descriptions(""", "room": 14""");
        Compile(scene);
        scene.Details();
        voice = false;
        scene.Poll();
        Show(scene, 1, Voiced);

        Assert.Empty(said.Said);
        Assert.Equal(0, stops);
        Assert.Single(onKey.Said);
    }

    [Fact]
    public void OffNothingIsSaid()
    {
        var scene = Descriptions(""", "room": 14""", on: false);
        Compile(scene);
        scene.Poll();
        Assert.Empty(said.Said);
    }

    private sealed class Messages : IMessageLookup
    {
        private readonly Dictionary<string, GameMessage> byLabel = new(StringComparer.Ordinal);

        public void Add(GameMessage message) => byLabel[message.Label] = message;

        public GameMessage? Find(string label) => byLabel.GetValueOrDefault(label);

        public GameMessage? FindByLabelHash(string labelHash) => byLabel.GetValueOrDefault(labelHash);
    }
}
