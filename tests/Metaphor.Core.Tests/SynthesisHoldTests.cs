using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>The Synthesis hold probe (#1547): a new <c>[SyntheseSequence] Main Task</c> run at state 0 in battle is held
/// once, then released by a fresh A or Enter press (which the game doesn't get) or the timeout; every move banner and
/// every new sequence is logged, held or not.</summary>
[Trait("Category", "Unit")]
public sealed class SynthesisHoldTests
{
    private const long Task = 0x2000;
    private const long Sequence = 0x1000;
    private const int Enter = 0x0D;
    private long now = 1000;
    private readonly List<string> lines = [];

    private SynthesisHold NewHold() => new(holdMilliseconds: 5000, () => now, lines.Add);

    private bool Logged(string text) => lines.Exists(l => l.Contains(text, StringComparison.Ordinal));

    [Theory]
    [InlineData(null, 5)]
    [InlineData("", 5)]
    [InlineData("8\r\n", 8)]
    [InlineData("0", 5)]
    [InlineData("61", 5)]
    [InlineData("x", 5)]
    public void TheFileGivesTheSecondsOrFive(string? text, int seconds) =>
        Assert.Equal(seconds, SynthesisHold.Seconds(text));

    [Fact]
    public void AMoveBannerArmsAndLogsItsSkillWithoutHolding()
    {
        var hold = NewHold();

        hold.Banner(SynthesisHold.MoveKind, 777);
        hold.Banner(kind: 2, id: 5);

        Assert.Equal(["synthesis arm skill=777"], lines);
    }

    [Fact]
    public void ANewSequenceAtStateZeroInBattleIsHeldWithTheLastSkill()
    {
        var hold = NewHold();
        hold.Banner(SynthesisHold.MoveKind, 777);

        Assert.True(hold.Update(Task, Sequence, state: 0, inBattle: true));
        Assert.True(hold.Update(Task, Sequence, state: 0, inBattle: true));
        Assert.Contains("synthesis seq task=0x2000 seq=0x1000 state=0 skill=777", lines);
        Assert.Contains("synthesis hold-start task=0x2000 seq=0x1000 skill=777", lines);
    }

    [Fact]
    public void OutOfBattleOrPastStateZeroNothingIsHeldButTheSequenceIsLogged()
    {
        var hold = NewHold();

        Assert.False(hold.Update(Task, Sequence, state: 0, inBattle: false));
        Assert.False(hold.Update(Task + 8, Sequence + 8, state: 3, inBattle: true));
        Assert.Contains("synthesis seq task=0x2000 seq=0x1000 state=0 skill=-", lines);
        Assert.Contains("synthesis seq task=0x2008 seq=0x1008 state=3 skill=-", lines);
        Assert.False(Logged("hold-start"));
    }

    [Fact]
    public void TheTimeoutReleasesTheHold()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));

        now += 4999;
        Assert.True(hold.Update(Task, Sequence, 0, true));
        now += 1;
        Assert.False(hold.Update(Task, Sequence, 0, true));

        Assert.Contains("synthesis hold-release seq=0x1000 reason=timeout after=5000ms calls=3", lines);
    }

    [Fact]
    public void AFreshPadAPressReleasesTheHoldAndIsKeptFromTheGameUntilLetGo()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));
        now += 1200;

        Assert.Equal(0x1, hold.Pad(0, SynthesisHold.A | 0x1, made: true));
        Assert.Equal(0, hold.Pad(0, SynthesisHold.A, made: true));
        Assert.Equal(0, hold.Pad(0, 0, made: true));
        Assert.Equal(SynthesisHold.A, hold.Pad(0, SynthesisHold.A, made: true));

        Assert.Contains("synthesis hold-release seq=0x1000 reason=press key=a after=1200ms calls=1", lines);
        Assert.False(hold.Update(Task, Sequence, 0, true));
    }

    [Fact]
    public void AnEnterPressReleasesTheHoldAndIsKeptFromTheGame()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));

        Assert.Equal([0x41], hold.Keys([Enter, 0x41]));

        Assert.True(Logged("reason=press key=enter"));
        Assert.False(hold.Update(Task, Sequence, 0, true));
    }

    [Fact]
    public void TheConfirmStillDownFromChoosingTheSynthesisDoesNotRelease()
    {
        var hold = NewHold();
        Assert.Equal(SynthesisHold.A, hold.Pad(0, SynthesisHold.A, made: true));
        Assert.Equal([Enter], hold.Keys([Enter]));
        Assert.True(hold.Update(Task, Sequence, 0, true));

        Assert.Equal(SynthesisHold.A, hold.Pad(0, SynthesisHold.A, made: true));
        Assert.Equal([Enter], hold.Keys([Enter]));

        Assert.True(hold.Update(Task, Sequence, 0, true));
        Assert.False(Logged("hold-release"));
    }

    [Fact]
    public void WithNoHoldAPressGoesToTheGame()
    {
        var hold = NewHold();

        Assert.Equal(SynthesisHold.A, hold.Pad(0, SynthesisHold.A, made: true));
        Assert.Equal([Enter], hold.Keys([Enter]));
    }

    [Fact]
    public void ASequenceIsHeldOncePerRun()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));
        now += 5000;
        Assert.False(hold.Update(Task, Sequence, 0, true));
        Assert.False(hold.Update(Task, Sequence, 1, true));
        Assert.False(hold.Update(Task, Sequence, 6, true));

        Assert.Single(lines, l => l.StartsWith("synthesis seq ", StringComparison.Ordinal));
        Assert.Single(lines, l => l.Contains("hold-start", StringComparison.Ordinal));
    }

    [Fact]
    public void ALaterRunOfTheSameSequenceIsHeldAgain()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));
        now += 5000;
        Assert.False(hold.Update(Task, Sequence, 0, true));
        Assert.False(hold.Update(Task, Sequence, 4, true));

        // A new task for the same sequence object, or its state back at 0, is a new run.
        Assert.True(hold.Update(Task + 0x100, Sequence, 0, true));

        Assert.Equal(2, lines.Count(l => l.Contains("hold-start", StringComparison.Ordinal)));
    }

    [Fact]
    public void AHoldWhoseTaskStopsTimesOutOnTheNextInputReadAndLetsThePressThrough()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));
        now += 5000;

        Assert.Equal(SynthesisHold.A, hold.Pad(0, SynthesisHold.A, made: true));

        Assert.True(Logged("synthesis hold-release seq=0x1000 reason=timeout"));
        Assert.True(hold.Update(Task + 8, Sequence + 8, 0, true));
    }

    [Fact]
    public void TheBattleEndingReleasesAHold()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));

        Assert.False(hold.Update(Task, Sequence, 0, inBattle: false));

        Assert.True(Logged("synthesis hold-release seq=0x1000 reason=battle-end"));
    }

    [Fact]
    public void AnotherSequenceWhileOneIsHeldRunsAndIsLogged()
    {
        var hold = NewHold();
        Assert.True(hold.Update(Task, Sequence, 0, true));

        Assert.False(hold.Update(Task + 8, Sequence + 8, 0, true));
        Assert.True(hold.Update(Task, Sequence, 0, true));

        Assert.Contains("synthesis seq task=0x2008 seq=0x1008 state=0 skill=-", lines);
        Assert.Single(lines, l => l.Contains("hold-start", StringComparison.Ordinal));
    }
}
