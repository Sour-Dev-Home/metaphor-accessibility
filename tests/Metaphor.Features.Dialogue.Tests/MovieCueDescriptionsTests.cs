using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>Movie cue pauses (#1018): a movie card's <c>cue</c> entries, with their times, arm the cue pause as the
/// movie's file compiles, and each cue reached is said. Scenes and text are made up.</summary>
[Trait("Category", "Unit")]
public sealed class MovieCueDescriptionsTests
{
    private const string Movie = "e90_002_001";
    private const string MovieCard = """
        {"scene": "e90_002_001", "kind": "movie", "entries": [
          {"type": "card", "brief": "A cliff over a grey sea."},
          {"type": "cue", "at": 42.5, "brief": "Lightning."},
          {"type": "cue", "at": 12, "brief": "A ship turns."},
          {"type": "cue", "brief": "No time, never played."},
          {"type": "cue", "at": -1, "brief": "A bad time, never played."}]}
        """;

    private readonly MovieCuePause pause = new(() => true, () => 0, holdLimitMilliseconds: 60_000);
    private readonly List<(string Scene, string Text)> said = [];
    private readonly MovieCueDescriptions cues;

    public MovieCueDescriptionsTests()
    {
        var cards = new Dictionary<string, SceneCard>(StringComparer.OrdinalIgnoreCase)
        {
            [Movie] = SceneCards.Parse(MovieCard, "folder")!,
            ["e90_001_001"] = SceneCards.Parse("""{"kind": "evt", "entries": [{"type": "cue", "at": 1, "brief": "x"}]}""", "e90_001_001")!,
        };
        cues = new MovieCueDescriptions(cards, pause, (scene, entry) => said.Add((scene, entry.Text)));
    }

    private void Compile(string path) => cues.Observe(new MessageFileCompiled(path, 7, ""));

    [Fact]
    public void AMovieCardsCuesAreItsTimedCueEntriesEarliestFirst()
    {
        var card = SceneCards.Parse(MovieCard, "folder")!;

        Assert.Equal([12.0, 42.5], card.Cues.Select(cue => cue.At!.Value));
        Assert.Equal(["A ship turns.", "Lightning."], card.Cues.Select(cue => cue.Text));
        Assert.Null(card.Card!.At);
    }

    [Fact]
    public void AnInEngineCardHasNoCues() =>
        Assert.Empty(SceneCards.Parse("""{"kind": "evt", "entries": [{"type": "cue", "at": 1, "brief": "x"}]}""", "x")!.Cues);

    [Fact]
    public void TheMoviesFileArmsItsCuesAndEachIsSaidAsItIsReached()
    {
        Compile($"event/{Movie}.msg");

        Assert.Equal(MovieCueAction.None, pause.Frame(3, 11.9));
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 12.0));
        Assert.Equal([(Movie, "A ship turns.")], said);
        pause.Continue();
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 12.0));
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 42.5));
        Assert.Equal((Movie, "Lightning."), said[^1]);
        pause.Continue();
        pause.Frame(3, 42.5);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 500));
    }

    // #2489, the maintainer's decision of 2026-12-22: only an essential cue pauses by itself. An older card has no
    // importance, and a value the mod doesn't know loses nothing.
    [Theory]
    [InlineData("\"importance\": \"essential\",", true)]
    [InlineData("\"importance\": \"detail\",", false)]
    [InlineData("\"importance\": \"other\",", true)]
    [InlineData("\"importance\": 3,", true)]
    [InlineData("", true)]
    public void OnlyADetailCueDoesNotPauseTheMovie(string importance, bool pauses)
    {
        var card = SceneCards.Parse(
            $$"""{"kind": "movie", "entries": [{"type": "cue", "at": 5, {{importance}} "brief": "A gull lands."}]}""", Movie)!;
        var one = new MovieCueDescriptions(
            new Dictionary<string, SceneCard> { [Movie] = card }, pause, (scene, entry) => said.Add((scene, entry.Text)));
        one.Observe(new MessageFileCompiled($"event/{Movie}.msg", 7, ""));

        Assert.Equal(pauses ? MovieCueAction.Pause : MovieCueAction.None, pause.Frame(3, 5.0));
        Assert.Equal(pauses ? 1 : 0, said.Count);
        Assert.Equal(!pauses, pause.AskMinor());
        if (!pauses)
        {
            Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 5.1));
            Assert.Equal([(Movie, "A gull lands.")], said);
        }
    }

    // #2160, the maintainer's decision of 2026-12-18: a movie with cues has no card before it and no hold at its start;
    // it plays, and the first hold is its first cue.
    [Fact]
    public void AMovieWithCuesPlaysFromItsStartAndFirstWaitsAtItsFirstCue()
    {
        pause.Played(8);
        Compile($"event/{Movie}.msg");

        Assert.True(cues.CardSkipped(SceneCards.Parse(MovieCard, "folder")!));
        Assert.Equal(MovieCueAction.None, pause.Frame(8, 0.0));
        Assert.Equal(MovieCueAction.None, pause.Frame(8, 11.9));
        Assert.Empty(said);
        Assert.Equal(MovieCueAction.Pause, pause.Frame(8, 12.0));
        Assert.Equal([(Movie, "A ship turns.")], said);
    }

    [Fact]
    public void WithTheCuePausesOffTheCardIsNotSkipped()
    {
        var on = true;
        var cards = new Dictionary<string, SceneCard> { [Movie] = SceneCards.Parse(MovieCard, "folder")! };
        var offCues = new MovieCueDescriptions(cards, new MovieCuePause(() => on, () => 0, 60_000), (_, _) => { });

        on = false;

        Assert.False(offCues.CardSkipped(cards[Movie]));
    }

    // The card sums up the whole movie, ending included (#2160), whatever its cues' importance.
    [Fact]
    public void AMovieWithOnlyDetailCuesHasNoCardEither() =>
        Assert.True(cues.CardSkipped(SceneCards.Parse(
            """{"kind": "movie", "entries": [{"type": "cue", "at": 5, "importance": "detail", "brief": "A gull."}]}""", "x")!));

    [Fact]
    public void AMovieWithNoCuesKeepsItsCard() =>
        Assert.False(cues.CardSkipped(SceneCards.Parse(
            """{"scene": "e90_004_001", "kind": "movie", "entries": [{"type": "card", "brief": "A road."}]}""", "x")!));

    [Fact]
    public void AnotherEventFileDropsTheCues()
    {
        Compile($"event/{Movie}.msg");
        Compile("event/e90_009_001.msg");

        Assert.False(pause.Wanted);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 50));
        Assert.Empty(said);
    }

    [Fact]
    public void AnInEngineScenesFileDropsTheCuesToo()
    {
        Compile($"event/{Movie}.msg");
        Compile("event/e90_001_001.msg");

        Assert.False(pause.Wanted);
    }

    [Fact]
    public void AFileOutsideEventsChangesNothing()
    {
        Compile($"event/{Movie}.msg");
        Compile("ui/menu.msg");

        Assert.True(pause.Wanted);
    }
}
