using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The focused row the repeat binding says again (#1305): the last focus line of the menus that speak through
/// its tap, forgotten when a screen is left and silent while Key Configuration waits for a key.</summary>
[Trait("Category", "Unit")]
public sealed class FocusedRowMemoryTests
{
    private static readonly Screen Page = new("Key Configuration", "KeyConfig@test");

    private readonly RecordingAnnouncer inner = new();
    private readonly FocusedRowMemory memory = new();
    private readonly IAnnouncer tap;

    public FocusedRowMemoryTests() => tap = memory.Tap(inner);

    private static ScreenEvent Event(ScreenChange change) => new(change, Page, "KeyConfig@test", 0);

    [Fact]
    public void AFocusLineIsRememberedAndStillSaid()
    {
        tap.Announce(new Announcement("Move Character (Back), key S", Interrupt: true));

        Assert.Equal("Move Character (Back), key S", memory.Said);
        Assert.Single(inner.Said);
    }

    [Fact]
    public void TheLatestLineWinsAndNavigationLinesCount()
    {
        tap.Announce(new Announcement("One", Interrupt: true));
        tap.Announce(new Announcement("Two", Interrupt: true) { Kind = SpeechKind.Navigation });

        Assert.Equal("Two", memory.Said);
    }

    [Fact]
    public void QueuedHelpKeyAndPrivateLinesAreNotRemembered()
    {
        tap.Announce(new Announcement("Row", Interrupt: true));
        tap.Announce(new Announcement("A queued line", Interrupt: false));
        tap.Announce(new Announcement("A help line", Interrupt: true) { Kind = SpeechKind.Help });
        tap.Announce(new Announcement("A key line", Interrupt: true) { Kind = SpeechKind.Key });
        tap.Announce(new Announcement("A name", Interrupt: true, Private: true));

        Assert.Equal("Row", memory.Said);
    }

    // #1760: a screen closed to the field raises no Left, so the dialogue forgets the row when free roam is read.
    [Fact]
    public void ForgetEndsTheRowAndTheOnScreenHandleForwardsIt()
    {
        tap.Announce(new Announcement("Row", Interrupt: true));
        var onScreen = new FocusedRowOnScreen(() => memory.Said, memory.Forget);

        onScreen.Forget();

        Assert.Null(onScreen.Said);
    }

    [Fact]
    public void AScreenLeftForgetsTheRowButAMoveDoesNot()
    {
        tap.Announce(new Announcement("Row", Interrupt: true));

        memory.Observe(Event(ScreenChange.FocusMoved));
        Assert.Equal("Row", memory.Said);

        memory.Observe(Event(ScreenChange.Left));
        Assert.Null(memory.Said);
    }

    [Fact]
    public void WhileBlockedItSaysNothingAndThenTheRowAgain()
    {
        var waiting = true;
        memory.Blocked = () => waiting;
        tap.Announce(new Announcement("Move Character (Back), key S", Interrupt: true));

        Assert.Null(memory.Said);
        waiting = false;
        Assert.Equal("Move Character (Back), key S", memory.Said);
    }
}
