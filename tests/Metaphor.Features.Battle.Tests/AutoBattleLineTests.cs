using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>Auto Battle's start and stop (#257), from the battle Gui's Auto Battle byte as each round reports it.
/// Made-up packages.</summary>
[Trait("Category", "Unit")]
public sealed class AutoBattleLineTests
{
    private const long Package = 0x5000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly AutoBattleLine line;

    public AutoBattleLineTests() => line = new AutoBattleLine(announcer);

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Auto(bool? on, long package = Package) => line.Round(package, new BattleRound(0, 1, on));

    [Fact]
    public void AStartAndAStopInOneBattleAreEachSaid()
    {
        Auto(false);
        Auto(true);
        Auto(false);

        Assert.Equal(["Auto battle on", "Auto battle off"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    [Fact]
    public void ABattleFirstSeenWithAutoBattleOnSaysNothing()
    {
        Auto(true);

        Assert.Empty(Said());
    }

    [Fact]
    public void ANewPackageSaysNothingEvenWhenAutoBattleDiffers()
    {
        Auto(true);
        Auto(false, Package + 0x1000);

        Assert.Empty(Said());
    }

    [Fact]
    public void AFrameWithNoGuiKeepsTheStateSoNothingIsSaidTwice()
    {
        Auto(false);
        Auto(true);
        Auto(null);
        Auto(true);

        Assert.Equal(["Auto battle on"], Said());
    }
}
