using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>The battle round (#257, #262): the package's flags at <c>+0x250</c>, player turns at <c>+0x2d8</c> and its
/// Gui's (<c>+0x358</c>) Auto Battle byte at <c>+0x10</c>, read from a made-up memory; and the watch telling only
/// changes.</summary>
[Trait("Category", "Unit")]
public sealed class BattleRoundTests
{
    private const long Package = 0x10_0000;
    private const long Gui = 0x20_0000;

    private readonly Dictionary<long, long> addresses = [];
    private readonly Dictionary<long, int> numbers = [];
    private readonly List<(long Package, BattleRound Round)> heard = [];

    private long? Address(long at) => addresses.TryGetValue(at, out var value) ? value : null;

    private int? Number(long at) => numbers.TryGetValue(at, out var value) ? value : null;

    private void Holds(int flags, int turns, int? autoWord)
    {
        numbers[Package + BattleRound.FlagsAt] = flags;
        numbers[Package + BattleRound.PlayerTurnsAt] = turns;
        if (autoWord is { } word)
        {
            addresses[Package + BattleRound.GuiAt] = Gui;
            numbers[Gui + BattleRound.AutoBattleAt] = word;
        }
    }

    [Fact]
    public void ReadsTheFlagsTurnsAndTheGuisAutoBattleByte()
    {
        // The word holds the byte after it too (+0x11, the stop request); only the low byte is Auto Battle.
        Holds(BattleRound.RetryBit | 0x4000, 3, 0x0101);

        var round = BattleRound.Read(Package, Address, Number);

        Assert.Equal(new BattleRound(BattleRound.RetryBit | 0x4000, 3, true), round);
        Assert.True(round.Retrying);
    }

    [Fact]
    public void AnAutoBattleByteOfZeroIsOffEvenWithTheStopRequestSet()
    {
        Holds(0, 1, 0x0100);

        Assert.False(BattleRound.Read(Package, Address, Number).AutoBattle);
    }

    [Fact]
    public void NoGuiReadsAutoBattleAsUnknown()
    {
        Holds(0, 1, null);

        var round = BattleRound.Read(Package, Address, Number);

        Assert.Null(round.AutoBattle);
        Assert.False(round.Retrying);
    }

    [Fact]
    public void TheWatchTellsTheFirstFrameAndEachChangeOnly()
    {
        var watch = new BattleRoundWatch(new Heard(heard), Address, Number);
        Holds(0, 1, 0);

        watch.Frame(Package);
        watch.Frame(Package);
        Holds(0, 1, 1);
        watch.Frame(Package);
        watch.Frame(Package);

        Assert.Equal(
            [(Package, new BattleRound(0, 1, false)), (Package, new BattleRound(0, 1, true))],
            heard);
    }

    [Fact]
    public void TheWatchTellsANewPackageEvenWithTheSameRound()
    {
        var watch = new BattleRoundWatch(new Heard(heard), Address, Number);

        watch.Frame(0x40);
        watch.Frame(0x80);

        Assert.Equal([0x40L, 0x80L], heard.Select(each => each.Package));
    }

    [Fact]
    public void AnObserverThatWantsNothingCostsNoReadsAndHearsTheNextWantedFrameAsFirst()
    {
        var reads = 0;
        var listener = new Heard(heard) { Wants = false };
        var watch = new BattleRoundWatch(
            listener, at => { reads++; return Address(at); }, at => { reads++; return Number(at); });
        Holds(0, 1, 0);

        watch.Frame(Package);
        Assert.Equal(0, reads);
        Assert.Empty(heard);

        listener.Wants = true;
        watch.Frame(Package);
        Assert.Single(heard);
    }

    private sealed class Heard(List<(long, BattleRound)> into) : IBattleRoundObserver
    {
        public bool Wants { get; set; } = true;

        public bool Wanted => Wants;

        public void Round(long package, BattleRound round) => into.Add((package, round));
    }
}
