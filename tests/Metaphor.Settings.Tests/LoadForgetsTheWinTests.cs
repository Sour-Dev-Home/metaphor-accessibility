using System.Buffers.Binary;
using Metaphor.Composition;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;

namespace Metaphor.Settings.Tests;

/// <summary>#1970, composed as the mod composes it: the level, rank and purse watches a win starts end when the load
/// screen's slot list or the title menu opens, so a save loaded within their minutes isn't said as level-ups. The
/// levels are the 2026-12-15 by-ear session's (2 to 5, 1 to 7, an archetype 1 to 2); the rest is made up.</summary>
[Trait("Category", "Unit")]
public sealed class LoadForgetsTheWinTests
{
    private const string ReturnTitleLayout = "ReturnTitleLayout@ui@app";

    private readonly RecordingAnnouncer announcer = new();
    private readonly TwoUnits party = new();
    private readonly FakePurse purse = new();
    private readonly ComposedMod composed;
    private long now = 1_000_000;

    public LoadForgetsTheWinTests()
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("""{"speech":{"battleLevelUps":true,"battleRankUps":true,"battleRewards":true,"saveSlots":false}}""");
        composed = ModComposition.Compose(
            modules,
            FakeReads.Make(party: party) with { Clock = () => now, Purse = purse, UnitArchetypes = party },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
    }

    private void Won()
    {
        composed.Context.Layouts.Played(new LayoutAnimation(BattleStartLine.Layout, 906));
        composed.Context.Layouts.Played(new LayoutAnimation(BattleEndLine.Layout, BattleEndLine.VictoryAnimation));
    }

    private void Wait(long milliseconds)
    {
        for (var waited = 0L; waited < milliseconds; waited += 100)
        {
            now += 100;
            foreach (var controls in composed.Context.Controls)
            {
                controls.Keys([]);
            }
        }
    }

    private void Opens(string screenClass, int count)
    {
        composed.Context.Screens.MenusRead(open: true);
        composed.Context.Screens.Observe(new CursorInput(0x5000, null, 1, 1, 0, 0, 0, screenClass, count));
    }

    // The other save: every number is higher.
    private void OtherSaveLoads()
    {
        (party.Levels[0], party.Levels[1]) = (5, 7);
        party.Rank = 2;
        (purse.MoneyNow, purse.MagNow) = (9_000, 400);
    }

    private List<string> Changes() =>
        [.. announcer.Said.Select(said => said.Text).Where(text =>
            text.Contains("evel up", StringComparison.Ordinal) || text.Contains("ranked up", StringComparison.Ordinal) ||
            text.Contains("leveled up", StringComparison.Ordinal) || text.Contains("Gained", StringComparison.Ordinal))];

    [Theory]
    [InlineData(SlotScreens.LoadClass, 17)]
    [InlineData(CursorScreens.TitleClass, 5)]
    public void ASaveLoadedSoonAfterAWinSaysNoChange(string screenClass, int count)
    {
        Won();
        Wait(5_000);
        Opens(screenClass, count);
        Wait(2_000);
        OtherSaveLoads();
        Wait(10_000);

        Assert.Empty(Changes());
    }

    // 2026-12-15, game build 548ddc95: Return to Title from the system menu opened no title menu before the numbers
    // changed. The Yes (the shared YesNoChoiceSample), then ReturnTitleLayout's animation 4590 465 ms before the first
    // false line. The order of events is the session's.
    [Fact]
    public void ReturningToTheTitleSaysNoChangeBeforeTheTitleMenuOpens()
    {
        Won();
        Wait(5_000);
        Opens("YesNoChoiceSample@ope@ui@app", 2);
        Wait(600);
        composed.Context.Layouts.Played(new LayoutAnimation(ReturnTitleLayout, 4590));
        OtherSaveLoads();
        Wait(10_000);

        Assert.Empty(Changes());
    }

    // The same question is asked for many things, so opening one proves nothing.
    [Fact]
    public void AYesNoQuestionAloneKeepsTheWatches()
    {
        Won();
        Wait(1_000);
        Opens("YesNoChoiceSample@ope@ui@app", 2);
        party.Levels[0] = 3;
        Wait(5_000);

        Assert.Contains(Changes(), text => text.EndsWith("2 to 3", StringComparison.Ordinal));
    }

    [Fact]
    public void ARealLevelUpAfterReturningToTheTitleAndLoadingIsSaid()
    {
        Won();
        Wait(5_000);
        composed.Context.Layouts.Played(new LayoutAnimation(ReturnTitleLayout, 4590));
        OtherSaveLoads();
        Wait(500);
        Won();
        Wait(1_000);
        party.Levels[0] = 6;
        Wait(10_000);

        Assert.Contains(Changes(), text => text.EndsWith("5 to 6", StringComparison.Ordinal));
    }

    [Fact]
    public void ARealLevelUpStraightAfterALoadIsSaid()
    {
        Won();
        Wait(5_000);
        Opens(SlotScreens.LoadClass, 17);
        OtherSaveLoads();
        Wait(500);
        Won();
        Wait(1_000);
        party.Levels[0] = 6;
        party.Rank = 3;
        purse.MoneyNow += 240;
        Wait(10_000);

        var said = Changes();
        Assert.Equal(3, said.Count);
        Assert.Contains(said, text => text.EndsWith("5 to 6", StringComparison.Ordinal));
        Assert.Contains(said, text => text.EndsWith("archetype ranked up, 2 to 3", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Gained 240 money", said);
    }

    // Another menu leaves the watches running: the results' own point screen opens before the levels are said.
    [Fact]
    public void AnotherScreenKeepsTheWatches()
    {
        Won();
        Wait(1_000);
        Opens(LevelUpPoints.ScreenClass, 5);
        party.Levels[0] = 3;
        Wait(5_000);

        Assert.Contains(Changes(), text => text.EndsWith("2 to 3", StringComparison.Ordinal));
    }

    private sealed class FakePurse : IBattlePurse
    {
        public int MoneyNow { get; set; } = 1_000;

        public int MagNow { get; set; } = 50;

        public int? Money() => MoneyNow;

        public int? Mag() => MagNow;
    }

    private sealed class TwoUnits : IBattleParty, IUnitArchetypes
    {
        public int[] Levels { get; } = [2, 1];

        public byte Rank { get; set; } = 1;

        public int LastUnit => 2;

        public IReadOnlyList<PartyMember> Members() => [];

        public PartyMember? Member(int unit) =>
            new(unit - 1, unit, 100, 100, Level: Levels[unit - 1]);

        public byte[]? Read(int unit)
        {
            // The current slot's index (0) at +0x94, then slot 0 from +0x98: used bit, archetype at +0x4, rank at +0x8.
            var bytes = new byte[ArchetypeRank.Length];
            bytes[4] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), 1);
            bytes[12] = unit == 1 ? Rank : (byte)1;
            return bytes;
        }
    }
}
