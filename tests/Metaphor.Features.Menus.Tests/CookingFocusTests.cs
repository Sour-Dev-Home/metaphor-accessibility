using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The base's cooking list and its confirm (#1917): each says its name and position on entering, then each
/// move's position; an empty list says so. Hook events in, announcements out.</summary>
[Trait("Category", "Unit")]
public sealed class CookingFocusTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MenuScreens screens = new(KnownScreens.All);

    public CookingFocusTests()
    {
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new CookingFocus(announcer));
        screens.Observe(new CookingConfirmFocus(announcer));
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private void Cursor(string screenClass, int index, int count, long manager = 0xa0) =>
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0,
            Flags: 0x47, screenClass, Count: count));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // The census listed both as unhandled: only "n of total" was said.
    [Fact]
    public void TheListAndItsConfirmSayTheirNamesThenPositions()
    {
        Cursor(CursorScreens.CookingClass, 0, 3);
        Cursor(CursorScreens.CookingClass, 1, 3);
        Cursor(CursorScreens.CookingConfirmClass, 0, 2, manager: 0xb0);
        Cursor(CursorScreens.CookingConfirmClass, 1, 2, manager: 0xb0);

        Assert.Equal(["Cooking, 1 of 3", "2 of 3", "Cook this?, 1 of 2", "2 of 2"], Said());
    }

    [Fact]
    public void AnEmptyListSaysThereIsNothingToCook()
    {
        Cursor(CursorScreens.CookingClass, 0, 0);

        Assert.Equal(["Cooking, nothing to cook"], Said());
    }
}
