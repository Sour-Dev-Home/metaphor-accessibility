using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The level-up point screen's yes/no dialog says its question before the focused choice (#1578): heard on
/// 2026-12-04 as only "Yes, 1 of 2". The question is known from the point screen's last focus, so the press or key that
/// opened the dialog doesn't matter. Cursor inputs in, announcements out; made-up message text only.</summary>
[Trait("Category", "Unit")]
public sealed class LevelUpConfirmQuestionTests
{
    private const string SystemSource =
        "@System_Choice_YESNO SEL 0\n{\nAye\nNay\n<WAIT>\n}\n\n" +
        "@System_LVUP_POINT_01\n{\nPoints are left. Stop?\n<WAIT>\n}\n\n" +
        "@System_LVUP_POINT_02\n{\nStop?\n<WAIT>\n}";
    private const string YesNoClass = "YesNoChoiceSample@ope@ui@app";
    private const string PointsClass = "ResultDistributionPointChoice@ope@ui@app";
    private const string QuickMenuClass = "InstantMenuChoice@ope@ui@app";
    private const int Settle = 0x1;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MenuScreens screens =
        new([YesNoDialogFocus.Screen, LevelUpFocus.Screen, QuickMenuFocus.Screen]);
    private long manager = 0x100;
    private bool on = true;

    public LevelUpConfirmQuestionTests()
    {
        var library = new MessageLibrary();
        var messages = new MessageEvents();
        messages.ObserveFiles(library);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 6, SystemSource));
        // After a battle: the menus read closed.
        screens.MenusRead(open: false);
        cursors.Observe(screens);
        var question = new LevelUpConfirmQuestion(() => on);
        screens.Observe(new YesNoDialogFocus(
            library, announcer, new TextCleaner(TextCleanerRules.None), new YesNoQuestions([question])));
        screens.Observe(question);
    }

    private void PointScreen(int row, int pointsLeft, bool distributing = true) =>
        cursors.Handled(new CursorInput(0xa0, 0x100, Settle, Result: 1, Top: row, Row: 0, 0x47, PointsClass, 5,
            LevelUp: Points(pointsLeft, distributing)));

    private void DialogOpens(int row = 0)
    {
        manager++;
        cursors.Handled(new CursorInput(manager, 0x100, Settle, Result: 1, Top: row, Row: 0, 0x46, YesNoClass, 2));
    }

    // The choice's bytes from +0x3e0 as LevelUpFocusTests lays them out: member, mode, the two five-counts, the shown
    // values and the points left.
    private static LevelUpPoints Points(int pointsLeft, bool distributing)
    {
        var bytes = new byte[LevelUpPoints.Length];
        BitConverter.GetBytes(1).CopyTo(bytes, 0x0);
        bytes[0x45] = distributing ? (byte)1 : (byte)0;
        BitConverter.GetBytes(5).CopyTo(bytes, 0x50);
        BitConverter.GetBytes(5).CopyTo(bytes, 0x78);
        for (var stat = 0; stat < 5; stat++)
        {
            BitConverter.GetBytes(10).CopyTo(bytes, 0x80 + (4 * stat));
        }
        BitConverter.GetBytes(pointsLeft).CopyTo(bytes, 0xb0);
        return LevelUpPoints.Of(bytes)!;
    }

    private string LastSaid() => announcer.Said[^1].Text;

    // The 2026-12-04 session: the last point spent on Luck, row 5 of 5, then the dialog on Yes.
    [Fact]
    public void WithNoPointsLeftTheDialogAsksToStop()
    {
        PointScreen(4, pointsLeft: 0);
        DialogOpens();

        Assert.Equal("Stop? Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void WithPointsLeftTheDialogSaysTheyAreLeft()
    {
        PointScreen(2, pointsLeft: 2);
        DialogOpens();

        Assert.Equal("Points are left. Stop? Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void TheQuestionIsSaidOnceNotOnTheNextMove()
    {
        PointScreen(4, pointsLeft: 0);
        DialogOpens();
        cursors.Handled(new CursorInput(manager, 0x100, Settle, Result: 1, Top: 1, Row: 0, 0x46, YesNoClass, 2));

        Assert.Equal("Nay, 2 of 2", LastSaid());
    }

    [Fact]
    public void ADialogOpenedAfterAnotherScreenSaysNoQuestion()
    {
        PointScreen(4, pointsLeft: 0);
        screens.MenusRead(open: true);
        cursors.Handled(new CursorInput(0x90, 0x100, Settle, Result: 1, Top: 0, Row: 0, 0x46, QuickMenuClass, 8));
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void OutsideDistributingThereIsNoQuestion()
    {
        PointScreen(0, pointsLeft: 0, distributing: false);
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }

    [Fact]
    public void WithTheSettingOffThereIsNoQuestion()
    {
        on = false;
        PointScreen(4, pointsLeft: 0);
        DialogOpens();

        Assert.Equal("Aye, 1 of 2", LastSaid());
    }
}
