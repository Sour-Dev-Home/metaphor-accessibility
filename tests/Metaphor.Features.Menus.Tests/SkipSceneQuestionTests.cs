using Metaphor.Core.Announcements;
using Metaphor.Core.Input;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The cutscene's "Skip?" menu's question and buttons (#809). Its layout's animation 4768 and its component's
/// show request both come after the menu, so the open is the game's cue 4 on the same frame as a Start press: in the
/// Debug logs of 2026-11-29 (two sessions, Steam 18330018) all 9 opens had both within 1 ms, and none of about 170
/// other Start presses did. <c>FeatureModulesTests</c> checks the wiring.</summary>
[Trait("Category", "Unit")]
public sealed class SkipSceneQuestionTests
{
    private const int Start = 0x0008;
    private const int A = 0x4000;
    private const int MenuOpenCue = 4;
    private const int Escape = 0x1B;

    private readonly RecordingAnnouncer announcer = new();
    private int? glyphDevice = 0;
    private long now = 1_000_000;
    private bool on = true;

    private SkipSceneQuestion Question() => new(announcer, new LastInputDevice(() => glyphDevice), () => now, () => on);

    [Fact]
    public void ACueLongBeforeStartSaysNothing()
    {
        var question = Question();

        question.Played(MenuOpenCue);
        now += 101;
        question.Pad(0, Start, made: true);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void EachPadHasItsOwnHeldButtons()
    {
        var question = Question();

        question.Pad(0, Start, made: true);
        now += 5000;
        question.Pad(1, Start, made: true);
        question.Played(MenuOpenCue);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void OffSaysNothing()
    {
        on = false;
        var question = Question();

        question.Pad(0, Start, made: true);
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }

    // The held buttons are tracked while off, so Start held as the setting went off and pressed again after is a press.
    [Fact]
    public void APressAfterTurningOnIsHeard()
    {
        var question = Question();
        question.Pad(0, Start, made: true);
        on = false;
        question.Pad(0, 0, made: true);
        on = true;
        now += 5000;

        question.Pad(0, Start, made: true);
        question.Played(MenuOpenCue);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void TheOpenSaysTheQuestionWithPadButtons()
    {
        Question().Opened();

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Skip scene? A to skip, B to keep watching.", said.Text);
        Assert.Equal(SpeechKind.Navigation, said.Kind); // #1326
        Assert.True(said.Interrupt);
    }

    [Fact]
    public void TheKeyboardsGlyphsNameItsKeys()
    {
        glyphDevice = 2;

        Question().Opened();

        Assert.Equal("Skip scene? Space to skip, C to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void TheKeyboardsConfirmIsTheKeyItIsBoundTo()
    {
        // #1506: Confirm (input action 4) rebound from Space to E.
        glyphDevice = 2;
        var live = new Dictionary<int, ActionBinding> { [4] = new(A, 1, 0x45) };
        var question = new SkipSceneQuestion(announcer, new LastInputDevice(() => glyphDevice), () => now, () => on)
        {
            KeyNames = new BoundKeys(() => live, _ => null),
        };

        question.Opened();

        Assert.Equal("Skip scene? E to skip, C to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void TheKeyboardsBackIsTheKeyCancelIsBoundTo()
    {
        // #1506: Cancel (input action 5) rebound from C to X.
        glyphDevice = 2;
        var live = new Dictionary<int, ActionBinding> { [5] = new(A, 1, 0x58) };
        var question = new SkipSceneQuestion(announcer, new LastInputDevice(() => glyphDevice), () => now, () => on)
        {
            KeyNames = new BoundKeys(() => live, _ => null),
        };

        question.Opened();

        Assert.Equal("Skip scene? Space to skip, X to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void AClearedCancelSaysEscapeWhichAlwaysGoesBack()
    {
        glyphDevice = 2;
        var live = new Dictionary<int, ActionBinding> { [5] = new(A, 1, ActionBindings.Unbound) };
        var question = new SkipSceneQuestion(announcer, new LastInputDevice(() => glyphDevice), () => now, () => on)
        {
            KeyNames = new BoundKeys(() => live, _ => null),
        };

        question.Opened();

        Assert.Equal("Skip scene? Space to skip, Escape to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void ThePadsButtonsAreTheOnesConfirmAndCancelAreBoundTo()
    {
        // #1506 by ear on main 975bd96f: Confirm and Cancel swapped on the pad still said "A to skip, B to keep watching".
        glyphDevice = 0;
        var live = new Dictionary<int, ActionBinding> { [4] = new(0x2000, 1, 0x20), [5] = new(A, 1, 0x43) };
        var question = new SkipSceneQuestion(announcer, new LastInputDevice(() => glyphDevice), () => now, () => on)
        {
            KeyNames = new BoundKeys(() => live, _ => null),
        };

        question.Opened();

        Assert.Equal("Skip scene? B to skip, A to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void ClearedPadButtonsSayTheirActions()
    {
        glyphDevice = 0;
        var live = new Dictionary<int, ActionBinding> { [4] = new(0, 1, 0x20), [5] = new(0, 1, 0x43) };
        var question = new SkipSceneQuestion(announcer, new LastInputDevice(() => glyphDevice), () => now, () => on)
        {
            KeyNames = new BoundKeys(() => live, _ => null),
        };

        question.Opened();

        Assert.Equal("Skip scene? Confirm to skip, back to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void BeforeAnyPressTheQuestionNamesNoDevice()
    {
        // #1508: a fixed Button Display (1) names no device, and nothing has been pressed.
        glyphDevice = 1;

        Question().Opened();

        Assert.Equal("Skip scene? Confirm to skip, back to keep watching.", Assert.Single(announcer.Said).Text);
    }

    // 2026-11-29b at 1426775 ms: Start, then cue 4 in the same millisecond.
    [Fact]
    public void AStartPressWithTheMenuCueSaysTheQuestion()
    {
        var question = Question();

        question.Pad(0, Start, made: true);
        now += 1;
        question.Played(MenuOpenCue);

        Assert.Equal("Skip scene? A to skip, B to keep watching.", Assert.Single(announcer.Said).Text);
    }

    [Fact]
    public void TheCueBeforeThePadReadCountsToo()
    {
        var question = Question();

        question.Played(MenuOpenCue);
        question.Pad(0, Start, made: true);

        Assert.Single(announcer.Said);
    }

    // 2026-11-29b at 1418234 ms: Start before the movie loaded played no cue; cue 4 is also the shared menu sound.
    [Fact]
    public void AStartPressWithoutTheCueOrTheCueWithoutStartSaysNothing()
    {
        var question = Question();

        question.Pad(0, Start, made: true);
        question.Pad(0, 0, made: true);
        now += 2000;
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnotherCueOrButtonSaysNothing()
    {
        var question = Question();

        question.Pad(0, A, made: true);
        question.Played(2107);
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void HoldingStartIsOnePress()
    {
        var question = Question();

        question.Pad(0, Start, made: true);
        question.Played(MenuOpenCue);
        question.Pad(0, Start, made: true);
        question.Played(MenuOpenCue);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void AReadTheGameDidNotTakeIsNoPress()
    {
        var question = Question();

        question.Pad(0, Start, made: false);
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }

    // 2026-11-29b: Start at 1434390 ms closed the menu (no cue), Start at 1435005 ms opened it again with cue 4.
    [Fact]
    public void EachReopenSaysTheQuestionAgain()
    {
        var question = Question();

        question.Pad(0, Start, made: true);
        question.Played(MenuOpenCue);
        question.Pad(0, 0, made: true);
        now += 8000;
        question.Pad(0, Start, made: true);
        question.Pad(0, 0, made: true);
        now += 600;
        question.Pad(0, Start, made: true);
        question.Played(MenuOpenCue);

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void ThePadReadIsHandedOnUnchanged()
    {
        var question = Question();

        Assert.Equal(Start | A, question.Pad(0, Start | A, made: true));
        Assert.Equal([1, 2], question.Keys([1, 2]));
        Assert.Equal([Escape], question.Keys([Escape]));
    }

    // 2026-12-01c (F8 mark 36): Escape at 4176920 ms opened the menu, cue 4 at 4176921 ms.
    [Fact]
    public void EscapeWithTheMenuCueSaysTheQuestion()
    {
        var question = Question();

        question.Keys([Escape]);
        question.Played(MenuOpenCue);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void HoldingEscapeIsOnePress()
    {
        var question = Question();

        question.Keys([Escape]);
        question.Played(MenuOpenCue);
        now += 5000;
        question.Keys([Escape]);
        question.Played(MenuOpenCue);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void AnotherKeyWithTheCueSaysNothing()
    {
        var question = Question();

        question.Keys([0x0D]);
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void EscapeWhileOffIsHeardOnceTurnedOn()
    {
        on = false;
        var question = Question();

        question.Keys([Escape]);
        question.Keys([]);
        on = true;
        question.Keys([Escape]);
        question.Played(MenuOpenCue);

        Assert.Single(announcer.Said);
    }

    // #1540, Debug log 2026-12-04b: a mouse click opened the menu with no press, at 723016 ms the movie pause
    // (id 10, on) and cue 4 in the same millisecond.
    [Fact]
    public void TheMoviesPauseWithTheMenuCueSaysTheQuestion()
    {
        glyphDevice = 2;
        var question = Question();

        question.Paused(10, paused: true);
        question.Played(MenuOpenCue);

        Assert.Equal("Skip scene? Space to skip, C to keep watching.", Assert.Single(announcer.Said).Text);
    }

    // The same log: at 734511 ms ids 3, 4 and 5 paused with no cue and no menu.
    [Fact]
    public void APauseWithoutTheCueSaysNothing()
    {
        var question = Question();

        question.Paused(3, paused: true);
        question.Paused(4, paused: true);
        now += 5000;
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AResumeWithTheCueSaysNothing()
    {
        var question = Question();

        question.Paused(10, paused: false);
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }

    // At 725596 ms: Start, the pause, then cue 4 at 725599 ms; one open, said once.
    [Fact]
    public void StartThePauseAndTheCueSayTheQuestionOnce()
    {
        var question = Question();

        question.Pad(0, Start, made: true);
        question.Paused(10, paused: true);
        now += 3;
        question.Played(MenuOpenCue);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void APauseWhileOffSaysNothing()
    {
        on = false;
        var question = Question();

        question.Paused(10, paused: true);
        question.Played(MenuOpenCue);

        Assert.Empty(announcer.Said);
    }
}
