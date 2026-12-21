using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>What's new after an update (#2078): said once per new version, heard only once spoken in full, never on a
/// fresh install, only the latest when versions were skipped, nothing on going back, and the F2 replay row.</summary>
[Trait("Category", "Unit")]
public sealed class WhatsNewMessageTests
{
    private static readonly WhatsNewFile Text = new("0.2.0", true, "Moved a button. Press {help} for help.");

    private readonly RecordingAnnouncer announcer = new();
    private readonly Progress progress = new();
    // Still being tested, so on only when the file says so.
    private string? file = """{ "speech": { "whatsNew": true } }""";

    private ModSettings Current => ModSettings.Parse(file, SettingCatalogue.Of<MenusFeature>(), _ => { });

    private TipStore Tips(bool listening = false) => new(
        () => Current,
        (path, value) =>
        {
            file = SettingsText.Set(file, path, value);
            return file is not null;
        },
        listening ? progress : null);

    private WhatsNewMessage Message(WhatsNewFile? text = null, string version = "0.2.0", TipStore? tips = null) =>
        new(text ?? Text, version, tips ?? Tips(), announcer, () => null);

    private WelcomeMessage Welcome(WhatsNewMessage? whatsNew = null, TipStore? tips = null) => new(
        "0.2.0", TitleMenuFocus.Screen, announcer, () => Current,
        () => file = SettingsText.Set(file, ["welcomed"], "true"),
        tips ?? Tips(), () => null, whatsNew ?? Message());

    private static ScreenEvent Title() =>
        new(ScreenChange.Entered, TitleMenuFocus.Screen, TitleMenuFocus.Screen.ScreenClass, Index: 0);

    [Fact]
    public void APlayerFromV010WithTheFlagAndNoRecordHearsItOnce()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true } }""";

        Welcome().Observe(Title());
        Welcome().Observe(Title());

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Moved a button. Press F1 or slash, or LT and RT with Y for help.", said.Text);
        Assert.False(said.Interrupt);
    }

    [Fact]
    public void WhileItIsOffInTheSettingsItSaysNothing()
    {
        file = """{ "welcomed": true }""";

        Welcome().Observe(Title());

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TurningTheWelcomeOffDoesNotSilenceItForAWelcomedPlayer()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true, "welcome": false } }""";

        Welcome().Observe(Title());

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void AFreshInstallHearsTheWelcomeAndNotThisNowOrAtTheNextLaunch()
    {
        Welcome().Observe(Title());
        Assert.StartsWith("Metaphor accessibility 0.2.0 is running", Assert.Single(announcer.Said).Text);

        Welcome().Observe(Title());

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void AFreshInstallWhoseWelcomeWasCutHearsTheWelcomeAgainAndStillNotThis()
    {
        progress.Speaking = true;
        var tips = Tips(listening: true);
        Welcome(tips: tips).Observe(Title());
        progress.CutNow();
        tips.Tick();

        Welcome().Observe(Title());

        Assert.Equal(2, announcer.Said.Count);
        Assert.All(announcer.Said, line => Assert.StartsWith("Metaphor accessibility", line.Text));
    }

    [Fact]
    public void ACutLineIsLeftForTheNextLaunchAtAnyPointAndNotHeard()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true } }""";
        progress.Speaking = true;
        var tips = Tips(listening: true);
        var first = Message(tips: tips);
        first.Tell(Current);
        tips.Tick();
        progress.CutNow();
        progress.Speaking = true;
        tips.Tick();
        Assert.False(Current.HasHeardTip(Text.Id));

        Assert.True(Message().Tell(Current));
        Assert.Equal(2, announcer.Said.Count);
        Assert.True(Current.HasHeardTip(Text.Id));
        Assert.False(Message().Tell(Current));
    }

    [Fact]
    public void SeveralVersionsSkippedSaysOnlyTheLatestOnce()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true }, "tipsHeard": ["whatsnew-0.1.5-abcdef12"] }""";

        Assert.True(Message().Tell(Current));

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void GoingBackToAnOlderVersionSaysNothing()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true }, "tipsHeard": ["whatsnew-0.3.0-abcdef12"] }""";

        Assert.False(Message().Tell(Current));
    }

    [Fact]
    public void ADevelopmentBuildOfTheSameVersionSaysNothingNewUnlessTheTextChanged()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true } }""";
        Message().Tell(Current);

        Assert.False(Message().IsDue(Current));
        Assert.True(Message(Text with { Text = "Changed. Press {help} for help." }).IsDue(Current));
    }

    [Fact]
    public void TextForAnotherVersionIsNotSaid()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true } }""";

        Assert.False(Message(version: "0.1.0").Tell(Current));
        Assert.False(new WhatsNewMessage(null, "0.2.0", Tips(), announcer, () => null).Tell(Current));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ReplayTipsDoesNotMakeItComeBack()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true } }""";
        var tips = Tips();
        Message(tips: tips).Tell(Current);

        tips.Replay();

        Assert.False(Message().IsDue(Current));
    }

    [Fact]
    public void ButtonsFollowTheBindingsAndDeviceAndASentenceWithNoneIsLeftOut()
    {
        var settings = ModSettings.Parse(
            """{ "keys": { "menus": { "helpKey": "Q", "helpButton": "X" } } }""", SettingCatalogue.Of<MenusFeature>(), _ => { });
        Assert.Equal("Moved a button. Press Q or slash, or LT and RT with X for help.", WhatsNewMessage.Render(Text, settings, null));
        Assert.Equal("Moved a button. Press Q or slash for help.", WhatsNewMessage.Render(Text, settings, InputDevice.Keyboard));
        Assert.Equal("Moved a button. Press LT and RT with X for help.", WhatsNewMessage.Render(Text, settings, InputDevice.Controller));

        var cleared = ModSettings.Parse(
            """{ "keys": { "menus": { "helpKey": "None", "helpSecondKey": "None", "helpButton": "None" } } }""", SettingCatalogue.Of<MenusFeature>(), _ => { });
        Assert.Equal("Moved a button.", WhatsNewMessage.Render(Text, cleared, null));
    }

    [Fact]
    public void TheReplayRowSaysItAgainAtOnceWhetherOrNotItWasHeard()
    {
        file = """{ "welcomed": true, "speech": { "whatsNew": true }, "tipsHeard": ["whatsnew-0.2.0-abcdef12"] }""";
        var row = new WhatsNewRow(Text, () => Current, () => null, announcer);

        row.Run();

        Assert.Equal("Moved a button. Press F1 or slash, or LT and RT with Y for help.", Assert.Single(announcer.Said).Text);
        Assert.Equal(SettingsLayout.WhatsNewKey, row.Key);
    }

    [Fact]
    public void TheReplayRowSaysSoWhenThereIsNothing()
    {
        new WhatsNewRow(null, () => Current, () => null, announcer).Run();

        Assert.Equal("Nothing new to say.", Assert.Single(announcer.Said).Text);
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts { get; private set; }

        public void CutNow() => Cuts++;

        public bool? IsSpeaking() => Speaking;
    }
}
