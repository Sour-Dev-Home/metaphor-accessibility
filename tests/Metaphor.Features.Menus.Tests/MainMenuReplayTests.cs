using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Replay;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The main menu and the unknown-screen fallback (#97) against a recorded session (#149): replays a fixture
/// under <c>tests/fixtures/sessions/</c> through the cursor seam, as the hooks feed it, with the menu features wired as
/// the mod wires them, and checks what was announced, in what order.</summary>
[Trait("Category", "Unit")]
public sealed class MainMenuReplayTests
{
    private readonly RecordingAnnouncer announcer = new();

    private void Replay(string scenario)
    {
        var screens = new MenuScreens(KnownScreens.All);
        // The fixture predates the menus-open read (#268); the main menu and the screens it opens read open (session 6).
        screens.MenusRead(open: true);
        var cursors = new CursorEvents();
        screens.Observe(new MainMenuFocus(announcer));
        screens.Observe(new SystemMenuFocus(new MessageSerials([]), announcer, new TextCleaner(TextCleanerRules.None)));
        screens.Observe(new YesNoDialogFocus(new MessageLibrary(), announcer, new TextCleaner(TextCleanerRules.None)));
        screens.Observe(new ItemFocus(announcer));
        screens.Observe(new EquipmentFocus(announcer));
        var party = new PartyFocus(new MessageSerials([]), announcer, new TextCleaner(TextCleanerRules.None))
        {
            MillisecondsNow = () => Environment.TickCount64,
        };
        screens.Observe(party);
        screens.Observe(new UnknownScreenFocus(announcer));
        cursors.Observe(party);
        cursors.Observe(screens);
        var fixture = SessionFixture.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sessions", scenario)));
        fixture.Replay(new MessageEvents(), cursors);
    }

    [Fact]
    public void TheMainMenuIsSpokenByPositionAndEachScreenItOpensByItsFocus()
    {
        Replay("main-menu-screen-class.txt");

        // The run of 2026-11-17 (build 548ddc95): the main menu from its third entry to System, which opens; inputs
        // without a class (skipped) and a Yes/No dialog, spoken by its position as the fixture compiles no choice text
        // (#549); back on the main menu, Equipment, Party and Item opened from their entries (3, 4 and 2), each saying
        // its name and position (#216, #217, #218); then System again.
        Assert.Equal(
            [
                "Menu, Equipment, 3 of 9", "Party, 4 of 9", "Follower, 5 of 9", "Quest, 6 of 9", "Calendar, 7 of 9",
                "Memorandum, 8 of 9", "System, 9 of 9", "System, 1",
                "1 of 2",
                "Menu, Equipment, 3 of 9", "Party, 4 of 9", "Follower, 5 of 9", "Party, 4 of 9", "Equipment, 3 of 9", "Equipment, 1",
                "Menu, Party, 4 of 9", "Party, 1",
                "Menu, Equipment, 3 of 9", "Item, 2 of 9", "Item, 1",
                "Menu, Equipment, 3 of 9", "Party, 4 of 9", "Follower, 5 of 9", "Quest, 6 of 9", "Calendar, 7 of 9",
                "Memorandum, 8 of 9", "System, 9 of 9", "System, 1", "2", "1", "2", "1",
            ],
            announcer.Said.Select(said => said.Text));
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }
}
