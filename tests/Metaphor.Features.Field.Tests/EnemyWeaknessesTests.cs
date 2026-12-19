using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Logging;

namespace Metaphor.Features.Field.Tests;

/// <summary>The enemy weaknesses line (#2211): the nearest field enemy's encounter, its enemies grouped, each with its
/// level and affinities, weaknesses first; the key and chord that say it; and the dev log tying the enemy to the
/// battle it starts. Made-up encounters, enemy ids, levels, names and positions only.</summary>
[Trait("Category", "Unit")]
public sealed class EnemyWeaknessesTests
{
    private const int Lb = 0x0400;
    private const int A = 0x4000;

    // Encounter 0 is empty; 1 holds one enemy; 2 two of one and one of another; 3 an enemy the tables lack.
    private static readonly IReadOnlyList<Encounter> Encounters =
    [
        new(0, 0, []), new(1, 0, [10]), new(2, 0, [11, 12, 11]), new(3, 0, [10, 99]),
    ];

    private static readonly Dictionary<int, EnemyRow> Rows = new()
    {
        [10] = Row(10, 6, (AffinityElement.Fire, AffinityFlags.Weak)),
        [11] = Row(11, 4, (AffinityElement.Slash, AffinityFlags.Resist), (AffinityElement.Ice, AffinityFlags.Weak),
            (AffinityElement.Fire, AffinityFlags.Weak), (AffinityElement.Strike, AffinityFlags.Null)),
        [12] = Row(12, 5, (AffinityElement.Dark, AffinityFlags.Drain), (AffinityElement.Light, AffinityFlags.Repel)),
    };

    private readonly RecordingAnnouncer announcer = new();
    private readonly ViewField field = new();
    private readonly List<string> logged = [];
    private bool on = true;
    private int loads;

    [Fact]
    public void OneEnemySaysItsLevelAndWeakness()
    {
        Assert.Equal("Enemy, level 6, weak to Fire.", Line(1));
    }

    [Fact]
    public void SeveralVariantsAreGroupedWithCountsAndWeaknessesFirst()
    {
        Assert.Equal(
            "2 enemies, level 4, weak to Fire and Ice, resists Slash, nulls Strike. Enemy, level 5, repels Light, drains Dark.",
            Line(2));
    }

    [Fact]
    public void ANameTheGameHasShownIsSaidInPlaceOfEnemy()
    {
        string? Name(int id) => id == 11 ? "Bramble" : null;

        Assert.Equal(
            "Bramble, 2 of them, level 4, weak to Fire and Ice, resists Slash, nulls Strike. Enemy, level 5, repels Light, drains Dark.",
            EnemyWeaknesses.Line(2, Encounters, Enemy, Name));
    }

    [Fact]
    public void AnEmptyEncounterOrOneOutsideTheTableIsNotKnown()
    {
        Assert.Equal(EnemyWeaknesses.UnknownText, Line(0));
        Assert.Equal(EnemyWeaknesses.UnknownText, Line(4));
        Assert.Equal(EnemyWeaknesses.UnknownText, Line(-1));
        Assert.Equal(EnemyWeaknesses.UnknownText, Line(null));
    }

    [Fact]
    public void AnEnemyTheTablesLackIsSaidAsUnknown()
    {
        Assert.Equal("Enemy, level 6, weak to Fire. Unknown enemy.", Line(3));
    }

    [Fact]
    public void BeforeTheTablesAreReadItSaysSo()
    {
        Assert.Equal(EnemyWeaknesses.NotReadText, EnemyWeaknesses.Line(1, null, null, _ => null));
        Assert.Equal(EnemyWeaknesses.NotReadText, EnemyWeaknesses.Line(1, Encounters, null, _ => null));
    }

    [Fact]
    public void WithTheEnemyTablesReadButNoEncounterTableItSaysItCantBeRead()
    {
        Assert.Equal(EnemyWeaknesses.UnreadableText, EnemyWeaknesses.Line(1, null, Enemy, _ => null));
    }

    [Fact]
    public void TheNearestLivingEnemyIsTheOneSaid()
    {
        var view = new FieldView(0, 0, 0, 0,
        [
            new FieldUnit(FieldKind.Person, 0, 0, 50),
            new FieldUnit(FieldKind.Enemy, 0, 0, 100, Hp: 0, Encounter: 3),
            new FieldUnit(FieldKind.Enemy, 0, 0, 900, Encounter: 2),
            new FieldUnit(FieldKind.Enemy, 300, 0, 0, Hp: 40, Encounter: 1),
        ]);

        Assert.Equal(1, EnemyWeaknesses.Nearest(view)?.Encounter);
        Assert.Null(EnemyWeaknesses.Nearest(view with { Units = [new FieldUnit(FieldKind.Door, 0, 0, 10)] }));
    }

    [Fact]
    public void TheKeySaysTheNearestEnemysLineAndIsHidden()
    {
        var control = Control();

        Assert.Empty(control.Keys([EnemyWeaknessBindings.Default.Key]));
        control.Keys([EnemyWeaknessBindings.Default.Key]);

        Assert.Equal(["Enemy, level 6, weak to Fire."], Said());
        Assert.Equal(1, loads);
        Assert.Equal(["enemy weaknesses: encounter=1 distance=300 said=Enemy, level 6, weak to Fire."], logged);
    }

    [Fact]
    public void TheChordSaysTheLineAndHidesOnlyA()
    {
        var control = Control();

        Assert.Equal(Lb, control.Pad(0, Lb | A, made: true));
        control.Pad(0, Lb | A, made: true);

        Assert.Equal(["Enemy, level 6, weak to Fire."], Said());
    }

    [Fact]
    public void WithNoEnemyNearItSaysSo()
    {
        field.View = field.View with { Units = [] };

        Control().Keys([EnemyWeaknessBindings.Default.Key]);

        Assert.Equal([EnemyWeaknesses.NoEnemyText], Said());
    }

    [Fact]
    public void OffOrOutOfFreeRoamTheKeyAndChordReachTheGame()
    {
        var control = Control();
        on = false;
        Assert.Equal([EnemyWeaknessBindings.Default.Key], control.Keys([EnemyWeaknessBindings.Default.Key]));
        Assert.Equal(Lb | A, control.Pad(0, Lb | A, made: true));
        control.Keys([]);
        control.Pad(0, 0, made: true);
        on = true;
        field.Roaming = false;
        Assert.Equal([EnemyWeaknessBindings.Default.Key], control.Keys([EnemyWeaknessBindings.Default.Key]));
        Assert.Equal(Lb | A, control.Pad(0, Lb | A, made: true));

        Assert.Empty(Said());
        Assert.Equal(0, loads);
    }

    [Fact]
    public void TheTieLogNamesTheNearestEnemysEncounterBesideTheBattlesEnemies()
    {
        long now = 0;
        var tie = new EncounterTieLog(field, () => now, logged.Add, () => Encounters) { On = () => on };

        tie.Poll();
        now += 1500;
        tie.Heard(new PlaythroughEvent("enemies", null, [new("count", "1"), new("rows", "10")]));
        tie.Heard(new PlaythroughEvent("battle", "not-ambush"));
        field.View = field.View with { Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 200, Encounter: 2)] };
        tie.Poll();
        // Within the interval of that read the field isn't read again.
        field.View = field.View with { Units = [new FieldUnit(FieldKind.Enemy, 0, 0, 100, Encounter: 3)] };
        now += EncounterTieLog.ReadIntervalMilliseconds - 1;
        tie.Poll();
        tie.Heard(new PlaythroughEvent("enemies", null, [new("count", "3"), new("rows", "12,11,?")]));

        Assert.Equal(
        [
            "encounter tie: battle rows=10; nearest field enemy 1500 ms before: encounter=1 table=10 distance=300 match=yes",
            "encounter tie: battle rows=12,11,?; nearest field enemy 249 ms before: encounter=2 table=11,12,11 distance=200 match=no",
        ], logged);
    }

    [Fact]
    public void TheTieLogReadsNothingWhileOffAndSaysWhenNoEnemyWasSeen()
    {
        var reads = 0;
        field.Reading = () => reads++;
        on = false;
        var tie = new EncounterTieLog(field, () => 0, logged.Add, () => null) { On = () => on, Load = () => loads++ };

        tie.Keys([]);
        Assert.Equal(0, loads);
        on = true;
        tie.Heard(new PlaythroughEvent("enemies", null, [new("rows", "10")]));

        Assert.Equal(0, reads);
        Assert.Equal(["encounter tie: battle rows=10; no field enemy seen before it"], logged);
    }

    private static string Line(int? encounter) => EnemyWeaknesses.Line(encounter, Encounters, Enemy, _ => null);

    private static EnemyRow? Enemy(int id) => Rows.GetValueOrDefault(id);

    private static EnemyRow Row(int id, int level, params (AffinityElement Element, AffinityFlags Flags)[] set)
    {
        var entries = new AffinityEntry[19];
        foreach (var (element, flags) in set)
        {
            entries[(int)element] = new AffinityEntry(0, flags);
        }
        return new EnemyRow(id, level, 100, 0, 0, 0, 0, null, null, entries);
    }

    private EnemyWeaknessesControl Control() => new(
        field, announcer, () => on, () => EnemyWeaknessBindings.Default,
        unit => EnemyWeaknesses.Line(unit.Encounter, Encounters, Enemy, _ => null), () => loads++)
    {
        Log = logged.Add,
    };

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private sealed class ViewField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public Action Reading { get; set; } = () => { };

        public FieldView View { get; set; } = new(
            0, 0, 0, 0, [new FieldUnit(FieldKind.Enemy, 300, 0, 0, Hp: 40, Encounter: 1)], MapId: 7);

        public bool InFreeRoam() => Roaming;

        public FieldView? Read()
        {
            Reading();
            return View;
        }

        public int? MapId() => View.MapId;

        public FieldPose? ReadPose() => View.Pose;
    }
}
