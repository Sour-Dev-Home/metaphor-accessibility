using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Battle's Move screen (<c>BTL_OrderMove</c>, #1917's census): "Move" and the position on entering, the
/// position on each move, while the menus read closed; before it, the unknown-screen focus said the position alone.
/// </summary>
[Trait("Category", "Unit")]
public sealed class BattleMoveFocusTests
{
    private const string MoveClass = "BTL_OrderMove@ope@ui@app";

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();

    public BattleMoveFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: false);
        cursors.Observe(screens);
        screens.Observe(new BattleMoveFocus(announcer));
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private void Cursor(int index, int count) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: index, Row: 0, Flags: 0x46,
            MoveClass, count));

    [Fact]
    public void TheMoveScreenSaysItsNameThenEachPosition()
    {
        Cursor(0, 2);
        Cursor(1, 2);

        Assert.Equal(["Move, 1 of 2", "2 of 2"], announcer.Said.Select(said => said.Text));
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }
}
