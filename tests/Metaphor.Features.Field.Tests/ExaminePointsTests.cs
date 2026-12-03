using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>The testing setting <c>field.examinePoints</c> (#949, docs/findings/field-prompt-volumes-are-kind-2-rows.md):
/// each open examine point (a kind 2 row with an <c>AccessPointName.msg</c> label) with no thing to examine on it is
/// listed as one, by the game's words. Made-up bytes and words only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class ExaminePointsTests
{
    private const int Map = 1;
    private const string Window = "AccessPointName_Test_01";
    private const string Place = "MapName_Test_01";
    private const int Needed = 0x1193;
    private const int Done = 0x11f1;

    private static readonly Dictionary<string, GameMessage> Messages = new()
    {
        [Hash(Window)] = new(Window, null, "Glass Window"),
        [Hash(Place)] = new(Place, null, "Somewhere"),
    };

    private static string Hash(string label) => new(label == Window ? '1' : '2', 32);

    private static ExaminePoint Point(
        int x = 2725, int z = 3980, string label = Window, int? kind = ExaminePointsGate.PromptKind,
        int? requires = null, int? done = null, bool row = true) =>
        new("collision_action_001_00", Hash(label), x, 7, z,
            row ? new HitRow("Col_Action01", requires, done, kind) : null);

    private static ExaminePointsGate Gate(
        IReadOnlyList<ExaminePoint> points, FieldView view, bool on = true, Func<int, bool?>? flag = null) => new(
        new ViewField(view), map => map == Map ? (1, 1) : null, (_, _) => points,
        hash => ExamineNamesGate.Words(Messages.GetValueOrDefault(hash), text => text), flag ?? (_ => null), () => on);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: Map);

    [Fact]
    public void AnOpenPointWithNothingOnItIsAThingToExamineByTheGamesName()
    {
        var unit = Assert.Single(Gate([Point()], View()).Read()!.Units);

        Assert.Equal(FieldKind.Examinable, unit.Kind);
        Assert.Equal(NearbyKind.Examine, unit.Says);
        Assert.Equal("Glass Window", unit.Name);
        Assert.Equal((2725f, 7f, 3980f), (unit.X, unit.Y, unit.Z));
    }

    [Fact]
    public void WithTheSettingOffNothingIsAdded()
    {
        Assert.Empty(Gate([Point()], View(), on: false).Read()!.Units);
    }

    [Fact]
    public void OnlyAPromptRowWithAnExamineLabelCounts()
    {
        IReadOnlyList<ExaminePoint> points =
        [
            Point(kind: 1), Point(kind: null), Point(row: false), Point(label: Place),
        ];

        Assert.Empty(Gate(points, View()).Read()!.Units);
    }

    [Fact]
    public void APointShutByItsFlagsIsLeftOut()
    {
        var flags = new Dictionary<int, bool> { [Needed] = false, [Done] = true };
        IReadOnlyList<ExaminePoint> points = [Point(requires: Needed), Point(done: Done)];

        Assert.Empty(Gate(points, View(), flag: f => flags.GetValueOrDefault(f)).Read()!.Units);
        flags[Needed] = true;
        flags[Done] = false;
        Assert.Equal(2, Gate(points, View(), flag: f => flags.GetValueOrDefault(f)).Read()!.Units.Count);
    }

    [Fact]
    public void AThingToExamineOnThePointKeepsItAndAPersonBesideItDoesNot()
    {
        var thing = new FieldUnit(FieldKind.Examinable, 2725 + 200, 0, 3980);
        var person = new FieldUnit(FieldKind.Person, 2725, 0, 3980 + 100);

        Assert.Equal([thing], Gate([Point()], View(thing)).Read()!.Units);
        Assert.Equal(2, Gate([Point()], View(person)).Read()!.Units.Count);
    }

    [Fact]
    public void ATableRowGivesItsKind()
    {
        var bytes = FieldExitsTests.Table(0, ("collision_action_001_00", "Col_Action01"));
        BitConverter.GetBytes((ushort)2).CopyTo(bytes, 0x10 + 0x2c);

        Assert.Equal(2, FieldExits.ParseTable(bytes)!["collision_action_001_00"].Kind);
    }

    [Fact]
    public void JoinGivesEachPointItsRow()
    {
        var row = new HitRow("Col_Action01", Needed, Done, 2);
        var points = ExaminePointSource.Join(
            [("collision_action_001_00", 1f, 2f, 3f)],
            new Dictionary<string, string> { ["collision_action_001_00"] = "AB" },
            new Dictionary<string, HitRow> { ["collision_action_001_00"] = row });

        Assert.Equal(row, Assert.Single(points).Row);
    }

    private sealed class ViewField(FieldView view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view.MapId;

        public FieldPose? ReadPose() => view.Pose;
    }
}
