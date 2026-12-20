using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Item screen's refused use and use result (#158): screen events and the game's UI sounds in,
/// announcements out, over a fake party; made-up names and values.</summary>
[Trait("Category", "Unit")]
public sealed class ItemUseSpeechTests
{
    private const int DecideCue = 1;
    private const int HealCue = 30;

    private readonly RecordingAnnouncer announcer = new();
    private readonly List<PartyMember> members = [];
    private readonly ItemUseSpeech speech;
    private int? target = 2;
    private bool on = true;

    private sealed class FakeParty(List<PartyMember> members) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => members;

        public PartyMember? Member(int unit) => members.FirstOrDefault(member => member.Unit == unit);
    }

    public ItemUseSpeechTests()
    {
        members.Add(new PartyMember(0, 1, 200, null, Mp: 30, Flags: 1));
        members.Add(new PartyMember(1, 2, 120, 410, Mp: 12, Flags: 1));
        speech = new ItemUseSpeech(announcer, new FakeParty(members), () => target,
            unit => unit switch { 1 => "Wren", 2 => "Tamsin", _ => null })
        {
            On = () => on,
        };
    }

    private void Focus(Screen screen, int index = 1) =>
        speech.Observe(new ScreenEvent(ScreenChange.FocusMoved, screen, screen.ScreenClass, index, 8));

    private void Set(int unit, int hp, int? mp = null)
    {
        var at = members.FindIndex(member => member.Unit == unit);
        members[at] = members[at] with { Hp = hp, Mp = mp ?? members[at].Mp };
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // #158: a refused use on a target played only the buzzer (docs/findings/camp-item-use-sounds-logged.md).
    [Fact]
    public void TheBuzzerOnATargetSaysCantUseAndItsHpAndMp()
    {
        Set(2, 410);
        Focus(ItemFocus.Target);
        speech.Played(ItemUseSpeech.RefuseCue);

        Assert.Equal(["Can't use, 410 max HP, 12 MP"], Said());
        Assert.True(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void TheBuzzerWithTheMaximumUnknownSaysTheTargetsHpAndMp()
    {
        target = 1;
        Focus(ItemFocus.Target, 0);
        speech.Played(ItemUseSpeech.RefuseCue);

        Assert.Equal(["Can't use, 200 HP, 30 MP"], Said());
    }

    [Fact]
    public void TheBuzzerOnTheItemListSaysCantUse()
    {
        Focus(ItemFocus.List);
        speech.Played(ItemUseSpeech.RefuseCue);

        Assert.Equal(["Can't use"], Said());
    }

    [Fact]
    public void AUseSaysOnlyWhatChangedOnTheTarget()
    {
        Focus(ItemFocus.Target);
        Set(2, 240);
        speech.Played(DecideCue);
        speech.Played(HealCue);

        Assert.Equal(["HP up 120 to 240 of 410"], Said());
        Assert.False(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void AUseOnTheWholePartyNamesEachMember()
    {
        Focus(ItemFocus.Target);
        Set(1, 250, mp: 40);
        Set(2, 170);
        speech.Played(DecideCue);

        Assert.Equal(["Wren, HP up 50 to 250, MP up 10 to 40. Tamsin, HP up 50 to 170 of 410"], Said());
    }

    [Fact]
    public void AChangeTheSoundsMissedIsSaidAtTheNextFocus()
    {
        Focus(ItemFocus.Target);
        speech.Played(DecideCue);
        speech.Played(HealCue);
        Set(2, 410);
        Focus(ItemFocus.Target, 2);

        Assert.Equal(["HP up 290 to 410 max"], Said());
    }

    [Fact]
    public void MovesBackPressesAndOtherScreensSayNothing()
    {
        Focus(ItemFocus.Target);
        Set(2, 240);
        speech.Played(ItemUseSpeech.MoveCue);
        speech.Played(ItemUseSpeech.CancelCue);
        speech.Observe(new ScreenEvent(ScreenChange.Entered, null, "RootMenuChoice@ope@ui@app", 1, 9));
        speech.Played(ItemUseSpeech.RefuseCue);
        speech.Played(DecideCue);

        Assert.Empty(Said());
    }

    [Fact]
    public void AfterTheMenusCloseTheBuzzerSaysNothing()
    {
        Focus(ItemFocus.Target);
        speech.Observe(new ScreenEvent(ScreenChange.Left, ItemFocus.Target, ItemFocus.Target.ScreenClass, 1, 8));
        speech.Played(ItemUseSpeech.RefuseCue);

        Assert.Empty(Said());
    }

    [Fact]
    public void WhileOffNothingIsSaid()
    {
        on = false;
        Focus(ItemFocus.Target);
        speech.Played(ItemUseSpeech.RefuseCue);

        Assert.Empty(Said());
    }
}
