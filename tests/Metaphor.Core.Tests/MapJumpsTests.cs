namespace Metaphor.Core.Tests;

/// <summary>The map jump's request port (#2055, ADR 0036): one request, handed to the field frame once, and only in dev
/// mode, with the setting on and the guard open at that moment.</summary>
[Trait("Category", "Unit")]
public sealed class MapJumpsTests
{
    private readonly List<string> dropped = [];
    private bool on = true;
    private Func<string?> refusal = () => null;

    private MapJumps Jumps(bool devMode = true) =>
        new(devMode ? DevMode.Read(_ => true) : DevMode.Off, () => on, () => refusal());

    private MapJumpRequest Request(int map = 144) => new(map, 5, _ => { }, dropped.Add);

    [Fact]
    public void ARequestIsHandedOverOnce()
    {
        var jumps = Jumps();
        var request = Request();

        Assert.Null(jumps.Take());
        Assert.True(jumps.Request(request));
        Assert.Same(request, jumps.Take());
        Assert.Null(jumps.Take());
        Assert.Empty(dropped);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void WithoutDevModeOrWithTheSettingOffNothingIsTaken(bool devMode, bool setting)
    {
        on = setting;
        var jumps = Jumps(devMode);

        Assert.False(jumps.Request(Request()));
        Assert.Null(jumps.Take());
    }

    [Fact]
    public void ASecondRequestNeverReplacesOneThatWaits()
    {
        var jumps = Jumps();
        var first = Request();
        jumps.Request(first);

        Assert.False(jumps.Request(Request(145)));
        Assert.Same(first, jumps.Take());
    }

    [Fact]
    public void AGuardThatShutsBeforeTheFrameDropsTheRequestForGood()
    {
        var jumps = Jumps();
        jumps.Request(Request());
        refusal = () => "input-locked";

        Assert.Null(jumps.Take());
        refusal = () => null;
        Assert.Null(jumps.Take());
        Assert.Equal(["input-locked"], dropped);
    }

    [Fact]
    public void ASettingTurnedOffBeforeTheFrameDropsIt()
    {
        var jumps = Jumps();
        jumps.Request(Request());
        on = false;

        Assert.Null(jumps.Take());
        Assert.Equal(["setting-off"], dropped);
    }

    [Fact]
    public void AGuardThatThrowsDropsIt()
    {
        var jumps = Jumps();
        jumps.Request(Request());
        refusal = () => throw new InvalidOperationException();

        Assert.Null(jumps.Take());
        Assert.Equal(["guard-unread"], dropped);
    }

    [Fact]
    public void AWithdrawnRequestIsNeverHandedOver()
    {
        var jumps = Jumps();
        jumps.Request(Request());

        Assert.True(jumps.Withdraw());
        Assert.False(jumps.Withdraw());
        Assert.Null(jumps.Take());
    }

    // The quest menu's shape (0x5229b0): map, 0, position, 0.0, -1 to +0x2b, flags 0, -1 to the end.
    [Fact]
    public void TheRequestHasTheGamesShape()
    {
        var bytes = new byte[MapJumpRequest.Size];

        Request(0x1f3).Fill(bytes);

        Assert.Equal(
            "F3010000" + "00000000" + "05000000" + "00000000" + new string('F', 0x1c * 2) + "00000000" + new string('F', 16),
            Convert.ToHexString(bytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => Request().Fill(new byte[0x30]));
    }
}
