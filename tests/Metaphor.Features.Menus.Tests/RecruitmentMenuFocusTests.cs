using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The recruitment menu (#1917): "Recruitment menu" and the position on entering, then each move's position.
/// Hook events in, announcements out.</summary>
[Trait("Category", "Unit")]
public sealed class RecruitmentMenuFocusTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MenuScreens screens = new(KnownScreens.All);

    public RecruitmentMenuFocusTests()
    {
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new RecruitmentMenuFocus(announcer));
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private void Cursor(int index) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0, Flags: 0x47,
            CursorScreens.RecruitmentClass, Count: 2));

    // The census listed the menu as unhandled: only "n of total" was said.
    [Fact]
    public void EnteringSaysTheMenuThenEachMoveItsPosition()
    {
        Cursor(0);
        Cursor(1);

        Assert.Equal(["Recruitment menu, 1 of 2", "2 of 2"], announcer.Said.Select(said => said.Text));
    }
}
