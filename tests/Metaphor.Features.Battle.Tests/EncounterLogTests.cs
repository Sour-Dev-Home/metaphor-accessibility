using Metaphor.Core.Battle;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The Debug encounter log (#1586): each battle's start wipe, its first enemy list and its results screen as
/// events for the field's trail. Made-up records, rows and items.</summary>
[Trait("Category", "Unit")]
public sealed class EncounterLogTests
{
    private readonly List<PlaythroughEvent> raised = [];
    private readonly EncounterLog log;

    public EncounterLogTests()
    {
        var events = new PlaythroughEvents();
        events.Raised += raised.Add;
        log = new EncounterLog(events, new Units(), id => id == 7 ? "Medicine" : null);
    }

    private static Dictionary<string, string> Data(PlaythroughEvent e) => e.Data!.ToDictionary();

    [Theory]
    [InlineData(BattleStartLine.AmbushAnimation, "ambush")]
    [InlineData(BattleBeginsLine.FirstAnimation, "not-ambush")]
    [InlineData(BattleBeginsLine.SecondAnimation, "not-ambush")]
    public void AStartWipeIsABattleEventWithItsStart(int animation, string start)
    {
        log.Played(new LayoutAnimation(BattleStartLine.Layout, animation));

        var e = Assert.Single(raised);
        Assert.Equal(("battle", start), (e.Why, e.What));
        Assert.Equal(animation.ToString(System.Globalization.CultureInfo.InvariantCulture), Data(e)["wipe"]);
    }

    [Fact]
    public void AnotherAnimationOrLayoutIsNone()
    {
        log.Played(new LayoutAnimation(BattleStartLine.Layout, 1));
        log.Played(new LayoutAnimation("OtherLayout@ui@app", BattleStartLine.AmbushAnimation));

        Assert.Empty(raised);
    }

    [Fact]
    public void APackagesFirstEnemyListNamesEachRow()
    {
        log.Enemies(0x100, [0x10, 0x20, 0x30]);
        log.Enemies(0x100, [0x10]);
        log.Enemies(0x200, []);

        var e = Assert.Single(raised);
        Assert.Equal("enemies", e.Why);
        Assert.Equal("3", Data(e)["count"]);
        Assert.Equal("12,12,?", Data(e)["rows"]);
    }

    [Fact]
    public void TheResultsScreenIsAResultsEventWithItsNumbersAndItems()
    {
        log.Opened(new BattleResultNumbers(120, 40, 300, 15), [new BattleSpoil(7, 2), new BattleSpoil(9, 1)]);

        var e = Assert.Single(raised);
        Assert.Equal("results", e.Why);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["exp"] = "120",
                ["archetypeExp"] = "40",
                ["money"] = "300",
                ["mag"] = "15",
                ["items"] = "Medicine x2; item 9 x1",
            },
            Data(e));
    }

    private sealed class Units : IBattleUnits
    {
        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? TableId(long record) => record is 0x10 or 0x20 ? 12 : null;
    }
}
