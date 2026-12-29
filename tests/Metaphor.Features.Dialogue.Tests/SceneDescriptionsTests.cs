using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>Scene descriptions from the scene cards (#1563, ADR 0027, ADR 0031): the loader, the summary, the box
/// descriptions on the details key, and a movie's card and recap. Scenes, labels and text are made up.</summary>
[Trait("Category", "Unit")]
public sealed class SceneDescriptionsTests
{
    private const string Scene = "e90_001_001";
    private const string Movie = "e90_002_001";

    private const string EventCard = """
        {"schema": "scene-card-v2", "scene": "e90_001_001", "kind": "evt", "entries": [
          {"id": "box:2", "seq": 2, "type": "box", "label": "@MES_e90_001_001_002", "brief": "A lamp flickers."},
          {"id": "orientation", "seq": 1, "type": "orientation", "brief": "Dusk. <HERO_NAME> waits at a mill."},
          {"id": "box:4", "seq": 3, "type": "box", "label": "MES_e90_001_001_004", "brief": "Rain starts."},
          {"id": "box:2b", "seq": 3, "type": "box", "label": "MES_e90_001_001_002", "occurrence": 2, "brief": "The lamp dies."},
          {"id": "silent:1", "seq": 4, "type": "silent", "brief": "Not played yet."}]}
        """;

    private const string MovieCard = """
        {"scene": "e90_002_001", "kind": "movie", "entries": [
          {"type": "card", "brief": "A cliff over a grey sea.", "full": "Longer text."},
          {"type": "recap", "full": "<HERO_NAME> rides away."}]}
        """;

    private readonly RecordingAnnouncer automatic = new();
    private readonly RecordingAnnouncer onKey = new();
    private readonly DialogueHistory history = new();
    private readonly Messages messages = new();
    private string? hero = "Aster";
    private readonly SceneDescriptions descriptions;
    private int nothing;

    public SceneDescriptionsTests()
    {
        var cards = new Dictionary<string, SceneCard>(StringComparer.OrdinalIgnoreCase)
        {
            [Scene] = SceneCards.Parse(EventCard, "folder")!,
            [Movie] = SceneCards.Parse(MovieCard, "folder")!,
        };
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => hero);
        descriptions = new SceneDescriptions(cards, messages, text, automatic, onKey, history)
        {
            Nothing = () => nothing++,
        };
    }

    private void Compile(string scene) =>
        descriptions.Observe(new MessageFileCompiled($"event/{scene}.msg", 7, ""));

    private void Show(string label, string text = "Words.")
    {
        messages.Add(new GameMessage(label, null, text));
        descriptions.Observe(new LineRequested(0, label));
    }

    private static string Line(int n) => $"MES_{Scene}_{n:000}";

    [Fact]
    public void TheLoaderReadsTheFieldsInPlayOrder()
    {
        var card = SceneCards.Parse(EventCard, "folder")!;
        Assert.Equal(Scene, card.Scene);
        Assert.Equal(SceneKind.Event, card.Kind);
        Assert.Equal(["orientation", "box", "box", "box", "silent"], card.Entries.Select(entry => entry.Type));
        Assert.Equal(2, card.Entries[3].Occurrence);
        Assert.Equal("MES_e90_001_001_002", card.Entries[1].Label);
    }

    [Fact]
    public void TheLoaderToleratesMissingFields()
    {
        var card = SceneCards.Parse("""{"entries": [{"type": "card", "full": "Only full."}, {"type": "box"}, {}]}""", "e90_003_001")!;
        Assert.Equal("e90_003_001", card.Scene);
        Assert.Equal(SceneKind.Movie, card.Kind);
        Assert.Equal("Only full.", Assert.Single(card.Entries).Text);
        Assert.Empty(SceneCards.Parse("{}", "x")!.Entries);
        Assert.Null(SceneCards.Parse("[]", "x"));
    }

    [Fact]
    public void TheLoaderReadsAnEntrysIdAndASummarysRoom()
    {
        var card = SceneCards.Parse(
            """{"entries": [{"type": "orientation", "brief": "Dusk.", "id": "orientation", "room": 13.5}, {"type": "box", "brief": "A lamp.", "room": -1}]}""", "x")!;
        Assert.Equal(("orientation", 13.5), (card.Entries[0].Id, card.Entries[0].Room));
        Assert.Equal((null, null), (card.Entries[1].Id, card.Entries[1].Room));
    }

    [Fact]
    public void TheLoaderReadsEachSceneFolderAndReportsABadFile()
    {
        var folder = Directory.CreateTempSubdirectory("scene-cards-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, Scene));
            File.WriteAllText(Path.Combine(folder, Scene, SceneCards.FileName), EventCard);
            Directory.CreateDirectory(Path.Combine(folder, "broken"));
            File.WriteAllText(Path.Combine(folder, "broken", SceneCards.FileName), "{ not json");
            List<string> problems = [];

            var cards = SceneCards.Load(folder, problems.Add);

            Assert.Equal([Scene], cards.Keys);
            Assert.StartsWith("broken/", Assert.Single(problems), StringComparison.Ordinal);
            Assert.Empty(SceneCards.Load(Path.Combine(folder, "missing"), problems.Add));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TheSummaryQueuesBehindTheFirstUnvoicedLineWithTheHeroNamed()
    {
        Compile(Scene);
        Show(Line(1));

        var said = Assert.Single(automatic.Said);
        Assert.Equal(new Announcement("Dusk. Aster waits at a mill.", Interrupt: false), said);
        Assert.Equal("Dusk. Aster waits at a mill.", history.Latest);
        Show(Line(3));
        Assert.Single(automatic.Said);
    }

    [Fact]
    public void WithNoNameTheSummarySaysTheProtagonist()
    {
        hero = null;
        Compile(Scene);
        Show(Line(1));

        Assert.Equal("Dusk. The protagonist waits at a mill.", Assert.Single(automatic.Said).Text);
    }

    [Fact]
    public void NothingIsSaidOverAVoicedLineAndTheKeyReadsTheSummary()
    {
        Compile(Scene);
        Show(Line(1), """<VOICE "v_e90_001_001_001">Words.""");

        Assert.Empty(automatic.Said);
        descriptions.Details();
        Assert.Equal(new Announcement("Dusk. Aster waits at a mill.", Interrupt: true), Assert.Single(onKey.Said));
    }

    [Fact]
    public void TheKeyReadsTheBoxDescriptionInEffectUntilTheNext()
    {
        Compile(Scene);
        Show(Line(1));
        Show(Line(2));
        Show(Line(3));
        descriptions.Details();
        descriptions.Details();
        Show(Line(4));
        descriptions.Details();

        Assert.Equal(
            ["A lamp flickers.", "A lamp flickers.", "Rain starts."], onKey.Said.Select(said => said.Text));
    }

    [Fact]
    public void ARequestAndItsShowingAreOneBoxAndASecondShowingStartsItsOwnDescription()
    {
        Compile(Scene);
        Show(Line(2));
        descriptions.Observe(new LineShown(0, Line(2)));
        descriptions.Details();
        Show(Line(3));
        descriptions.Observe(new LineShown(0, Line(3)));
        // The line shown again, by the window alone: its second showing.
        descriptions.Observe(new LineShown(0, Line(2)));
        descriptions.Details();

        Assert.Equal(
            ["A lamp flickers.", "The lamp dies."], onKey.Said.Select(said => said.Text));
        Assert.Single(automatic.Said);
    }

    [Fact]
    public void AnEventFileWithNoCardEndsTheScene()
    {
        Compile(Scene);
        Show(Line(1));
        Show(Line(2));
        Compile("e90_009_001");
        descriptions.Details();

        Assert.Empty(onKey.Said);
        Assert.Equal(1, nothing);
    }

    [Fact]
    public void OffTheKeySaysNothingAndKeepsTheSummaryUnheard()
    {
        var on = false;
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => hero);
        var gated = new SceneDescriptions(
            new Dictionary<string, SceneCard> { [Scene] = SceneCards.Parse(EventCard, "x")! }, messages, text,
            automatic, onKey, history)
        {
            On = () => on,
        };
        gated.Observe(new MessageFileCompiled($"event/{Scene}.msg", 7, ""));
        gated.Details();
        Assert.Empty(onKey.Said);

        on = true;
        gated.Details();
        Assert.Equal("Dusk. Aster waits at a mill.", Assert.Single(onKey.Said).Text);
    }

    [Fact]
    public void TheKeyReadsAnUnheardSummaryBeforeTheBox()
    {
        Compile(Scene);
        Show(Line(2), """<VOICE "v_e90_001_001_002">Words.""");
        descriptions.Details();

        Assert.Equal("Dusk. Aster waits at a mill. A lamp flickers.", Assert.Single(onKey.Said).Text);
    }

    [Fact]
    public void LinesFromAnotherFileAndScenesWithNoCardChangeNothing()
    {
        Compile("e90_009_001");
        Show(Line(1));
        descriptions.Details();
        Assert.Empty(automatic.Said);
        Assert.Empty(onKey.Said);
        Assert.Equal(1, nothing);

        Compile(Scene);
        Show("MES_FOLLOWER_001");
        Assert.Empty(automatic.Said);
    }

    [Fact]
    public void AMovieSaysItsCardWhenItsFileCompilesAndItsRecapOnTheKeyAfter()
    {
        hero = null;
        Compile(Movie);
        Assert.Equal(new Announcement("A cliff over a grey sea.", Interrupt: false), Assert.Single(automatic.Said));

        // A line from the box still open as the movie's file compiles isn't the movie's end.
        Show("MES_e90_001_001_009");
        descriptions.Details();
        Compile("e90_003_001");
        Show("MES_e90_003_001_001");
        descriptions.Details();
        Assert.Equal(
            ["A cliff over a grey sea.", "The protagonist rides away."], onKey.Said.Select(said => said.Text));
    }

    // #2160, the maintainer's decision of 2026-12-18: a movie described at its cues has no card said, since the card
    // sums up the whole movie, ending included; the details key reads the cue reached last, then the recap once over.
    [Fact]
    public void ASkippedMovieCardIsNeverSaidAndTheKeyReadsTheLastCueThenTheRecap()
    {
        hero = null;
        var cards = new Dictionary<string, SceneCard> { [Movie] = SceneCards.Parse(MovieCard, "x")! };
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => hero);
        var skipped = new SceneDescriptions(cards, messages, text, automatic, onKey, history)
        {
            MovieCardSkipped = card => card.Scene == Movie,
            Nothing = () => nothing++,
        };

        skipped.Observe(new MessageFileCompiled($"event/{Movie}.msg", 7, ""));
        Assert.Empty(automatic.Said);
        skipped.Details();
        Assert.Empty(onKey.Said);
        Assert.Equal(1, nothing);

        skipped.Cue(Movie, new SceneEntry("cue", "A ship turns.", At: 12));
        Assert.Equal(new Announcement("A ship turns.", Interrupt: true), Assert.Single(automatic.Said));
        skipped.Details();
        Assert.Equal("A ship turns.", onKey.Said[^1].Text);

        skipped.Observe(new MessageFileCompiled("event/e90_003_001.msg", 7, ""));
        messages.Add(new GameMessage("MES_e90_003_001_001", null, "Words."));
        skipped.Observe(new LineRequested(0, "MES_e90_003_001_001"));
        skipped.Details();
        Assert.Equal("The protagonist rides away.", onKey.Said[^1].Text);
        Assert.DoesNotContain(onKey.Said.Concat(automatic.Said), said => said.Text.Contains("cliff"));
    }

    [Fact]
    public void OffNothingIsSaidAndTheNameIsNotRead()
    {
        var reads = 0;
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () =>
        {
            reads++;
            return "Aster";
        });
        var off = new SceneDescriptions(
            new Dictionary<string, SceneCard> { [Movie] = SceneCards.Parse(MovieCard, "x")! }, messages, text,
            automatic, onKey, history)
        {
            On = () => false,
        };
        off.Observe(new MessageFileCompiled($"event/{Movie}.msg", 7, ""));

        Assert.Empty(automatic.Said);
        Assert.Equal(0, reads);
    }

    [Fact]
    public void TheDetailsKeyReadsOnlyWithTheWindowOpenAndIsHiddenThen()
    {
        var presses = 0;
        var key = new SceneDescriptionKey(() => SceneDescriptionBindings.Default, () => presses++);
        const int F = 0x72;

        key.Keys([F]);
        key.Keys([]);
        Assert.Equal(0, presses);

        key.WindowRead(0x1234);
        Assert.Empty(key.Keys([F]));
        key.Keys([]);
        Assert.Equal(0, key.Pad(0, SceneDescriptionBindings.Default.Buttons, made: true));
        key.Pad(0, 0, made: true);
        Assert.Equal(2, presses);
    }

    // #2519: silence left the player guessing whether the press was heard.
    [Fact]
    public void APressInASceneWithNothingToReadIsAnsweredAndOneInTheFieldIsTheGames()
    {
        var (reads, nothings, left, scene, described) = (0, 0, 0, true, false);
        var key = new SceneDescriptionKey(() => SceneDescriptionBindings.Default, () => reads++)
        {
            InScene = _ => described,
            InAnyScene = _ => scene,
            Nothing = () => nothings++,
            LeftToGame = () => left++,
        };
        var r3 = SceneDescriptionBindings.Default.Buttons;
        void Press(int reachesTheGame)
        {
            Assert.Equal(reachesTheGame, key.Pad(0, r3, made: true));
            Assert.Equal(reachesTheGame, key.Pad(0, r3, made: true));
            key.Pad(0, 0, made: true);
        }

        Press(r3);
        Assert.Equal((0, 1, 0), (reads, nothings, left));
        described = true;
        Press(0);
        Assert.Equal((1, 1, 0), (reads, nothings, left));
        (scene, described) = (false, false);
        Press(r3);
        Assert.Equal((1, 1, 1), (reads, nothings, left));
    }

    [Fact]
    public void AnyScenePlayingCoversScenesWithNoCardAndMoviesAndCountsTheirLinesAndCues()
    {
        Assert.Null(descriptions.AnyPlaying);
        descriptions.Observe(new MessageFileCompiled("message/system.msg", 1, ""));
        Assert.Null(descriptions.AnyPlaying);

        Compile("e90_009_001");
        Assert.Equal(new DescribedScene(1, 0), descriptions.AnyPlaying);
        Assert.Null(descriptions.Playing);
        Show("MES_e90_009_001_001");
        Assert.Equal(new DescribedScene(1, 1), descriptions.AnyPlaying);

        Compile(Movie);
        descriptions.Cue(Movie, new SceneEntry("cue", "A gull lands.", At: 3));
        Assert.Equal(new DescribedScene(2, 1), descriptions.AnyPlaying);
    }

    // #1018: while a movie waits at a cue there is no dialogue window, and the key still works and is hidden.
    [Fact]
    public void TheDetailsKeyAlsoWorksWhereItIsActiveElsewhere()
    {
        var presses = 0;
        var holding = false;
        var key = new SceneDescriptionKey(() => SceneDescriptionBindings.Default, () => presses++)
        {
            AlsoActive = () => holding,
        };
        const int F = 0x72;

        Assert.Equal([F], key.Keys([F]));
        key.Keys([]);
        holding = true;
        Assert.Empty(key.Keys([F]));
        key.Keys([]);
        Assert.Equal(0, key.Pad(0, SceneDescriptionBindings.Default.Buttons, made: true));

        Assert.Equal(2, presses);
    }

    [Fact]
    public void AMovieCueIsSaidAtOnceAndKeptInTheHistory()
    {
        var cue = new SceneEntry("cue", "<HERO_NAME> looks up.", At: 3);

        descriptions.Cue(Movie, cue);

        var said = Assert.Single(automatic.Said);
        Assert.Equal("Aster looks up.", said.Text);
        Assert.True(said.Interrupt);
        Assert.Equal("Aster looks up.", history.Latest);
    }

    // #2489: a detail is said because the player pressed the key, so it skips the automatic speech switch.
    [Fact]
    public void ADetailCueIsSaidAsTheKeysReading()
    {
        descriptions.Cue(Movie, new SceneEntry("cue", "A gull lands.", At: 3, Detail: true));

        Assert.Empty(automatic.Said);
        Assert.Equal("A gull lands.", Assert.Single(onKey.Said).Text);
    }

    private sealed class Messages : IMessageLookup
    {
        private readonly Dictionary<string, GameMessage> byLabel = new(StringComparer.Ordinal);

        public void Add(GameMessage message) => byLabel[message.Label] = message;

        public GameMessage? Find(string label) => byLabel.GetValueOrDefault(label);

        // The tests hash a label as itself.
        public GameMessage? FindByLabelHash(string labelHash) => byLabel.GetValueOrDefault(labelHash);
    }

    // #2407: period, the details key's second key.
    [Fact]
    public void PeriodIsTheDetailsKeysSecondKey()
    {
        var presses = 0;
        var key = new SceneDescriptionKey(() => SceneDescriptionBindings.Default, () => presses++);
        key.WindowRead(0x1234);

        Assert.Empty(key.Keys([0xBE]));

        Assert.Equal(1, presses);
    }
}
