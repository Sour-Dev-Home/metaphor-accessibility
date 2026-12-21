using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The first-launch setup (#876): on a first launch's title screen it asks for full or brief speech on the
/// next input read, saves the answer and the welcome's flag, says where the settings and key help are, and keeps every
/// read from the game while it asks. The settings menu's row runs it again.</summary>
[Trait("Category", "Unit")]
public sealed class FirstLaunchSetupTests
{
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int Down = 0x28;
    private const int PadA = 0x4000;
    private const int PadB = 0x2000;

    private const string Where = "For the mod's settings, press F2 or backtick, or LT and RT with View on the pad. You can " +
        "run this setup again from there. Press F1 or slash, or LT and RT with Y on " +
        "the pad for the mod's keys where you are.";

    private static readonly Screen Other = new("Main menu", "RootMenuChoice@ope@ui@app");

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings =
        new(new SilentAnnouncer(), SettingCatalogue.From([.. Enum.GetValues<MenusFeature>().Select(f => (Enum)f)], [SpokenChoices.Positions]), _ => { });
    private readonly TextStore store = new();
    private bool on = true;
    private FirstLaunchSetup? built;

    private FirstLaunchSetup Setup => built ??= new FirstLaunchSetup(
        TitleMenuFocus.Screen, () => settings.Current, new SettingsEditor(store, settings).Set, said, () => on)
    {
        MillisecondsNow = () => 0,
    };

    private static ScreenEvent On(Screen screen) => new(ScreenChange.Entered, screen, screen.ScreenClass, Index: 0);

    private IEnumerable<string> Lines => said.Said.Select(each => each.Text);

    // Each key pressed and let go, as the game reads it.
    private IReadOnlyList<int> Press(params int[] keys)
    {
        var handed = Setup.Keys(keys);
        Setup.Keys([]);
        return handed;
    }

    private void Asked()
    {
        Setup.Observe(On(TitleMenuFocus.Screen));
        Setup.Keys([]);
    }

    [Fact]
    public void AFirstLaunchAsksOnTheReadAfterTheTitleScreenOpensQueuedBehindItsSpeech()
    {
        Setup.Observe(On(TitleMenuFocus.Screen));

        Assert.Empty(said.Said);
        Assert.Empty(Setup.Keys([]));

        var question = Assert.Single(said.Said);
        Assert.Equal(FirstLaunchSetup.Question, question.Text);
        Assert.False(question.Interrupt);
        Assert.True(Setup.BlocksKeys);
        Assert.True(Setup.BlocksPad);
    }

    // The game's own input gaps (docs/raw-sources/pad-read-return-session5-2026-11-17.md).
    [Fact]
    public void AButtonHeldThroughAGapAfterTheAnswerStaysKept()
    {
        Asked();
        Setup.Pad(0, 0, made: true);
        Setup.Pad(0, PadA, made: true);
        Assert.False(Setup.IsRunning);

        Setup.Pad(0, 0, made: false);

        Assert.Equal(0, Setup.Pad(0, PadA, made: true));
        Setup.Pad(0, 0, made: true);
        Assert.Equal(PadA, Setup.Pad(0, PadA, made: true));
    }

    [Fact]
    public void EnterPicksFullSavesPositionsOnAndTheWelcomeFlag()
    {
        settings.Load("""{ "speech": { "positions": false } }""");
        store.Text = """{ "speech": { "positions": false } }""";
        Asked();

        Assert.Empty(Press(Enter));

        Assert.Equal($"Full, saved. {Where} Setup done.", Lines.Last());
        Assert.True(settings.Current.Choice(SpokenChoices.Positions) == (int)PositionLevel.Always);
        Assert.True(settings.Current.Welcomed);
        Assert.Contains("\"welcomed\": true", store.Text, StringComparison.Ordinal);
        Assert.False(Setup.IsRunning);
    }

    [Fact]
    public void EscapePicksBriefAndTurnsPositionsOff()
    {
        Asked();

        Press(Escape);

        Assert.Equal($"Brief, saved. {Where} Setup done.", Lines.Last());
        Assert.False(settings.Current.Choice(SpokenChoices.Positions) == (int)PositionLevel.Always);
        Assert.True(settings.Current.Welcomed);
    }

    [Fact]
    public void ThePadsAAndBAnswerToo()
    {
        Asked();
        Assert.Equal(0, Setup.Pad(0, PadB, made: true));
        Assert.False(settings.Current.Choice(SpokenChoices.Positions) == (int)PositionLevel.Always);
        Setup.Pad(0, 0, made: true);

        Setup.Start();
        Setup.Pad(0, 0, made: true);
        Setup.Pad(0, PadA, made: true);

        Assert.True(settings.Current.Choice(SpokenChoices.Positions) == (int)PositionLevel.Always);
        Assert.StartsWith("Full, saved.", Lines.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnyOtherKeySkipsItLeavingPositionsAsTheyWere()
    {
        Asked();

        Assert.Empty(Press(Down));

        Assert.Equal($"Setup skipped. {Where}", Lines.Last());
        Assert.True(settings.Current.Choice(SpokenChoices.Positions) == (int)PositionLevel.Always);
        Assert.True(settings.Current.Welcomed);
        Assert.False(Setup.IsRunning);
    }

    [Fact]
    public void TheKeyThatEndedItIsKeptFromTheGameUntilLetGo()
    {
        Asked();

        Assert.Empty(Setup.Keys([Enter]));
        Assert.True(Setup.BlocksKeys);
        Assert.Empty(Setup.Keys([Enter]));

        Assert.Equal([Down], Setup.Keys([Down]));
        Assert.False(Setup.BlocksKeys);
    }

    [Fact]
    public void AKeyHeldAsItStartsIsNoAnswer()
    {
        Setup.Keys([Enter]);
        Setup.Observe(On(TitleMenuFocus.Screen));

        Setup.Keys([Enter]);
        Setup.Keys([Enter]);

        Assert.True(Setup.IsRunning);
        Assert.Equal([FirstLaunchSetup.Question], Lines);
    }

    [Fact]
    public void ALaunchAfterTheWelcomeSaysNothing()
    {
        settings.Load("""{ "welcomed": true }""");

        Asked();

        Assert.Empty(said.Said);
        Assert.False(Setup.BlocksKeys);
    }

    [Fact]
    public void ItRunsOnceALaunchAndNotOnOtherScreens()
    {
        Setup.Observe(On(Other));
        Setup.Keys([]);
        Assert.Empty(said.Said);

        Asked();
        Press(Down);
        Setup.Observe(On(TitleMenuFocus.Screen));
        Setup.Keys([]);

        Assert.Single(Lines, line => line == FirstLaunchSetup.Question);
    }

    [Fact]
    public void OffItNeverAsksAndHandsEveryReadOn()
    {
        on = false;

        Asked();

        Assert.Empty(said.Said);
        Assert.Equal([Enter], Setup.Keys([Enter]));
        Assert.Equal(PadA, Setup.Pad(0, PadA, made: true));
        Assert.False(Setup.BlocksKeys);
    }

    [Fact]
    public void StartAsksAgainAfterTheFlagIsSet()
    {
        settings.Load("""{ "welcomed": true }""");

        Setup.Start();
        Setup.Keys([]);

        Assert.Equal([FirstLaunchSetup.Question], Lines);
    }

    [Fact]
    public void TheSettingsMenusRowClosesTheMenuAndStartsIt()
    {
        var menu = new SettingsMenu(
            () => [.. PlayerSettings.GeneralSettings], () => settings.Current, new SettingsEditor(store, settings).Set,
            said, () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
        {
            MillisecondsNow = () => Environment.TickCount64,
            ExtraRows = () => [Setup.Row()],
        };
        menu.Keys([0x71]);
        menu.Keys([]);
        menu.Keys([0x21]);
        menu.Keys([]);
        Assert.Equal("Setup. Run the first-launch setup again, press Enter or A", Lines.Last());

        menu.Keys([Enter]);
        Setup.Keys([]);

        Assert.False(menu.IsOpen);
        Assert.Equal(["Settings closed.", FirstLaunchSetup.Question], Lines.TakeLast(2));
    }

    [Fact]
    public void TheSettingsMenusRowStartsItFromThePadsAToo()
    {
        var menu = new SettingsMenu(
            () => [.. PlayerSettings.GeneralSettings], () => settings.Current, new SettingsEditor(store, settings).Set,
            said, () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
        {
            MillisecondsNow = () => Environment.TickCount64,
            ExtraRows = () => [Setup.Row()],
        };
        menu.Keys([0x71]);
        menu.Keys([]);
        menu.Keys([0x21]);
        menu.Keys([]);

        menu.Pad(0, PadA, made: true);
        Setup.Pad(0, PadA, made: true);

        Assert.False(menu.IsOpen);
        Assert.Equal(["Settings closed.", FirstLaunchSetup.Question], Lines.TakeLast(2));
    }

    [Fact]
    public void WithNeitherKeyOnTheEndingLinesHaveNoStraySpaces()
    {
        store.Text = """{ "speech": { "keyHelp": false, "settingsMenu": false } }""";
        settings.Load(store.Text);
        Asked();
        Press(Down);
        Assert.Equal("Setup skipped.", Lines.Last());

        Setup.Start();
        Setup.Keys([]);
        Press(Enter);
        Assert.Equal("Full, saved. Setup done.", Lines.Last());
    }

    [Fact]
    public void EitherBlockKeepsReadsWhileAnyOfItsBlocksDoes()
    {
        foreach (var (first, second) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            var block = new EitherInputBlock(new FixedBlock(first, !first), new FixedBlock(second, !second));

            Assert.Equal(first || second, block.BlocksPad);
            Assert.Equal(!first || !second, block.BlocksKeys);
        }
    }

    private sealed record FixedBlock(bool BlocksPad, bool BlocksKeys) : Core.Input.IInputBlock;

    // #2160: a held movie keeps the mouse too, through the blocks features add.
    [Fact]
    public void EitherBlockKeepsTheMouseWhileAnAddedBlockDoes()
    {
        var mouse = new MouseBlock();
        var added = new Core.Input.AddedInputBlocks();
        added.Add(new FixedBlock(true, true));
        added.Add(mouse);
        var block = new EitherInputBlock(new FixedBlock(true, true), added);

        Assert.False(block.BlocksMouse);
        mouse.BlocksMouse = true;
        Assert.True(block.BlocksMouse);
    }

    private sealed class MouseBlock : Core.Input.IInputBlock
    {
        public bool BlocksPad => false;

        public bool BlocksKeys => false;

        public bool BlocksMouse { get; set; }
    }

    [Fact]
    public void WhereLeavesOutAKeyWhoseFeatureIsOff()
    {
        settings.Load("""{ "speech": { "keyHelp": false } }""");

        Assert.Equal(
            "For the mod's settings, press F2 or backtick, or LT and RT with View on the pad. You can run this setup again " +
            "from there.",
            FirstLaunchSetup.Where(settings.Current));
    }

    private sealed class TextStore : ISettingsStore
    {
        public string? Text { get; set; }

        public string? Read() => Text;

        public void Write(string text) => Text = text;
    }
}
