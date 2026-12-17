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

    // #1761: nothing leaves battle's skill list, so a row on a screen shown outside the menus is forgotten once that
    // screen is no longer shown, and stays forgotten if it is shown again with no new line.
    [Fact]
    public void ARowOnAScreenOutsideTheMenusIsForgottenOnceItIsNoLongerShown()
    {
        var skills = new Screen("Skills", "BTL_SkillSelect@test", OutsideMenus: true);
        var shown = true;
        memory.Shown = screenClass => screenClass != skills.ScreenClass || shown;
        memory.Observe(new ScreenEvent(ScreenChange.Entered, skills, skills.ScreenClass, 0));
        tap.Announce(new Announcement("Skills, Spark, 4 MP, 1 of 2", Interrupt: true));

        Assert.Equal("Skills, Spark, 4 MP, 1 of 2", memory.Said);
        shown = false;
        Assert.Null(memory.Said);
        shown = true;
        Assert.Null(memory.Said);

        // A line said late, for a name fetched after the list went, is dropped once the list is still gone.
        shown = false;
        tap.Announce(new Announcement("Skills, Gust, 6 MP, 2 of 2", Interrupt: true));
        Assert.Null(memory.Said);
    }

    // #1761: the shop's quantity box says its first line before the menu screens enter it.
    [Fact]
    public void ARowOfANamedScreenOutlivesTheScreenBeforeItButNotItsOwn()
    {
        var box = memory.Tap(inner, screenClass: "Box@test");
        memory.Observe(Event(ScreenChange.Entered));
        box.Announce(new Announcement("1, total 120 money", Interrupt: true));

        memory.Observe(Event(ScreenChange.Left));
        memory.Observe(new ScreenEvent(ScreenChange.Entered, null, "Box@test", 0));
        Assert.Equal("1, total 120 money", memory.Said);

        memory.Observe(new ScreenEvent(ScreenChange.Left, null, "Box@test", 0));
        Assert.Null(memory.Said);

        box.Announce(new Announcement("1, total 120 money", Interrupt: true));
        memory.Observe(Event(ScreenChange.Entered));
        Assert.Null(memory.Said);
    }

    [Fact]
    public void ATapThatIsOffRemembersNothingAndStillSaysTheLine()
    {
        memory.Tap(inner, () => false).Announce(new Announcement("Row", Interrupt: true));

        Assert.Null(memory.Said);
        Assert.Single(inner.Said);
    }

    // #1761: the Status page has no cursor record, so its own line ends the row of the screen behind it.
    [Fact]
    public void AnEndingLineForgetsTheRow()
    {
        tap.Announce(new Announcement("Row", Interrupt: true));

        memory.Ending(inner).Announce(new Announcement("Status, Someone", Interrupt: true));

        Assert.Null(memory.Said);
        Assert.Equal(2, inner.Said.Count);
    }

    [Fact]
    public void ARowOnAMenuScreenIsKeptWhateverShownSays()
    {
        memory.Shown = _ => false;
        memory.Observe(Event(ScreenChange.Entered));
        tap.Announce(new Announcement("Row", Interrupt: true));

        Assert.Equal("Row", memory.Said);
    }
}
