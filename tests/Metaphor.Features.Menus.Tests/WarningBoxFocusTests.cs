using Metaphor.Core.Announcements;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Party list's warning box says "Warning", never a bare number (#1417). Replays the cursor records of the
/// 2026-12-04 session (build 548ddc95, 1461512 to 1463820 ms): on Party (count 8) at index 1 the box's cursor settles
/// with count 0 and flags 0x42, settles again while open, closes back to Party, and opens again the same way.</summary>
[Trait("Category", "Unit")]
public sealed class WarningBoxFocusTests
{
    private const string PartyClass = "StatusCharaSelChoice@ope@ui@app";
    private const string WarningClass = "CommonWarningChoiceWithLayout@ope@ui@app";
    private const long Party = 0x13c087c80;
    private const long Box = 0x13ef281d0;
    private const int Settle = 0x1;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors;
    private long now;
    private readonly List<string> unknown = [];

    public WarningBoxFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new WarningBoxFocus(announcer));
        screens.Observe(new UnknownScreenFocus(announcer, new UnknownValues(unknown.Add)));
    }

    private void Cursor(long manager, string screenClass, int row, int count, int flags) =>
        cursors.Handled(new CursorInput(
            manager, ClassRva: 0x100, Settle, Result: 1, Top: row, Row: 0, flags, screenClass, count));

    private void OnParty(long at)
    {
        now = at;
        Cursor(Party, PartyClass, row: 1, count: 8, flags: 0x46);
    }

    private void BoxSettles(long at)
    {
        now = at;
        Cursor(Box, WarningClass, row: 0, count: 0, flags: 0x42);
    }

    [Fact]
    public void TheWarningBoxSaysWarningOnceEachTimeItOpens()
    {
        // The logged settles at 1461530 and 1462924 ms; the return to Party and the second opening, before 1463820 ms.
        OnParty(1461512);
        BoxSettles(1461530);
        BoxSettles(1462924);
        OnParty(1463300);
        BoxSettles(1463820);

        Assert.Equal(
            [new Announcement("Warning", Interrupt: true), new Announcement("Warning", Interrupt: true)],
            announcer.Said);
    }

    [Fact]
    public void TheWarningBoxIsAKnownScreenSoNoPositionIsSaid()
    {
        OnParty(1461512);
        BoxSettles(1461530);

        Assert.DoesNotContain(announcer.Said, said => said.Text.Any(char.IsDigit));
        Assert.Empty(unknown);
    }

    [Fact]
    public void AWarningBoxWithRowsAlsoSaysItsPositions()
    {
        // Not seen in a log: another box sharing the class with two rows.
        OnParty(1461512);
        now = 1461530;
        Cursor(Box, WarningClass, row: 0, count: 2, flags: 0x42);
        now = 1461600;
        Cursor(Box, WarningClass, row: 1, count: 2, flags: 0x42);

        Assert.Equal(["Warning, 1 of 2", "2 of 2"], announcer.Said.Select(said => said.Text));
    }
}
