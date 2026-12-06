using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>Enemies numbered left to right as they stand on screen (#1447) behind <c>battleScreenOrder</c>: the enemy
/// list brings each enemy's place from the left, and the hit lines (with #750's first hit), the action lines' eighths,
/// the target line and the targeted enemy all count by it. The target cursor's slot stays a list index. Without places
/// the list order stands. Made-up records and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class ScreenOrderTests
{
    private const long Package = 0x5000;
    private const long Cursor = 0x9000;
    private const int Number = 1;

    private readonly RecordingAnnouncer lines = new();
    private readonly RecordingAnnouncer targets = new();
    private readonly ManualTime time = new();
    private readonly List<int> cues = [];
    private readonly HitLines hits;
    private bool screenOrder = true;

    public ScreenOrderTests()
    {
        hits = new HitLines(lines, time, _ => null)
        {
            ListOn = () => true,
            ScreenOrderOn = () => screenOrder,
            PlaceSound = () => true,
            SlotCue = (_, index, _) => cues.Add(index),
        };
    }

    private IEnumerable<string> Said() => lines.Said.Select(said => said.Text);

    private static BattleHit Enemy(long target, int change = -50, int left = 500, int? max = null) =>
        new(target, change, left, Number, BattleSide.Enemy, HpMax: max);

    private static long Record(int index) => 0xA0 + index * 0x10;

    private static long[] Records(int count) => [.. Enumerable.Range(0, count).Select(Record)];

    // The 2026-12-04 fight: list 0 stood in the middle, list 1 on the left, list 2 on the right.
    [Theory]
    [InlineData(new[] { 1, 0 }, new[] { "Second enemy, 50", "First enemy, 50" })]
    [InlineData(new[] { 1, 0, 2 }, new[] { "Second enemy, 50", "First enemy, 50", "Third enemy, 50" })]
    [InlineData(new[] { 2, 0, 3, 1 },
        new[] { "Third enemy, 50", "First enemy, 50", "Fourth enemy, 50", "Second enemy, 50" })]
    [InlineData(new[] { 2, 0, 4, 1, 3 },
        new[] { "Third enemy, 50", "First enemy, 50", "Fifth enemy, 50", "Second enemy, 50", "Fourth enemy, 50" })]
    public void HitsAreNumberedLeftToRightFromTheFirst(int[] places, string[] said)
    {
        var records = Records(places.Length);
        hits.Enemies(Package, records, places);

        foreach (var record in records)
        {
            hits.Observe(Enemy(record));
            time.Advance(HitLines.RepeatMilliseconds + 1);
        }

        Assert.Equal(said, Said());
        Assert.Equal(places, cues);
    }

    [Fact]
    public void TheEnemyListIsInScreenOrderAndACursorSlotFindsItsPlace()
    {
        hits.Enemies(Package, Records(3), [1, 0, 2]);

        Assert.Equal([Record(1), Record(0), Record(2)], hits.AllEnemies().Select(enemy => enemy.Target));
        Assert.Equal([1, 0, 2], Enumerable.Range(0, 3).Select(slot => hits.PlaceAtSlot(slot)));
        Assert.Null(hits.PlaceAtSlot(3));
    }

    [Fact]
    public void TheTargetLineSaysTheMiddleEnemyIsTwoOfThree()
    {
        var line = new TargetLine(hits, targets, time) { On = () => true, SayPositions = _ => true };
        hits.Enemies(Package, Records(3), [1, 0, 2]);
        hits.Observe(Enemy(Record(0), -480, 840, 1320));

        line.Focused(Cursor, 0);

        Assert.Equal(["Second enemy, about 6 eighths left, 2 of 3"], targets.Said.Select(said => said.Text));
    }

    [Fact]
    public void TheTargetedEnemyIsFoundAtItsPlace()
    {
        var targeted = new TargetedEnemy(hits);
        hits.Enemies(Package, Records(3), [1, 0, 2]);

        targeted.Focused(Cursor, 1);

        Assert.Equal(0, targeted.In(3)?.Index);
    }

    [Fact]
    public void AnActionsEighthsSummaryGoesLeftToRight()
    {
        var grouped = new HitLines(lines, time, _ => null)
        {
            ListOn = () => true,
            ScreenOrderOn = () => true,
            ActionsOn = () => true,
        };
        grouped.Enemies(Package, Records(3), [1, 0, 2]);
        grouped.ActionStarted();
        grouped.Actions.Named("Opening Volley");
        grouped.Observe(Enemy(Record(0), -448, 500, 800));
        grouped.Observe(Enemy(Record(1), -475, 300, 800));
        grouped.Observe(Enemy(Record(2), -384, 600, 800));
        grouped.Actions.Ended();

        // The numbers go left to right too.
        Assert.Equal(["Opening Volley", "475, 448, 384. First 3, second 5, third 6 eighths."], Said());
    }

    [Fact]
    public void WithoutPlacesTheListOrderStands()
    {
        hits.Enemies(Package, Records(3), null);

        hits.Observe(Enemy(Record(0)));

        Assert.Equal(["First enemy, 50"], Said());
        Assert.Equal(0, hits.PlaceAtSlot(0));
    }

    [Fact]
    public void WithTheSettingOffTheListOrderStands()
    {
        screenOrder = false;
        hits.Enemies(Package, Records(3), [1, 0, 2]);

        hits.Observe(Enemy(Record(0)));

        Assert.Equal(["First enemy, 50"], Said());
    }

    [Fact]
    public void PlacesReadLateStillCountAndANewBattleForgetsThem()
    {
        hits.Enemies(Package, Records(3), null);
        hits.Enemies(Package, Records(3), [1, 0, 2]);
        hits.Observe(Enemy(Record(0)));
        hits.Enemies(Package + 0x100, Records(3), null);
        time.Advance(HitLines.RepeatMilliseconds + 1);
        hits.Observe(Enemy(Record(0)));

        Assert.Equal(["Second enemy, 50", "First enemy, 50"], Said());
    }

    [Fact]
    public void AListThatGrowsTakesTheNewPlaces()
    {
        hits.Enemies(Package, [Record(0)], [0]);
        hits.Enemies(Package, Records(3), [1, 0, 2]);

        hits.Observe(Enemy(Record(0)));

        Assert.Equal(["Second enemy, 50"], Said());
    }

    [Fact]
    public void TheHitEnemiesForTheStatusKeysGoLeftToRight()
    {
        hits.Enemies(Package, Records(3), [1, 0, 2]);
        hits.Observe(Enemy(Record(0)));
        time.Advance(HitLines.RepeatMilliseconds + 1);
        hits.Observe(Enemy(Record(1)));

        Assert.Equal([Record(1), Record(0)], hits.KnownEnemies().Select(enemy => enemy.Target));
    }

    [Fact]
    public void ABattleOverForgetsThePlacesSoTheSamePackageTakesNewOnes()
    {
        hits.Enemies(Package, Records(3), [1, 0, 2]);
        hits.BattleOver();
        hits.Enemies(Package, Records(3), [0, 2, 1]);

        hits.Observe(Enemy(Record(1)));

        Assert.Equal(["Third enemy, 50"], Said());
    }

    [Fact]
    public void AQuietGapForgetsThePlacesSoTheSamePackageTakesNewOnes()
    {
        hits.Enemies(Package, Records(3), [1, 0, 2]);
        time.Advance(HitLines.BattleGapMilliseconds + 1);
        hits.Observe(Enemy(Record(0)));
        hits.Enemies(Package, Records(3), [0, 2, 1]);
        time.Advance(HitLines.RepeatMilliseconds + 1);

        hits.Observe(Enemy(Record(1)));

        Assert.Equal("Third enemy, 50", Said().Last());
    }

    [Fact]
    public void ADefeatKeepsTheBattlesPlaces()
    {
        hits.Enemies(Package, Records(3), [1, 0, 2]);
        hits.Enemies(Package, [Record(0), Record(2)], [0, 1]);

        hits.Observe(Enemy(Record(2)));

        Assert.Equal(["Third enemy, 50"], Said());
    }
}
