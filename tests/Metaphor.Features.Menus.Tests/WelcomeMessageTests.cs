using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The first-launch welcome (#617, #2066): said once, queued after the title screen's own speech, naming the
/// help key of the device in use, and remembered once spoken in full.</summary>
[Trait("Category", "Unit")]
public sealed class WelcomeMessageTests
{
    private static readonly Screen Other = new("Main menu", "RootMenuChoice@ope@ui@app");

    private readonly RecordingAnnouncer announcer = new();
    private readonly Progress progress = new();
    private string? file = "{}";
    private InputDevice? device;
    private int marked;

    private ModSettings Current => ModSettings.Parse(file, SettingCatalogue.Of<MenusFeature>(), _ => { });

    private TipStore Tips(bool listening = false, TimeProvider? clock = null) => new(
        () => Current,
        (path, value) =>
        {
            file = Metaphor.Core.Settings.SettingsText.Set(file, path, value);
            return file is not null;
        },
        listening ? progress : null, clock);

    private WelcomeMessage Welcome(TipStore? tips = null) => new(
        "0.1.0", TitleMenuFocus.Screen, announcer, () => Current,
        () =>
        {
            marked++;
            file = Metaphor.Core.Settings.SettingsText.Set(file, ["welcomed"], "true");
        },
        tips ?? Tips(), () => device);

    private static ScreenEvent On(Screen screen, ScreenChange change = ScreenChange.Entered) =>
        new(change, screen, screen.ScreenClass, Index: 0);

    [Fact]
    public void WithNoDeviceYetItNamesTheHelpKeyAndChordAfterWhatTheTitleScreenSays()
    {
        Welcome().Observe(On(TitleMenuFocus.Screen));

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Metaphor accessibility 0.1.0 is running. Press F1 or slash, or LT and RT with Y, for help.", said.Text);
        Assert.False(said.Interrupt);
        Assert.Equal(1, marked);
    }

    [Fact]
    public void ItIsNoLongerThanBefore()
    {
        const string before =
            "Metaphor accessibility 0.1.0 is running. In the field, N says what's near you, L says where you are, Y guides you.";

        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.True(announcer.Said[0].Text.Split(' ').Length <= before.Split(' ').Length);
    }

    [Theory]
    [InlineData(InputDevice.Controller, "Metaphor accessibility 0.1.0 is running. Press LT and RT with Y for help.")]
    [InlineData(InputDevice.Keyboard, "Metaphor accessibility 0.1.0 is running. Press F1 or slash for help.")]
    public void AfterAPressItNamesThatDevicesHelpAlone(InputDevice used, string expected)
    {
        device = used;

        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.Equal(expected, Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void ItFollowsChangedBindingsAndNamesNothingThatIsCleared()
    {
        file = """{ "keys": { "menus": { "helpKey": "Q", "helpButton": "X" } } }""";
        Welcome().Observe(On(TitleMenuFocus.Screen));
        Assert.Equal(
            "Metaphor accessibility 0.1.0 is running. Press Q or slash, or LT and RT with X, for help.", announcer.Said[0].Text);

        file = """{ "keys": { "menus": { "helpKey": "None", "helpButton": "None" } } }""";
        device = InputDevice.Controller;
        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.Equal("Metaphor accessibility 0.1.0 is running.", announcer.Said[^1].Text);
        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void ItIsSaidOnceALaunchHoweverOftenTheTitleScreenComesBack()
    {
        var welcome = Welcome();

        welcome.Observe(On(TitleMenuFocus.Screen));
        welcome.Observe(On(TitleMenuFocus.Screen, ScreenChange.Left));
        welcome.Observe(On(TitleMenuFocus.Screen));

        Assert.Single(announcer.Said);
        Assert.Equal(1, marked);
    }

    [Fact]
    public void ALaterLaunchWhoseFileHasTheFlagButNoMarkSaysNothing()
    {
        file = """{ "welcomed": true }""";

        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.Empty(announcer.Said);
        Assert.Equal(0, marked);
    }

    // A test fails without it: a press that cuts the welcome leaves it for the next launch.
    [Fact]
    public void AWelcomeCutBeforeItWasSpokenIsSaidAgainAtTheNextLaunchAndNotOnceHeard()
    {
        progress.Speaking = true;
        var tips = Tips(listening: true);
        Welcome(tips).Observe(On(TitleMenuFocus.Screen));
        progress.CutNow();
        tips.Tick();
        Assert.True(Current.Welcomed);
        Assert.False(Current.HasHeardTip(WelcomeMessage.TipId));

        Welcome().Observe(On(TitleMenuFocus.Screen));
        Assert.Equal(2, announcer.Said.Count);
        Assert.True(Current.HasHeardTip(WelcomeMessage.TipId));

        Welcome().Observe(On(TitleMenuFocus.Screen));
        Assert.Equal(2, announcer.Said.Count);
    }

    // The help key comes last, so a cut well into the line still leaves it for the next launch.
    [Fact]
    public void AWelcomeCutAfterItsFirstSecondsIsSaidAgainAtTheNextLaunch()
    {
        var clock = new StepClock();
        var tips = Tips(listening: true, clock);
        progress.Speaking = true;
        Welcome(tips).Observe(On(TitleMenuFocus.Screen));
        for (var spoken = TimeSpan.Zero; spoken <= TipStore.EarlyCut + TipStore.EarlyCut; spoken += TipStore.PollInterval)
        {
            clock.Step(TipStore.PollInterval);
            tips.Tick();
        }
        progress.CutNow();
        clock.Step(TipStore.PollInterval);
        tips.Tick();

        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void ReplayTipsBringsTheWelcomeBackAtTheNextLaunch()
    {
        var tips = Tips();
        Welcome(tips).Observe(On(TitleMenuFocus.Screen));
        Assert.True(tips.Replay());

        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void SettingWelcomedBackToFalseSaysItAgain()
    {
        Welcome().Observe(On(TitleMenuFocus.Screen));
        file = Metaphor.Core.Settings.SettingsText.Set(file, ["welcomed"], "false");

        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void AFlagThatCannotBeWrittenStillSaysItOnlyOnceThisLaunch()
    {
        var welcome = new WelcomeMessage(
            "0.1.0", TitleMenuFocus.Screen, announcer, () => Current, () => throw new IOException("locked"), Tips(),
            () => device);

        welcome.Observe(On(TitleMenuFocus.Screen));
        welcome.Observe(On(TitleMenuFocus.Screen));

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void OtherScreensAndFocusMovesSayNothing()
    {
        var welcome = Welcome();

        welcome.Observe(On(Other));
        welcome.Observe(On(TitleMenuFocus.Screen, ScreenChange.FocusMoved));
        welcome.Observe(On(TitleMenuFocus.Screen, ScreenChange.Left));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TurnedOffItSaysNothingAndLeavesTheFlagForWhenItIsBackOn()
    {
        file = """{ "speech": { "welcome": false } }""";

        Welcome().Observe(On(TitleMenuFocus.Screen));

        Assert.Empty(announcer.Said);
        Assert.Equal(0, marked);
    }

    private sealed class StepClock : TimeProvider
    {
        private long now = 1;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public void Step(TimeSpan by) => now += by.Ticks;

        public override long GetTimestamp() => now;
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts { get; private set; }

        public void CutNow() => Cuts++;

        public bool? IsSpeaking() => Speaking;
    }
}
