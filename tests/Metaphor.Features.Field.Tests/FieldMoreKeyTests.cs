using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The field's "tell me more" key (#1037, the maintainer's decision of 2026-12-19): F3, or RB with X, says the
/// area's description, then its doors and exits. The description follows <c>areaDescription</c>, the doors
/// <c>areaOverview</c> (testing); with the description off, or out of free roam, the key reaches the game, as its list
/// entry is behind <c>areaDescription</c>. Made-up lines.</summary>
[Trait("Category", "Unit")]
public sealed class FieldMoreKeyTests
{
    private const int F3 = 0x72;
    private const int Rb = 0x0800;
    private const int X = 0x8000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly RoamField field = new();
    private readonly HashSet<FieldFeature> on = [FieldFeature.AreaDescription, FieldFeature.AreaOverview];

    [Fact]
    public void TheDefaultsAreTheDetailsKeyF3AndRbWithX()
    {
        Assert.Equal((F3, Rb | X), (OverviewBindings.Default.DetailsKey, OverviewBindings.Default.DetailsButtons));
    }

    [Fact]
    public void F3SaysTheAreaThenItsDoorsAndIsHidden()
    {
        Assert.Empty(Key().Keys([F3]));

        Assert.Equal(["A quiet square.", "Doors: Gate, 3 steps ahead."], Said());
        Assert.True(announcer.Said[0].Interrupt);
        Assert.False(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void WithTheOverviewOffF3SaysTheAreaAlone()
    {
        on.Remove(FieldFeature.AreaOverview);

        Assert.Empty(Key().Keys([F3]));

        Assert.Equal(["A quiet square."], Said());
    }

    [Fact]
    public void WithTheDescriptionOffF3ReachesTheGameEvenWithTheOverviewOn()
    {
        on.Remove(FieldFeature.AreaDescription);

        Assert.Equal([F3], Key().Keys([F3]));

        Assert.Empty(Said());
    }

    [Fact]
    public void OutOfFreeRoamF3AndTheChordReachTheGame()
    {
        var key = Key();
        field.Roaming = false;
        Assert.Equal([F3], key.Keys([F3]));
        Assert.Equal(Rb | X, key.Pad(0, Rb | X, made: true));

        Assert.Empty(Said());
    }

    [Fact]
    public void AHeldKeySaysItOnce()
    {
        var key = Key();

        key.Keys([F3]);
        key.Keys([F3]);

        Assert.Equal(["A quiet square.", "Doors: Gate, 3 steps ahead."], Said());
    }

    [Fact]
    public void RbWithXSaysTheSameAndHidesOnlyX()
    {
        var key = Key();

        key.Pad(0, Rb, made: true);
        Assert.Equal(Rb, key.Pad(0, Rb | X, made: true));
        Assert.Equal(Rb, key.Pad(0, Rb | X, made: true));
        Assert.Equal(X, key.Pad(0, X, made: false));

        Assert.Equal(["A quiet square.", "Doors: Gate, 3 steps ahead."], Said());
    }

    private FieldMoreKey Key() => new(
        field, announcer, on.Contains, () => OverviewBindings.Default, () => "A quiet square.",
        () => "Doors: Gate, 3 steps ahead.");

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private sealed class RoamField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => 7;

        public FieldPose? ReadPose() => null;
    }

    // #2407: period, the details key's second key.
    [Fact]
    public void PeriodSaysTheAreaAsF3Does()
    {
        Assert.Empty(Key().Keys([0xBE]));

        Assert.Equal(["A quiet square.", "Doors: Gate, 3 steps ahead."], Said());
    }

    // #2407: period, the details key's second key.
    [Fact]
    public void PeriodSaysTheAreaAsF3Does()
    {
        Assert.Empty(Key().Keys([0xBE]));

        Assert.Equal(["A quiet square.", "Doors: Gate, 3 steps ahead."], Said());
    }
}
