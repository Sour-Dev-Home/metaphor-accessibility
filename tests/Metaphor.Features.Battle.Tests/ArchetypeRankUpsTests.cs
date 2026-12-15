using System.Buffers.Binary;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The archetype rank-up screen after a battle (#1093): each unit's current archetype and rank at the start
/// wipe against the same after "Victory", a rise said once it holds. Hulkenberg's 9 to 10 is the 2026-11-30 by-ear
/// session's; the units' bytes and archetype numbers are made up.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeRankUpsTests
{
    private const int Hulkenberg = 3;

    private readonly RecordingAnnouncer announcer = new();
    private readonly ManualTime time = new();
    private readonly FakeUnits units = new();
    private readonly List<string> logged = [];
    private readonly ArchetypeRankUps rankUps;

    public ArchetypeRankUpsTests()
    {
        units.Set(1, archetype: 1, rank: 12);
        units.Set(Hulkenberg, archetype: 20, rank: 9);
        rankUps = new ArchetypeRankUps(units, unit => unit switch
        {
            1 => "Will",
            Hulkenberg => "Hulkenberg",
            _ => null,
        }, announcer, time)
        {
            Log = logged.Add,
        };
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Start() => rankUps.Played(new LayoutAnimation(BattleStartLine.Layout, 906));

    private void Ended(int animation) => rankUps.Played(new LayoutAnimation(BattleEndLine.Layout, animation));

    private void Wait(long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 50)
        {
            time.Advance(50);
            rankUps.Keys([]);
        }
    }

    [Fact]
    public void ARankUpAfterAWinIsSaidWithWhoAndTheOldAndNewRank()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        // The results stay up past a minute before the A that applies the rewards (79 s on 2026-11-30).
        Wait(80_000);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);

        Assert.Equal(["Hulkenberg's archetype ranked up, 9 to 10"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        Assert.Equal(["rankup unit=3 archetype=20 from=9 to=10"], logged);
    }

    [Fact]
    public void TwoMembersRankingUpAreBothSaidOnce()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        Wait(1_000);
        units.Set(1, archetype: 1, rank: 13);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);
        Wait(5_000);

        Assert.Equal(
            ["Will's archetype ranked up, 12 to 13", "Hulkenberg's archetype ranked up, 9 to 10"], Said());
        Assert.All(announcer.Said, said => Assert.Equal(SpeechKind.BattleEvent, said.Kind)); // #1385
        Assert.NotNull(announcer.Said[0].Set);
        Assert.Same(announcer.Said[0].Set, announcer.Said[1].Set);
    }

    [Fact]
    public void NoRankUpSaysNothing()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        Wait(10_000);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnEscapeWatchesNothing()
    {
        Start();
        Ended(BattleEndLine.EscapedAnimation);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Wait(5_000);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnEndingAfterVictoryStopsTheWatch()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        Ended(BattleEndLine.DefeatedAnimation);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Wait(5_000);

        Assert.Empty(Said());
    }

    [Fact]
    public void AVictoryWithNoStartOfItsOwnIsNotComparedWithALostBattle()
    {
        Start();
        Ended(BattleEndLine.DefeatedAnimation);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Ended(BattleEndLine.VictoryAnimation);
        Wait(5_000);

        Assert.Empty(Said());
    }

    [Fact]
    public void ARankRisingLaterIsSaidThenAndTheFirstOnlyOnce()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);
        units.Set(1, archetype: 1, rank: 13);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);

        Assert.Equal(
            ["Hulkenberg's archetype ranked up, 9 to 10", "Will's archetype ranked up, 12 to 13"], Said());
    }

    [Fact]
    public void ARiseIsNotSaidBeforeItHolds()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Wait(ArchetypeRankUps.SettleMilliseconds - 100);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnotherArchetypeIsNotARankUp()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        units.Set(Hulkenberg, archetype: 21, rank: 12);
        Wait(5_000);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnUnnamedMemberStillHasTheRankSaid()
    {
        units.Set(5, archetype: 30, rank: 2);
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        units.Set(5, archetype: 30, rank: 3);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);

        Assert.Equal(["Archetype ranked up, 2 to 3"], Said());
    }

    [Fact]
    public void TheWatchEndsAfterItsLimit()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        Wait(ArchetypeRankUps.WaitMilliseconds + 1_000);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        Wait(5_000);

        Assert.Empty(Said());
    }

    // #108: the master-bonus lines that follow name the member through <CHAR_NAME 65535> (2026-12-01 session: Eupha's
    // 19 to 20, then "Eupha's mastery has resulted in continued growth!").
    [Fact]
    public void AMemberReachingTheTopRankIsToldAsMasteredAndANewBattleClearsIt()
    {
        var mastered = new List<string?>();
        var watched = new ArchetypeRankUps(units, unit => unit == Hulkenberg ? "Hulkenberg" : "Will", announcer, time)
        {
            Mastered = mastered.Add,
        };
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        watched.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        watched.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
        units.Set(1, archetype: 1, rank: 13);
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);
        for (var waited = 0L; waited < ArchetypeRankUps.SettleMilliseconds + 500; waited += 50)
        {
            time.Advance(50);
            watched.Keys([]);
        }

        Assert.Equal([null, "Hulkenberg"], mastered);

        watched.Played(new LayoutAnimation(BattleStartLine.Layout, 906));

        Assert.Equal([null, "Hulkenberg", null], mastered);
    }

    [Fact]
    public void TwoMembersMasteringAfterOneBattleNameNeitherSinceTheLinesCantBeToldApart()
    {
        var mastered = new List<string?>();
        var watched = new ArchetypeRankUps(units, unit => unit == Hulkenberg ? "Hulkenberg" : "Will", announcer, time)
        {
            Mastered = mastered.Add,
        };
        units.Set(1, archetype: 1, rank: ArchetypeRank.Max - 1);
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        watched.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        watched.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
        units.Set(1, archetype: 1, rank: ArchetypeRank.Max);
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);
        for (var waited = 0L; waited < ArchetypeRankUps.SettleMilliseconds + 500; waited += 50)
        {
            time.Advance(50);
            watched.Keys([]);
        }

        Assert.Equal([null, "Will", null], mastered);
    }

    // #107: the master-bonus lines were heard as "name's …" in a battle whose rank-ups the watch never said, so the
    // member is read when a line asks, not only when the watch hears the rise.
    [Fact]
    public void TheMemberMasteredSinceTheStartIsReadWhenAskedWithNoVictory()
    {
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        Start();
        units.Set(1, archetype: 1, rank: 13);
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);

        Assert.Equal("Hulkenberg", rankUps.MasteredSinceStart());
        Assert.Empty(Said());
    }

    // #1970: the other save's mastered member isn't who a master-bonus line means.
    [Fact]
    public void AfterALoadNoMemberMasteredSinceTheStart()
    {
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        rankUps.Forget();
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);

        Assert.Null(rankUps.MasteredSinceStart());
    }

    [Fact]
    public void NoMemberMasteredSinceTheStartOrNoStartNamesNone()
    {
        Assert.Null(rankUps.MasteredSinceStart());

        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);
        Start();
        units.Set(1, archetype: 1, rank: 13);

        Assert.Null(rankUps.MasteredSinceStart());
    }

    [Fact]
    public void TwoMembersMasteredSinceTheStartNameNeither()
    {
        units.Set(1, archetype: 1, rank: ArchetypeRank.Max - 1);
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        Start();
        units.Set(1, archetype: 1, rank: ArchetypeRank.Max);
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);

        Assert.Null(rankUps.MasteredSinceStart());
    }

    [Fact]
    public void ABattleNotWonOrLongOverNamesNoMasteredMember()
    {
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        Start();
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);
        Ended(BattleEndLine.EscapedAnimation);

        Assert.Null(rankUps.MasteredSinceStart());

        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        Start();
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);
        Ended(BattleEndLine.VictoryAnimation);
        time.Advance(ArchetypeRankUps.WaitMilliseconds);

        Assert.Equal("Hulkenberg", rankUps.MasteredSinceStart());

        time.Advance(1);

        Assert.Null(rankUps.MasteredSinceStart());
    }

    [Fact]
    public void TheWatchSayingTheMasteryStillLeavesItReadable()
    {
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max - 1);
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        units.Set(Hulkenberg, archetype: 20, rank: ArchetypeRank.Max);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);

        Assert.Single(Said());
        Assert.Equal("Hulkenberg", rankUps.MasteredSinceStart());
    }

    [Fact]
    public void AResultsScreenWithNoVictoryOrStartWipeStartsTheWatch()
    {
        // #1765: a boss fight played no start wipe and no "Victory"; its results opened, and Will's rank rose 1 to 2
        // 87 s later, as the point screen opened (2026-12-08 by-ear logs, outside the repo; the game data block's word,
        // read as the rank, is [NEEDS VERIFICATION]).
        units.Set(1, archetype: 1, rank: 1);
        rankUps.Opened(new BattleResultNumbers(100, 200, 800, 600));
        Wait(80_000);
        units.Set(1, archetype: 1, rank: 2);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);

        Assert.Equal(["Will's archetype ranked up, 1 to 2"], Said());
    }

    [Fact]
    public void ALaterResultsScreenReplacesAnEarlierBattlesWatchBeforeItRunsOut()
    {
        units.Set(1, archetype: 1, rank: 1);
        rankUps.Opened(new BattleResultNumbers(0, 0, 0, 0));
        Wait(ArchetypeRankUps.WaitMilliseconds - 50_000);
        rankUps.Opened(new BattleResultNumbers(0, 0, 0, 0));
        Wait(87_000);
        units.Set(1, archetype: 1, rank: 2);
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);

        Assert.Equal(["Will's archetype ranked up, 1 to 2"], Said());
    }

    [Fact]
    public void AResultsScreenAfterVictoryKeepsTheStartWipesRanks()
    {
        Start();
        Ended(BattleEndLine.VictoryAnimation);
        units.Set(Hulkenberg, archetype: 20, rank: 10);
        rankUps.Opened(new BattleResultNumbers(0, 0, 0, 0));
        Wait(ArchetypeRankUps.SettleMilliseconds + 500);

        Assert.Equal(["Hulkenberg's archetype ranked up, 9 to 10"], Said());
    }

    private sealed class FakeUnits : IUnitArchetypes
    {
        private readonly Dictionary<int, byte[]> bytes = [];

        public int LastUnit => 8;

        public void Set(int unit, int archetype, byte rank)
        {
            // The current slot's index (0) at +0x94, then slot 0 from +0x98: used bit, archetype at +0x4, rank at +0x8.
            var unitBytes = new byte[ArchetypeRank.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(unitBytes, 0);
            unitBytes[4] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(unitBytes.AsSpan(8), archetype);
            unitBytes[12] = rank;
            bytes[unit] = unitBytes;
        }

        public byte[]? Read(int unit) => bytes.TryGetValue(unit, out var unitBytes) ? unitBytes : null;
    }
}
