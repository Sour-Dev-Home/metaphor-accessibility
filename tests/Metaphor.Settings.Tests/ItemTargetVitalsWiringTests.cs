using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The Item screen's target HP and MP (#158), composed as the mod composes it: the menus module gives the item
/// focus the party's units, and the testing setting turns it on. Fails if its wiring is removed. Made-up values.</summary>
[Trait("Category", "Unit")]
public sealed class ItemTargetVitalsWiringTests
{
    private readonly RecordingAnnouncer announcer = new();

    private sealed class OneMember : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [new PartyMember(0, 1, 300, 300, Mp: 50)];
    }

    private string TargetRow(string speech)
    {
        // The menu-keys tip is heard already: saying it writes the settings file, which these tests have none of.
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { " + speech + " } }",
            party: new OneMember());
        composed.Screens.MenusRead(open: true);
        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            ItemFocus.Target.ScreenClass, Count: 4));
        return announcer.Said[^1].Text;
    }

    [Fact]
    public void OnTheProtagonistsRowSaysHisHpAndMp() =>
        Assert.Contains("300 max HP, 50 MP", TargetRow("\"itemTargetVitals\": true"), StringComparison.Ordinal);

    [Fact]
    public void OffByDefaultTheRowSaysNeither() =>
        Assert.DoesNotContain("HP", TargetRow("\"itemMenu\": true"), StringComparison.Ordinal);

    // #158: the buzzer on a target reaches the use speech through the UI sounds, with the target values on.
    private string? Refused(string speech)
    {
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"tipsHeard\": [\"menu-keys\"], \"speech\": { " + speech + " } }",
            party: new OneMember());
        composed.Screens.MenusRead(open: true);
        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            ItemFocus.Target.ScreenClass, Count: 4));
        var before = announcer.Said.Count;
        composed.Ports.GameCues.Played(ItemUseSpeech.RefuseCue);
        return announcer.Said.Count == before ? null : announcer.Said[^1].Text;
    }

    [Fact]
    public void TheBuzzerOnATargetSaysCantUseAndItsHpAndMp() =>
        Assert.Equal("Can't use, 300 max HP, 50 MP", Refused("\"itemTargetVitals\": true"));

    [Fact]
    public void OffByDefaultTheBuzzerSaysNothing() =>
        Assert.Null(Refused("\"itemMenu\": true"));
}
