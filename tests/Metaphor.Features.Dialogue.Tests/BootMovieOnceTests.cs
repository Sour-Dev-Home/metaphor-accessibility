using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The boot movie is described once ever (#2160): its first title showing is described and remembered, later
/// title showings play untouched, and a showing once a game has started keeps its description. Text is made up.
/// </summary>
[Trait("Category", "Unit")]
public sealed class BootMovieOnceTests
{
    private const string Boot = BootMovieOnce.Scene;
    private const string BootCard = """
        {"scene": "e01_001_001", "kind": "movie", "entries": [
          {"type": "card", "brief": "A dark hall."},
          {"type": "cue", "at": 8, "brief": "A door opens."}]}
        """;

    private bool on = true;
    private bool hasCard = true;
    private bool described;
    private int remembered;
    private readonly BootMovieOnce boot;
    private readonly RecordingAnnouncer automatic = new();
    private readonly SceneDescriptions descriptions;
    private readonly MovieCuePause pause = new(() => true, () => 0, holdLimitMilliseconds: 60_000);
    private readonly MovieCueDescriptions cues;

    public BootMovieOnceTests()
    {
        boot = new BootMovieOnce(() => on, () => hasCard, () => described, () =>
        {
            remembered++;
            described = true;
        });
        var cards = new Dictionary<string, SceneCard>(StringComparer.OrdinalIgnoreCase)
        {
            [Boot] = SceneCards.Parse(BootCard, "folder")!,
        };
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => null);
        descriptions = new SceneDescriptions(cards, new NoMessages(), text, automatic, new RecordingAnnouncer(), new())
        {
            Untouched = boot.Untouched,
        };
        cues = new MovieCueDescriptions(cards, pause, (_, _) => { }) { Untouched = boot.Untouched };
    }

    private static MessageFileCompiled File(string scene) => new($"EN/message/event/{scene}.msg", 7, "");

    private MessageFileCompiled Compile(string scene)
    {
        var file = File(scene);
        boot.Observe(file);
        descriptions.Observe(file);
        cues.Observe(file);
        return file;
    }

    [Fact]
    public void TheFirstBootShowingIsDescribedAndRemembered()
    {
        Compile(Boot);

        Assert.Equal(["A dark hall."], automatic.Said.Select(said => said.Text));
        Assert.True(pause.Wanted);
        Assert.Equal(1, remembered);
    }

    // #2160, 2026-12-18: with the cue pauses deciding the card, the first showing says no card; its first hold is its
    // first cue, where the cue (and the wiring's one-time hold tip, said with it) comes; it is still remembered.
    [Fact]
    public void TheFirstBootShowingWithItsCardSkippedFirstWaitsAtItsCueAndIsRemembered()
    {
        var cards = new Dictionary<string, SceneCard>(StringComparer.OrdinalIgnoreCase)
        {
            [Boot] = SceneCards.Parse(BootCard, "folder")!,
        };
        var reached = new List<string>();
        var cuePause = new MovieCuePause(() => true, () => 0, holdLimitMilliseconds: 60_000);
        var skippedCues = new MovieCueDescriptions(cards, cuePause, (_, entry) => reached.Add(entry.Text))
        {
            Untouched = boot.Untouched,
        };
        var text = new DescriptionText(new TextCleaner(GameNames.Rules, _ => null), () => null);
        var skipped = new SceneDescriptions(cards, new NoMessages(), text, automatic, new RecordingAnnouncer(), new())
        {
            Untouched = boot.Untouched,
            MovieCardSkipped = skippedCues.CardSkipped,
        };
        var file = File(Boot);
        cuePause.Played(6);

        boot.Observe(file);
        skipped.Observe(file);
        skippedCues.Observe(file);

        Assert.Empty(automatic.Said);
        Assert.Equal(1, remembered);
        Assert.Equal(MovieCueAction.None, cuePause.Frame(6, 0.0));
        Assert.Empty(reached);
        Assert.Equal(MovieCueAction.Pause, cuePause.Frame(6, 8.0));
        Assert.Equal(["A door opens."], reached);
    }

    [Fact]
    public void ABootShowingAfterThatPlaysUntouched()
    {
        described = true;

        var file = Compile(Boot);

        Assert.True(boot.Untouched(file));
        Assert.Empty(automatic.Said);
        Assert.False(pause.Wanted);
        Assert.Equal(0, remembered);
    }

    [Fact]
    public void TheTitleSittingIdleReplaysItUntouchedTheSameLaunch()
    {
        Compile(Boot);
        Compile("e00_001_002");
        Compile(Boot);

        Assert.Single(automatic.Said);
        Assert.False(pause.Wanted);
        Assert.Equal(1, remembered);
    }

    [Fact]
    public void OnceAGameHasStartedItKeepsItsFullDescription()
    {
        described = true;
        Compile("e00_002_001");

        var file = Compile(Boot);

        Assert.False(boot.Untouched(file));
        Assert.Equal(["A dark hall."], automatic.Said.Select(said => said.Text));
        Assert.True(pause.Wanted);
    }

    [Fact]
    public void ReturningToTheTitleMakesItABootShowingAgain()
    {
        described = true;
        Compile("e00_002_001");

        boot.Played(new LayoutAnimation(TitleReturn.Layout, 4590));
        var file = Compile(Boot);

        Assert.True(boot.Untouched(file));
    }

    [Fact]
    public void WithTheDescriptionsOffNothingIsRemembered()
    {
        on = false;

        var file = File(Boot);
        boot.Observe(file);

        Assert.Equal(0, remembered);
        Assert.False(boot.Untouched(file));
    }

    [Fact]
    public void WithNoCardForTheBootMovieNothingIsRemembered()
    {
        hasCard = false;

        boot.Observe(File(Boot));

        Assert.Equal(0, remembered);
    }

    // The descriptions may hear a compile before the boot movie does: the first ask decides it for all.
    [Fact]
    public void TheDescriptionsAskingFirstGetTheSameAnswer()
    {
        described = true;
        var file = File(Boot);

        descriptions.Observe(file);
        cues.Observe(file);
        boot.Observe(file);

        Assert.Empty(automatic.Said);
        Assert.False(pause.Wanted);
        Assert.True(boot.Untouched(file));
    }

    private sealed class NoMessages : IMessageLookup
    {
        public GameMessage? Find(string label) => null;

        public GameMessage? FindByLabelHash(string labelHash) => null;
    }
}
