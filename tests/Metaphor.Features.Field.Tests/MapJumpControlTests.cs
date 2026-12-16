using System.Text.Json;
using Metaphor.Core;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The dev-mode map jump's keys (#2055, ADR 0036): a warning, a second separate press, one request, and every
/// refusal said and logged.</summary>
[Trait("Category", "Unit")]
public sealed class MapJumpControlTests
{
    private static readonly MapJumpTarget[] Two =
    [
        new("a", "First place", 10, 1, "row one.", "it may stick."),
        new("b", "Second place", 20, 2, "row two.", "it may stick."),
    ];

    private readonly RecordingAnnouncer announcer = new();
    private readonly List<string> logged = [];
    private readonly JumpField field = new();
    private long now = 100_000;
    private bool on = true;

    private MapJumpControl Control(bool devMode = true) => new(devMode ? DevMode.Read(_ => true) : DevMode.Off, Two,
        field, announcer, () => on, () => now, logged.Add);

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    private static void Tap(MapJumpControl control, int key)
    {
        control.Keys([key]);
        control.Keys([]);
    }

    private static MapJumpControl Chosen(MapJumpControl control)
    {
        Tap(control, MapJumpControl.NextKey);
        return control;
    }

    private MapJumpControl Asked()
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        now += 2000;
        Tap(control, MapJumpControl.JumpKey);
        return control;
    }

    private static string Line(int request, string result, string reason) =>
        $"map jump: request={request} target=a map=10 position=1 result={result} reason={reason}";

    [Fact]
    public void ThePlaceKeySaysEachPlaceWithWhatItExpectsAndWraps()
    {
        var control = Control();

        Tap(control, MapJumpControl.NextKey);
        Tap(control, MapJumpControl.NextKey);
        Tap(control, MapJumpControl.NextKey);

        Assert.Equal(
            [
                "First place, map 10, 1 of 2. Expects row one. Otherwise, it may stick.",
                "Second place, map 20, 2 of 2. Expects row two. Otherwise, it may stick.",
                "First place, map 10, 1 of 2. Expects row one. Otherwise, it may stick.",
            ], Said());
        Assert.Empty(logged);
        Assert.Null(control.Requests.Take());
    }

    [Fact]
    public void TheJumpKeyBeforeAnyPlaceIsChosenOnlySaysSo()
    {
        var control = Control();

        Tap(control, MapJumpControl.JumpKey);

        Assert.Equal(["No map chosen. Choose one first."], Said());
        Assert.Null(control.Requests.Take());
    }

    [Fact]
    public void OnePressWarnsOfTheAutosaveAndAsksNothing()
    {
        var control = Chosen(Control());

        Tap(control, MapJumpControl.JumpKey);

        Assert.Equal("First place, map 10. The autosave will be overwritten. Press again to confirm.", Said()[^1]);
        Assert.Null(control.Requests.Take());
        Assert.Equal([Line(1, "armed", "none")], logged);
    }

    [Fact]
    public void ASecondPressAsksOnceAndTheArrivalIsSaid()
    {
        var control = Asked();

        Assert.Equal("Jumping to First place, map 10.", Said()[^1]);
        var request = control.Requests.Take()!;
        Assert.Equal((10, 1), (request.Map, request.Position));
        request.Called(7);
        Assert.Null(control.Requests.Take());

        field.Map = 10;
        field.Roaming = false;
        control.Keys([]);
        Assert.Equal("Jumping to First place, map 10.", Said()[^1]);
        field.Roaming = true;
        control.Keys([]);

        Assert.Equal("Arrived at First place, map 10. Test state, don't save.", Said()[^1]);
        Assert.Equal(
            [
                Line(1, "armed", "none"), Line(1, "requested", "none"), Line(1, "calling", "none"),
                Line(1, "called", "id-7"), Line(1, "arrived", "none"),
            ], logged);
    }

    [Fact]
    public void HoldingTheKeyIsOnePress()
    {
        var control = Chosen(Control());

        for (var read = 0; read < 50; read++)
        {
            control.Keys([MapJumpControl.JumpKey]);
            now += 100;
        }

        Assert.Null(control.Requests.Take());
        Assert.DoesNotContain(logged, line => line.Contains("requested", StringComparison.Ordinal));
    }

    [Fact]
    public void ADoubleTapIsIgnoredAndTheWarningStillStands()
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        now += MapJumpControl.SettleMilliseconds - 1;
        Tap(control, MapJumpControl.JumpKey);

        Assert.Null(control.Requests.Take());
        Assert.Equal(Line(1, "ignored", "too-soon"), logged[^1]);

        now += 1;
        Tap(control, MapJumpControl.JumpKey);
        Assert.NotNull(control.Requests.Take());
    }

    [Fact]
    public void WithoutASecondPressInTimeItIsCancelledAndTheNextPressOnlyWarns()
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        now += MapJumpControl.ConfirmMilliseconds + 1;

        Tap(control, MapJumpControl.JumpKey);

        Assert.Null(control.Requests.Take());
        Assert.Equal(
            [Line(1, "armed", "none"), Line(1, "cancelled", "not-confirmed"), Line(2, "armed", "none")], logged);
        Assert.Contains("Map jump cancelled.", Said());
    }

    [Fact]
    public void TheTimeoutIsSaidWithNoKeyPressed()
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        now += MapJumpControl.ConfirmMilliseconds + 1;

        control.Keys([]);

        Assert.Equal("Map jump cancelled.", Said()[^1]);
    }

    [Fact]
    public void ChoosingAnotherPlaceDropsTheWarning()
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        now += 2000;
        Tap(control, MapJumpControl.NextKey);
        Tap(control, MapJumpControl.JumpKey);

        Assert.Null(control.Requests.Take());
        Assert.Equal(Line(1, "cancelled", "target-changed"), logged[1]);
        Assert.Contains("request=2 target=b map=20 position=2 result=armed", logged[2], StringComparison.Ordinal);
    }

    public static TheoryData<string, string> Refusals => new()
    {
        { "not-free-roam", "you are not in free roam." },
        { "input-locked", "the game has locked your controls. Try again." },
        { "input-lock-unread", "the control lock can't be read." },
        { "map-unread", "the current map can't be read." },
        { "already-there", "you are already on that map." },
    };

    private void Break(string reason)
    {
        switch (reason)
        {
            case "not-free-roam":
                field.Roaming = false;
                break;
            case "input-locked":
                field.Locked = true;
                break;
            case "input-lock-unread":
                field.Locked = null;
                break;
            case "map-unread":
                field.Map = null;
                break;
            default:
                field.Map = 10;
                break;
        }
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public void TheFirstPressIsRefusedWithItsReason(string reason, string said)
    {
        var control = Chosen(Control());
        Break(reason);

        Tap(control, MapJumpControl.JumpKey);

        Assert.Equal("Map jump refused: " + said, Said()[^1]);
        Assert.Equal([Line(1, "refused", reason)], logged);
        Assert.Null(control.Requests.Take());
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public void TheConfirmingPressIsRefusedTooAndTheWarningIsSpent(string reason, string said)
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        now += 2000;
        Break(reason);
        Tap(control, MapJumpControl.JumpKey);

        Assert.Equal("Map jump refused: " + said, Said()[^1]);
        (field.Roaming, field.Locked, field.Map) = (true, false, 5);
        now += 2000;
        Tap(control, MapJumpControl.JumpKey);
        Assert.Null(control.Requests.Take());
        Assert.Equal(Line(2, "armed", "none"), logged[^1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AJumpWhileOneIsPendingIsRefused(bool taken)
    {
        var control = Asked();
        if (taken)
        {
            control.Requests.Take()!.Called(1);
        }
        now += 2000;

        Tap(control, MapJumpControl.JumpKey);

        Assert.Equal("Map jump refused: a jump is still pending.", Said()[^1]);
        Assert.Equal(Line(2, "refused", "jump-pending"), logged[^1]);
    }

    [Fact]
    public void AGuardShutOnTheFrameDropsTheJumpAndTheNextReadSaysWhy()
    {
        var control = Asked();
        field.Locked = true;

        Assert.Null(control.Requests.Take());
        control.Keys([]);

        Assert.Equal("Map jump refused: the game has locked your controls. Try again.", Said()[^1]);
        Assert.Equal(Line(1, "refused", "input-locked"), logged[^1]);
    }

    [Fact]
    public void AMapChangeBeforeTheFrameDropsTheJump()
    {
        var control = Asked();
        field.Map = 33;

        Assert.Null(control.Requests.Take());

        Assert.Equal(Line(1, "refused", "map-changed"), logged[^1]);
    }

    [Fact]
    public void AnUnreadMapOnTheFrameDropsTheJump()
    {
        var control = Asked();
        field.Map = null;

        Assert.Null(control.Requests.Take());

        Assert.Equal(Line(1, "refused", "map-unread"), logged[^1]);
    }

    [Fact]
    public void AJumpThatEndsFirstTakesItsWaitingRequestWithIt()
    {
        var control = Asked();
        field.Map = 33;
        control.Keys([]);
        field.Map = 5;

        Assert.Null(control.Requests.Take());
        Assert.Equal(Line(1, "refused", "map-changed"), logged[^1]);
        Tap(control, MapJumpControl.JumpKey);
        now += 2000;
        Tap(control, MapJumpControl.JumpKey);
        Assert.NotNull(control.Requests.Take());
    }

    [Fact]
    public void AnUnloadedFunctionIsSaidToNeedARestart()
    {
        var control = Asked();
        control.Requests.Take()!.Dropped("no-function");

        control.Keys([]);

        Assert.Equal("Map jump refused: restart the game with the setting on.", Said()[^1]);
        Assert.Equal(Line(1, "refused", "no-function"), logged[^1]);
    }

    [Fact]
    public void ALatePadPressWithNoKeyReadBetweenDoesNotConfirm()
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        now += MapJumpControl.ConfirmMilliseconds + 1;

        control.Pad(0, MapJumpControl.JumpChord, made: true);

        Assert.Null(control.Requests.Take());
        Assert.Equal(Line(2, "armed", "none"), logged[^1]);
    }

    [Fact]
    public void AJumpTheFrameNeverTakesIsTakenBack()
    {
        var control = Asked();
        now += MapJumpControl.FrameMilliseconds + 1;

        control.Keys([]);

        Assert.Equal("Map jump failed: the field didn't take it.", Said()[^1]);
        Assert.Equal(Line(1, "failed", "no-field-frame"), logged[^1]);
        Assert.Null(control.Requests.Take());
    }

    [Theory]
    [InlineData(5, "no-arrival")]
    [InlineData(10, "no-free-roam")]
    public void AJumpThatNeverArrivesTimesOutAndIsNotRepeated(int map, string reason)
    {
        var control = Asked();
        control.Requests.Take()!.Called(1);
        field.Map = map;
        field.Roaming = false;
        now += MapJumpControl.ArrivalMilliseconds + 1;

        control.Keys([]);

        Assert.Equal("Map jump not finished after a minute. Test state, don't save.", Said()[^1]);
        Assert.Equal(Line(1, "timeout", reason), logged[^1]);
        Assert.Null(control.Requests.Take());
    }

    [Fact]
    public void AnotherMapIsSaidAsTheOutcome()
    {
        var control = Asked();
        control.Requests.Take()!.Called(1);
        field.Map = 33;

        control.Keys([]);

        Assert.Equal("Map jump ended on map 33. Test state, don't save.", Said()[^1]);
        Assert.Equal(Line(1, "elsewhere", "map-33"), logged[^1]);
    }

    [Fact]
    public void WithTheSettingOffTheKeysAndChordsReachTheGame()
    {
        on = false;
        var control = Control();

        Assert.Equal([MapJumpControl.JumpKey, MapJumpControl.NextKey],
            control.Keys([MapJumpControl.JumpKey, MapJumpControl.NextKey]));
        Assert.Equal(MapJumpControl.JumpChord, control.Pad(0, MapJumpControl.JumpChord, made: true));
        Assert.Empty(Said());
        Assert.Empty(logged);
    }

    [Fact]
    public void TurningTheSettingOffDropsTheWarning()
    {
        var control = Chosen(Control());
        Tap(control, MapJumpControl.JumpKey);
        on = false;
        control.Keys([]);
        on = true;
        now += 2000;
        Tap(control, MapJumpControl.JumpKey);

        Assert.Equal(Line(1, "cancelled", "setting-off"), logged[1]);
        Assert.Null(control.Requests.Take());
    }

    [Fact]
    public void WithoutDevModeEvenAConfirmedJumpAsksNothing()
    {
        var control = Chosen(Control(devMode: false));
        Tap(control, MapJumpControl.JumpKey);
        now += 2000;
        Tap(control, MapJumpControl.JumpKey);

        Assert.Null(control.Requests.Take());
        Assert.Equal("Map jump refused: it isn't allowed now.", Said()[^1]);
    }

    [Fact]
    public void ThePadChordsDoTheSameAndHideTheirLastButton()
    {
        var control = Control();

        Assert.Equal(0x0800, control.Pad(0, MapJumpControl.NextChord, made: true));
        control.Pad(0, 0, made: true);
        Assert.Equal(0x0800, control.Pad(0, MapJumpControl.JumpChord, made: true));
        control.Pad(0, 0, made: true);
        now += 2000;
        control.Pad(0, MapJumpControl.JumpChord, made: true);

        Assert.NotNull(control.Requests.Take());
    }

    [Fact]
    public void AChordWithAnotherButtonHeldIsNotOurs()
    {
        var control = Control();
        const int more = MapJumpControl.JumpChord | 0x0400;

        Assert.Equal(more, control.Pad(0, more, made: true));
        Assert.Empty(Said());
    }

    [Fact]
    public void TheShippedListIsSmallWithAStateAndARiskForEach()
    {
        var all = MapJumpTargets.All;

        Assert.Equal([1, 2, 3, 499, 143, 144, 145, 146], all.Select(target => target.Map));
        Assert.Equal(all.Count, all.Select(target => target.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(all, target =>
        {
            Assert.DoesNotContain(' ', target.Id);
            Assert.NotEmpty(target.Expects);
            Assert.NotEmpty(target.Risk);
        });
    }

    // Each pair is an exit the world model holds, so no position is made up.
    [Fact]
    public void EveryShippedTargetIsAnArrivalOneOfTheGamesScriptsUses()
    {
        var folder = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(folder, "data", "fields", "maps")) ||
            !File.Exists(Path.Combine(folder, "AGENTS.md")))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new DirectoryNotFoundException("no repository root");
        }
        var arrivals = new HashSet<(int Map, int Position)>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(folder, "data", "fields", "maps"), "*.json"))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            Collect(document.RootElement, arrivals);
        }

        Assert.All(MapJumpTargets.All, target => Assert.Contains((target.Map, target.Position), arrivals));
    }

    private static void Collect(JsonElement element, HashSet<(int, int)> arrivals)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Collect(item, arrivals);
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("map", out var map) && map.ValueKind == JsonValueKind.Number &&
                element.TryGetProperty("position", out var position) && position.ValueKind == JsonValueKind.Number)
            {
                arrivals.Add((map.GetInt32(), position.GetInt32()));
            }
            foreach (var property in element.EnumerateObject())
            {
                Collect(property.Value, arrivals);
            }
        }
    }

    private sealed class JumpField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool? Locked { get; set; } = false;

        public int? Map { get; set; } = 5;

        public bool InFreeRoam() => Roaming;

        public bool InputLocked() => Locked is true;

        public bool? InputLockState() => Locked;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public FieldPose? ReadPose() => null;
    }
}
