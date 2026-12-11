using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The prep screen before setting out (#1917): "Prep screen" and the position on entering, then each move's
/// position. Hook events in, announcements out.</summary>
[Trait("Category", "Unit")]
public sealed class PrepScreenFocusTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MenuScreens screens = new(KnownScreens.All);

    public PrepScreenFocusTests()
    {
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new PrepScreenFocus(announcer));
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private void Cursor(int index) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0, Flags: 0x47,
            CursorScreens.PrepClass, Count: 3));

    // The census listed the screen as unhandled: only "n of total" was said.
    [Fact]
    public void EnteringSaysTheScreenThenEachMoveItsPosition()
    {
        Cursor(0);
        Cursor(1);
        Cursor(2);

        Assert.Equal(["Prep screen, 1 of 3", "2 of 3", "3 of 3"], announcer.Said.Select(said => said.Text));
    }
}
