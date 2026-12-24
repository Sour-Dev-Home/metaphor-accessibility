using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Features.Dialogue;

namespace Metaphor.Settings.Tests;

/// <summary>The scene descriptions as the dialogue module wires them (#2494, #2495): the details key through a whole
/// described scene, a silent opening's summary, and a card edited while the game runs. Scenes and text are made up.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SceneDescriptionWiringTests : IDisposable
{
    private const string Scene = "e90_001_001";
    private const int F3 = 0x72;
    private const int Period = 0xBE;
    private const int R3 = -1;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"metaphor-scene-wiring-{Guid.NewGuid():N}");
    private readonly StringWriter report = new();
    private readonly SwitchedBattle battle = new();
    private long now;
    private bool roaming;
    private FeatureContext context = null!;
    private RecordingAnnouncer said = null!;
    private List<IInputControls> controls = null!;

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private void Card(string entries, string scene = Scene)
    {
        var path = Path.Combine(folder, "data", "scene-cards", scene);
        Directory.CreateDirectory(path);
        File.WriteAllText(
            Path.Combine(path, SceneCards.FileName), $$"""{"scene": "{{scene}}", "kind": "evt", "entries": [{{entries}}]}""");
    }

    private void Start()
    {
        var registered = FeatureModulesTests.Registered(
            withReport: true, reportText: report, modFolder: folder, clock: () => now,
            freeRoam: new FreeRoamNow(() => roaming), battle: battle, voice: new VoicePlayingNow(() => false));
        context = registered.Context;
        said = (RecordingAnnouncer)context.Announcer;
        context.Settings.Load("""{ "tipsHeard": ["description-flag"], "speech": { "sceneDescriptions": true } }""");
        controls = registered.Added[typeof(DialogueModule)];
    }

    private void Compile(string scene = Scene) =>
        context.Events.Compiled(new MessageFileCompiled($"event/{scene}.msg", 1, ""));

    // Input reads with nothing held, one every 50 ms, as the game makes them while it runs.
    private void Pass(long milliseconds)
    {
        for (var end = now + milliseconds; now < end;)
        {
            now += 50;
            foreach (var control in controls)
            {
                control.Pad(0, 0, made: true);
                control.Keys([]);
            }
        }
    }

    // Presses the key through each control in turn; whether the game still sees it.
    private bool ReachesTheGame(int key)
    {
        var buttons = key == R3 ? SceneDescriptionBindings.Default.Buttons : 0;
        IReadOnlyList<int> keys = key == R3 ? [] : [key];
        foreach (var control in controls)
        {
            buttons = control.Pad(0, buttons, made: true);
            keys = control.Keys(keys);
        }
        Pass(50);
        return buttons != 0 || keys.Count > 0;
    }

    private int Times(string text) => said.Said.Count(line => line.Text == text);

    [Theory]
    [InlineData(F3)]
    [InlineData(Period)]
    [InlineData(R3)]
    public void TheDetailsKeyIsTheModsFromADescribedScenesStartToFreeRoam(int key)
    {
        Card("""{"type": "orientation", "brief": "Dusk at a mill."}""");
        Start();
        Pass(200);
        Assert.True(ReachesTheGame(key));

        Compile();
        Pass(14_000);
        Assert.False(ReachesTheGame(key));
        Assert.Equal(1, Times("Dusk at a mill."));

        roaming = true;
        Pass(150);
        Assert.True(ReachesTheGame(key));
        Pass(1_500);
        // The end holds: what comes after free roam (a shop, a loading screen) isn't the scene.
        roaming = false;
        Pass(500);
        Assert.True(ReachesTheGame(key));
        Assert.Equal(1, Times("Dusk at a mill."));
    }

    [Fact]
    public void ASceneWithNoCardLeavesTheKeyToTheGameAndEndsTheOneBefore()
    {
        Card("""{"type": "orientation", "brief": "Dusk at a mill."}""");
        Start();
        Compile("e90_005_001");
        Pass(200);
        Assert.True(ReachesTheGame(R3));

        Compile();
        Pass(200);
        Assert.False(ReachesTheGame(R3));
        Compile("e90_005_001");
        Pass(200);
        Assert.True(ReachesTheGame(R3));
    }

    [Fact]
    public void AMenuOpenedFromTheSceneGetsTheKeyAndTheSceneHasItBackAfter()
    {
        Card("""{"type": "orientation", "brief": "Dusk at a mill."}""");
        Start();
        Compile();
        Pass(200);
        context.Screens.MenusRead(true);
        Pass(200_000);
        Assert.True(ReachesTheGame(R3));

        context.Screens.MenusRead(false);
        Pass(200);
        Assert.False(ReachesTheGame(R3));
    }

    [Fact]
    public void ABattleGetsTheKeyAndEndsTheScene()
    {
        Card("""{"type": "orientation", "brief": "Dusk at a mill."}""");
        Start();
        Compile();
        Pass(200);
        Assert.False(ReachesTheGame(R3));
        battle.On = true;
        Pass(150);
        Assert.True(ReachesTheGame(R3));
        Pass(1_500);
        battle.On = false;
        Pass(200);
        Assert.True(ReachesTheGame(R3));
    }

    // No read ever says the scene is over: the key goes back to the game by itself.
    [Fact]
    public void AMissedEndGivesTheKeyBackAfterTheQuietLimit()
    {
        Card("""{"type": "orientation", "brief": "Dusk at a mill."}""");
        Start();
        Compile();
        Pass(DescribedSceneSpan.QuietLimitMilliseconds - 1_000);
        Assert.False(ReachesTheGame(R3));
        Pass(2_000);
        Assert.True(ReachesTheGame(R3));
    }

    [Fact]
    public void ASilentOpeningSaysTheSummaryOnceByItself()
    {
        Card("""{"type": "orientation", "brief": "Dusk at a mill.", "room": 13.5}""");
        Start();
        Compile();
        Pass(200);
        Assert.Equal(1, Times("Dusk at a mill."));

        var line = $"MES_{Scene}_001";
        context.Library.Observe(new MessageFileCompiled($"event/{Scene}.msg", 1, $"@{line}\nWords.\n"));
        context.Events.Requested(new LineRequested(0, line));
        Pass(200);
        Assert.Equal(1, Times("Dusk at a mill."));
    }

    [Fact]
    public void AnEditedCardIsUsedAtItsScenesNextStartAndABrokenOneIsNot()
    {
        Card("""{"type": "orientation", "brief": "Dusk at a mill."}""");
        Start();
        Compile();
        Pass(200);
        Card("""{"type": "orientation", "brief": "Dawn over a quiet mill."}""");
        ReachesTheGame(F3);
        Assert.Equal(1, Times("Dusk at a mill."));

        Compile();
        Pass(200);
        ReachesTheGame(F3);
        Assert.Equal(1, Times("Dawn over a quiet mill."));

        File.WriteAllText(Path.Combine(folder, "data", "scene-cards", Scene, SceneCards.FileName), """{"scene": "e90""");
        for (var start = 2; start < 4; start++)
        {
            Compile();
            Pass(200);
            ReachesTheGame(F3);
            Assert.Equal(start, Times("Dawn over a quiet mill."));
        }
        Assert.True(context.Report!.WaitForWrites(TimeSpan.FromSeconds(10)));
        Assert.Single(report.ToString().Split('\n'), line => line.Contains("scene-card problem", StringComparison.Ordinal));
    }

    private sealed class SwitchedBattle : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }
}
