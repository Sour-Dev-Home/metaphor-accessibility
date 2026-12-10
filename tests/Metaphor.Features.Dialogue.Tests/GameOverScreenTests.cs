using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The game-over screen (#623): its voiced line as the window shows it, then the screen's words and how to go
/// on once the window closes, checked through the recording announcer.</summary>
[Trait("Category", "Unit")]
public sealed class GameOverScreenTests
{
    private const string Lines =
        "@MES_GAMEOVER_000_000\n{\n<NS>Ada<NE>\n<VOICE \"v_co_00001_c051\">\nIs this the end?\n<WAIT>\n}\n"
        + "@MES_a\n{\n<NS>Ada<NE>\nThe bridge is out.\n<WAIT>\n}";

    private const string Words = "Fantasy is Dead. Press A to continue.";

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageLibrary messages = new();
    private readonly LastInputDevice device = new();

    public GameOverScreenTests() => messages.Compiled(Lines);

    private GameOverScreen Screen(BoundKeys? keys = null) =>
        new(messages, new DialogueAnnouncer(announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), TimeProvider.System),
            announcer, device)
        {
            KeyNames = keys ?? BoundKeys.Defaults,
        };

    private static LineShown Shown(int kind, string label) => new(kind, MessageLibrary.LabelHash(label));

    [Fact]
    public void TheVoicedLineIsSpokenAsTheWindowShowsIt()
    {
        Screen().Observe(Shown(2, "MES_GAMEOVER_000_000"));

        Assert.Equal([new Announcement("Ada: Is this the end?", Interrupt: true) { Kind = SpeechKind.Dialogue }], announcer.Said);
    }

    [Fact]
    public void TheScreensWordsFollowOnceTheWindowCloses()
    {
        device.Pad(0x4000);
        var screen = Screen();
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal(new Announcement(Words, Interrupt: true) { Kind = SpeechKind.Notice }, announcer.Said[^1]);
    }

    [Fact]
    public void AWindowClosingAfterAnyOtherLineSaysNothing()
    {
        var screen = Screen();
        screen.Observe(Shown(2, "MES_a"));
        screen.Observe(Shown(0, "MES_a"));

        screen.WindowClosed();

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TheWordsAreSaidOncePerGameOver()
    {
        var screen = Screen();
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));
        screen.WindowClosed();
        screen.WindowClosed();

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void TheWordsNameSpaceAfterAKeyboardRead()
    {
        device.Keys([0x20]);
        var screen = Screen();
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal(new Announcement("Fantasy is Dead. Press Space to continue.", Interrupt: true) { Kind = SpeechKind.Notice }, announcer.Said[^1]);
    }

    [Fact]
    public void TheWordsNameAAfterAPadRead()
    {
        device.Keys([0x20]);
        device.Pad(0x1000);
        var screen = Screen();
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal(new Announcement(Words, Interrupt: true) { Kind = SpeechKind.Notice }, announcer.Said[^1]);
    }

    [Fact]
    public void TheWordsNameTheKeyConfirmIsBoundTo()
    {
        // #1506: Confirm (input action 4) rebound from Space to Enter.
        device.Keys([0x0D]);
        var live = new Dictionary<int, ActionBinding> { [4] = new(0x4000, 1, 0x0D) };
        var screen = Screen(new BoundKeys(() => live, _ => null));
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal("Fantasy is Dead. Press Enter to continue.", announcer.Said[^1].Text);
    }

    [Fact]
    public void ThePadWordsNameTheButtonConfirmIsBoundTo()
    {
        // #1506: Confirm (input action 4) swapped from A to B on the pad.
        device.Pad(0x2000);
        var live = new Dictionary<int, ActionBinding> { [4] = new(0x2000, 1, 0x20) };
        var screen = Screen(new BoundKeys(() => live, _ => null));
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal("Fantasy is Dead. Press B to continue.", announcer.Said[^1].Text);
    }

    [Fact]
    public void AClearedPadConfirmIsSaidAsConfirm()
    {
        device.Pad(0x2000);
        var live = new Dictionary<int, ActionBinding> { [4] = new(0, 1, 0x20) };
        var screen = Screen(new BoundKeys(() => live, _ => null));
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal("Fantasy is Dead. Press confirm to continue.", announcer.Said[^1].Text);
    }

    [Fact]
    public void AClearedConfirmIsSaidAsConfirm()
    {
        device.Keys([0x0D]);
        var live = new Dictionary<int, ActionBinding> { [4] = new(0x4000, 1, ActionBindings.Unbound) };
        var screen = Screen(new BoundKeys(() => live, _ => null));
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal("Fantasy is Dead. Press confirm to continue.", announcer.Said[^1].Text);
    }

    [Fact]
    public void BeforeAnyPressTheWordsNameNoDevice()
    {
        // #1508: no pad button named to a keyboard player before the first press.
        var screen = Screen();
        screen.Observe(Shown(2, "MES_GAMEOVER_000_000"));

        screen.WindowClosed();

        Assert.Equal("Fantasy is Dead. Press confirm to continue.", announcer.Said[^1].Text);
    }
}
