using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Skill and Party screens keep saying their position while their tested speech is off (spec #211, #215,
/// #218), and leave it to their feature when it is on. Hook events in, announcements out; made-up numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class TestedScreensFallbackTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private bool on;

    public TestedScreensFallbackTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new TestedScreensFallback([.. SkillFocus.Screens, .. PartyFocus.Screens], () => on, announcer));
    }

    private void Cursor(string screenClass, int index, int? count) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, count));

    [Fact]
    public void OffTheScreensSayTheirPosition()
    {
        Cursor(SkillFocus.Characters.ScreenClass, 0, count: 8);
        Cursor(SkillFocus.Characters.ScreenClass, 1, count: 8);
        Cursor(PartyFocus.Tactics.ScreenClass, 2, count: 6);

        Assert.Equal(["1 of 8", "2 of 8", "3 of 6"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void OnTheScreensAreLeftToTheirFeature()
    {
        on = true;
        Cursor(PartyFocus.Party.ScreenClass, 0, count: 4);

        Assert.Empty(announcer.Said);
    }
}
