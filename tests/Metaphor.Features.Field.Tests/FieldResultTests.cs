using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Field.Tests;

/// <summary>The field Result box's numbers (#696): after a field defeat, the rise in the purse and the units' EXP, said
/// once it settles. The rises are the 2026-12-01c log's (47 EXP, 23 archetype EXP, 63 money, 92 MAG); the rest made up.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FieldResultTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly StandInPurse purse = new() { Money = 704996, Mag = 27721 };
    private readonly StandInParty party = new();
    private bool on = true;
    private long now = 1000;
    private readonly FieldResult result;

    public FieldResultTests()
    {
        party.Units[1] = new UnitExp(349299, 0, 33457);
        party.Units[2] = new UnitExp(12620, 1, 30725);
        result = new FieldResult(purse, party, announcer, () => on);
    }

    private sealed class StandInPurse : IBattlePurse
    {
        public int? Money { get; set; }

        public int? Mag { get; set; }

        int? IBattlePurse.Money() => Money;

        int? IBattlePurse.Mag() => Mag;
    }

    private sealed class StandInParty : IPartyExp
    {
        public Dictionary<int, UnitExp> Units { get; } = [];

        public int LastUnit => Units.Count == 0 ? 0 : Units.Keys.Max();

        public UnitExp? Read(int unit) => Units.TryGetValue(unit, out var exp) ? exp : null;
    }

    private void Award()
    {
        purse.Money += 63;
        purse.Mag += 92;
        foreach (var (unit, exp) in party.Units.ToList())
        {
            party.Units[unit] = exp with { Character = exp.Character + 47, Archetype = exp.Archetype + 23 };
        }
    }

    private string? Step(bool defeated = false, long by = FieldStrikes.CheckIntervalMilliseconds)
    {
        now += by;
        return result.Step(now, defeated);
    }

    private const string Expected = "Result: 47 experience, 23 archetype experience, 63 money and 92 MAG";

    [Fact]
    public void ARiseJustBeforeTheDefeatIsReadIsSaidOnceItSettles()
    {
        Assert.Null(Step());
        Award();
        Assert.Null(Step(defeated: true));
        Assert.Null(Step(by: FieldResult.SettleMilliseconds - 1));

        Assert.Equal(Expected, Step(by: 1));
        Assert.Null(Step(by: FieldResult.SettleMilliseconds));
    }

    [Fact]
    public void ARiseJustAfterTheDefeatIsWaitedFor()
    {
        Assert.Null(Step());
        Assert.Null(Step(defeated: true));
        Award();
        Assert.Null(Step());
        Assert.Null(Step(by: FieldResult.SettleMilliseconds - 1));

        Assert.Equal(Expected, Step(by: 1));
    }

    [Fact]
    public void TwoDefeatsAMomentApartMakeOneLine()
    {
        Step();
        Award();
        Step(defeated: true);
        Award();
        Assert.Null(Step(defeated: true));
        Assert.Null(Step(by: FieldResult.SettleMilliseconds - 1));

        Assert.Equal("Result: 94 experience, 46 archetype experience, 126 money and 184 MAG", Step(by: 1));
    }

    [Fact]
    public void ARiseWithNoDefeatSaysNothing()
    {
        Step();
        Award();

        Assert.Null(Step());
        Assert.Null(Step(by: FieldResult.WaitMilliseconds));
    }

    [Fact]
    public void ADefeatThatGaveNothingSaysNothing()
    {
        Step();
        Step(defeated: true);

        Assert.Null(Step(by: FieldResult.SettleMilliseconds));
        Assert.Null(Step(by: FieldResult.WaitMilliseconds));
    }

    [Fact]
    public void AReadAfterTheWaitSaysOnlyWhatRoseBeforeIt()
    {
        Step();
        Award();
        Step(defeated: true);
        purse.Money += 1000;

        Assert.Equal(Expected, Step(by: FieldResult.WaitMilliseconds + 1));
    }

    [Fact]
    public void OffReadsNothing()
    {
        on = false;
        Step();
        Award();

        Assert.Null(Step(defeated: true));
        Assert.Null(Step(by: FieldResult.SettleMilliseconds));
    }

    [Fact]
    public void WithoutThePartyOnlyThePurseIsSaid()
    {
        var purseOnly = new FieldResult(purse, null, announcer, () => true);
        purseOnly.Step(now, false);
        Award();
        purseOnly.Step(now + 100, true);

        Assert.Equal("Result: 63 money and 92 MAG", purseOnly.Step(now + 100 + FieldResult.SettleMilliseconds, false));
    }

    [Fact]
    public void SayQueuesTheLine()
    {
        result.Say(Expected);

        Assert.Equal(Expected, Assert.Single(announcer.Said).Text);
        Assert.False(announcer.Said[0].Interrupt);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, null)]
    [InlineData(47, 0, 0, 0, "Result: 47 experience")]
    [InlineData(0, 0, 63, 92, "Result: 63 money and 92 MAG")]
    public void SaysNamesOnlyWhatRose(int exp, int archetypeExp, int money, int mag, string? expected) =>
        Assert.Equal(expected, FieldResult.Says(exp, archetypeExp, money, mag));
}
