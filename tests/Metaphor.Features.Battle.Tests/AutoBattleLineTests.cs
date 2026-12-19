using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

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

    // #257: the start names the party's tactic as read then; the stop doesn't.
    [Fact]
    public void TheStartNamesTheTacticReadThen()
    {
        var tactic = "Let them decide";
        var named = new AutoBattleLine(announcer) { Tactic = () => tactic };
        named.Round(Package, new BattleRound(0, 1, false));
        named.Round(Package, new BattleRound(0, 1, true));
        tactic = "Conserve MP";
        named.Round(Package, new BattleRound(0, 1, false));
        named.Round(Package, new BattleRound(0, 1, true));

        Assert.Equal(["Auto battle on, Let them decide", "Auto battle off", "Auto battle on, Conserve MP"], Said());
    }

    [Fact]
    public void AnUnreadTacticLeavesTheStartAlone()
    {
        var named = new AutoBattleLine(announcer) { Tactic = () => null };
        named.Round(Package, new BattleRound(0, 1, false));
        named.Round(Package, new BattleRound(0, 1, true));

        Assert.Equal(["Auto battle on"], Said());
    }

    // #257: tactic n is named by serial 1536 + n, the Tactics list's own System_Battle_Tactics_01 to _06.
    [Theory]
    [InlineData(0, "Fight to kill")]
    [InlineData(1, "Let them decide")]
    [InlineData(null, null)]
    public void TheTacticIsNamedByItsSerial(int? tactic, string? name)
    {
        var serials = new MessageSerials([new SerialRange("message/system/System_Message.msg", 1536, 2)]);
        serials.Observe(new MessageFileCompiled("EN/message/system/System_Message.msg", 1,
            "//--------\n@System_Battle_Tactics_01\n{\nFight to kill\n}\n\n" +
            "//--------\n@System_Battle_Tactics_02\n{\nLet them decide\n}"));

        var named = AutoBattleLine.TacticOf(new Party(tactic), serials, new TextCleaner(TextCleanerRules.None));

        Assert.Equal(name, named());
    }

    private sealed class Party(int? tactic) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [];

        public int? Tactic() => tactic;
    }
}
