using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;

namespace Metaphor.Features.Battle.Tests;

/// <summary>Formation in battle (#259): a party member's Formation bit flipping between reads soon after a Formation
/// press is said once, as the row it names (#2145). Made-up flags only.</summary>
[Trait("Category", "Unit")]
public sealed class FormationWatchTests
{
    private const int Back = PartyMember.BackRowBit;
    private const int DpadUp = 0x0010;
    private const int DpadDown = 0x0040;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly Party party = new();
    private readonly Scene scene = new() { On = true };
    private readonly List<string> logged = [];
    private readonly FormationWatch watch;

    public FormationWatchTests() => watch = new FormationWatch(
        party, scene, announcer, time, (slot, unit, rest) => $"Member {slot} of {unit}, {rest}")
    {
        Log = logged.Add,
    };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private static PartyMember Member(int slot, int unit, int flags) => new(slot, unit, 100, null, 10, flags);

    // Input reads, one each 50 ms frame, over the given time, with the pad's buttons and the keys held.
    private void Frames(long milliseconds, FormationWatch? other = null, int buttons = 0, int[]? keys = null)
    {
        var on = other ?? watch;
        for (var at = 0L; at < milliseconds; at += 50)
        {
            time.Advance(50);
            on.Keys(keys ?? []);
            on.Pad(0, buttons, made: true);
        }
    }

    // A press of the Formation button, held a frame, as the player moves the member whose turn it is.
    private void Press(FormationWatch? other = null, int buttons = DpadDown) => Frames(50, other, buttons);

    [Fact]
    public void AFlippedBitIsSaidOnceAndTheFirstReadSaysNothing()
    {
        party.Now = [Member(0, 1, 0x10), Member(1, 5, Back | 0x10)];
        Frames(500);
        Press();
        party.Now = [Member(0, 1, Back | 0x10), Member(1, 5, Back | 0x10)];
        Frames(500);

        Assert.Equal(["Member 0 of 1, back row"], Said());
        Assert.True(Assert.Single(announcer.Said).Interrupt);
        Assert.Contains("slot=0 unit=1 bit False -> True", logged);
    }

    // #1669: the Party screen's toggle line says the row, so "row changed" isn't said over it.
    [Fact]
    public void ARowSaidElsewhereIsNotSaidAgain()
    {
        var quiet = new FormationWatch(
            party, scene, announcer, time, (slot, unit, rest) => $"Member {slot} of {unit}, {rest}")
        {
            RowSaidElsewhere = unit => unit == 1,
        };
        party.Now = [Member(0, 1, 0x10), Member(1, 5, 0x10)];
        Frames(500, quiet);
        Press(quiet);
        party.Now = [Member(0, 1, Back | 0x10), Member(1, 5, Back | 0x10)];
        Frames(500, quiet);

        Assert.Equal(["Member 1 of 5, back row"], Said());
    }

    [Fact]
    public void ASwapSaysWhoCameInForWhomAndOtherFlagsDontCount()
    {
        var named = new FormationWatch(
            party, scene, announcer, time, (slot, unit, rest) => $"Member {slot} of {unit}, {rest}")
        {
            Log = logged.Add,
            NameOf = unit => unit == 5 ? "Hulkenberg" : null,
        };
        party.Now = [Member(0, 1, 0), Member(1, 5, 0)];
        Frames(500, named);
        party.Now = [Member(0, 1, 0x1), Member(1, 3, Back)];
        Frames(500, named);

        Assert.Equal(["Member 1 of 3, in for Hulkenberg"], Said());
        Assert.Contains("slot=1 unit 5 -> 3 bit=True", logged);
    }

    [Fact]
    public void ASwapWithNoNameForTheMemberTakenOutSaysSwappedIn()
    {
        party.Now = [Member(0, 1, 0)];
        Frames(500);
        party.Now = [Member(0, 4, 0)];
        Frames(500);

        Assert.Equal(["Member 0 of 4, swapped in"], Said());
    }

    [Fact]
    public void OutsideABattleNothingIsReadAndANewBattleStartsAfresh()
    {
        scene.On = false;
        party.Now = [Member(0, 1, 0)];
        Frames(1_500);
        Assert.Equal(0, party.Reads);

        scene.On = true;
        Frames(1_500);
        scene.On = false;
        Frames(1_500);
        // Between battles the row changed, as in the camp menu: the next battle's first read says nothing.
        party.Now = [Member(0, 1, Back)];
        scene.On = true;
        Frames(1_500);

        Assert.Empty(Said());
    }

    // #2145: as a battle ends (the level-up screen, 2026-12-17) the game clears the bits with no press: not said.
    [Fact]
    public void AFlipWithNoFormationPressIsLoggedButNotSaid()
    {
        party.Now = [Member(0, 1, Back), Member(2, 10, Back)];
        Frames(500);
        Frames(50, buttons: 0x1000);
        party.Now = [Member(0, 1, 0), Member(2, 10, 0)];
        Frames(500);

        Assert.Empty(Said());
        Assert.Contains("slot=0 unit=1 bit True -> False unpressed", logged);
    }

    [Fact]
    public void APressLongBeforeTheFlipDoesntCount()
    {
        party.Now = [Member(0, 1, Back)];
        Frames(500);
        Press(buttons: DpadUp);
        Frames(FormationWatch.PressMilliseconds + 200);
        party.Now = [Member(0, 1, 0)];
        Frames(500);

        Assert.Empty(Said());
    }

    [Fact]
    public void UpOnThePadOrTheBoundKeyCountsAndClearingTheBitIsTheFrontRow()
    {
        party.Now = [Member(0, 1, Back)];
        Frames(500);
        Press(buttons: DpadUp);
        party.Now = [Member(0, 1, 0)];
        Frames(500);
        Frames(50, keys: [GameActions.FormationDown.DefaultKey]);
        party.Now = [Member(0, 1, Back)];
        Frames(500);

        Assert.Equal(["Member 0 of 1, front row", "Member 0 of 1, back row"], Said());
    }

    // #2145: the game's stance banner after the move names no one; the row line just said is who.
    [Fact]
    public void ARowSaidRecentlyIsTold()
    {
        party.Now = [Member(0, 1, 0)];
        Frames(500);
        Assert.False(watch.RowSaidRecently());
        Press();
        party.Now = [Member(0, 1, Back)];
        Frames(250);

        Assert.True(watch.RowSaidRecently());
        Frames(FormationWatch.RecentMilliseconds);
        Assert.False(watch.RowSaidRecently());
    }

    [Fact]
    public void ThePartyIsReadAtMostEveryReadInterval()
    {
        party.Now = [Member(0, 1, 0)];
        Frames(1_000);

        Assert.InRange(party.Reads, 1, (int)(1_000 / FormationWatch.ReadEveryMilliseconds) + 1);
    }

    private sealed class Party : IBattleParty
    {
        public IReadOnlyList<PartyMember> Now { get; set; } = [];

        public int Reads { get; private set; }

        public IReadOnlyList<PartyMember> Members()
        {
            Reads++;
            return Now;
        }
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; }

        public bool InBattle() => On;
    }
}
