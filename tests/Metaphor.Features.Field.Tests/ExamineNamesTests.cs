using System.Text;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>The testing setting <c>field.examineNames</c> (#687, docs/findings/field-examine-points-name-things-to-examine.md):
/// a thing said as something to examine takes the game's name for the labelled examine volume nearest it. Made-up bytes
/// and words only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class ExamineNamesTests
{
    private const int Map = 1;
    private const string Igniter = "AccessPointName_Test_01";
    private const string Window = "AccessPointName_Test_02";
    private const string Place = "MapName_Test_01";

    private static readonly IReadOnlyList<ExaminePoint> Points =
    [
        new("collision_action_002_00", Hash(Igniter), -2650, 0, 11490),
        new("collision_action_001_00", Hash(Window), 2725, 0, 3980),
        new("collision_003", Hash(Place), 0, 0, -8854),
    ];

    private static readonly Dictionary<string, GameMessage> Messages = new()
    {
        [Hash(Igniter)] = new(Igniter, null, "Shop Igniter\n"),
        [Hash(Window)] = new(Window, null, "Glass Window"),
        [Hash(Place)] = new(Place, null, "Somewhere"),
    };

    // Made-up label hashes; the empty string's MD5 marks a row with no label.
    private static string Hash(string label) =>
        new(label switch { Igniter => '1', Window => '2', _ => '3' }, 32);

    private const string NoLabel = "D41D8CD98F00B204E9800998ECF8427E";

    // A .hittbl whose rows each hold a label hash at +0x0 (16 bytes) and a volume name at +0x40.
    private static byte[] LabelTable(params (byte[] Label, string Volume)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * FieldExits.RowSize)];
        "HITTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * FieldExits.RowSize);
            rows[i].Label.CopyTo(bytes, at);
            Convert.FromHexString(NoLabel).CopyTo(bytes, at + 0x10);
            Encoding.ASCII.GetBytes(rows[i].Volume).CopyTo(bytes, at + 0x40);
        }
        return bytes;
    }

    private static ExamineNamesGate Gate(FieldView view, bool on = true, int? fileMap = Map) => new(
        new ViewField(view), map => map == fileMap ? (1, 1) : null, (_, _) => Points,
        hash => ExamineNamesGate.Words(Messages.GetValueOrDefault(hash), text => text), () => on);

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units, MapId: Map);

    [Fact]
    public void OfTwoPointsInReachTheNearerNamesIt()
    {
        IReadOnlyList<ExaminePoint> near =
        [
            new("collision_a", Hash(Window), 200, 0, 0),
            new("collision_b", Hash(Igniter), 50, 0, 0),
        ];
        var gate = new ExamineNamesGate(
            new ViewField(View(new FieldUnit(FieldKind.Examinable, 0, 0, 0))), _ => (1, 1), (_, _) => near,
            hash => ExamineNamesGate.Words(Messages.GetValueOrDefault(hash), text => text), () => true);

        Assert.Equal("Shop Igniter", gate.Read()!.Units[0].Name);
    }

    [Fact]
    public void ALabelsWordsAreLookedUpOnceFoundButAgainUntilThen()
    {
        var asked = 0;
        var compiled = false;
        var gate = new ExamineNamesGate(
            new ViewField(View(new FieldUnit(FieldKind.Examinable, 2725, 0, 3980))), _ => (1, 1), (_, _) => Points,
            hash =>
            {
                asked++;
                return compiled ? ExamineNamesGate.Words(Messages.GetValueOrDefault(hash), text => text) : null;
            },
            () => true);

        Assert.Null(gate.Read()!.Units[0].Name);
        compiled = true;
        Assert.Equal("Glass Window", gate.Read()!.Units[0].Name);
        Assert.Equal("Glass Window", gate.Read()!.Units[0].Name);
        Assert.Equal(2, asked);
    }

    [Fact]
    public void TheSourceReadsAFieldOnceAndAMissingFileGivesNoPoints()
    {
        var reads = new List<string>();
        var hits = FieldExitsTests.Hits(("collision_action_002_00", -2650, 0, 11490));
        var table = LabelTable((Convert.FromHexString(Hash(Igniter)), "collision_action_002_00"));
        var source = new ExaminePointSource(
            (path, _) =>
            {
                reads.Add(path);
                return path.Contains("f_0001_001", StringComparison.Ordinal)
                    ? path.EndsWith(".hit", StringComparison.Ordinal) ? hits : table
                    : null;
            },
            _ => { }, load => Task.FromResult(load()));

        Assert.Single(source.For(1, 1)!);
        Assert.Single(source.For(1, 1)!);
        Assert.Empty(source.For(2, 1)!);
        Assert.Equal(4, reads.Count);
    }

    [Fact]
    public void AnUnreadableOrThrowingFileGivesNull()
    {
        var bad = new ExaminePointSource((_, _) => [1, 2, 3], _ => { }, load => Task.FromResult(load()));
        var throwing = new ExaminePointSource(
            (_, _) => throw new IOException("x"), _ => { }, load => Task.FromResult(load()));

        Assert.Null(bad.For(1, 1));
        Assert.Null(throwing.For(1, 1));
    }

    [Fact]
    public void ALabelledRowGivesItsVolumesHashAndCentre()
    {
        var hits = FieldExitsTests.Hits(("collision_action_002_00", -2650, 0, 11490), ("collision_000", 5, 0, 5));
        var table = LabelTable(
            (Convert.FromHexString(Hash(Igniter)), "collision_action_002_00"),
            (Convert.FromHexString(NoLabel), "collision_000"));

        var points = ExaminePointSource.Join(FieldExits.ParseHits(hits)!, FieldExits.ParseLabels(table)!);

        Assert.Equal([new ExaminePoint("collision_action_002_00", Hash(Igniter), -2650, 0, 11490)], points);
    }

    [Fact]
    public void RowsWithNoLabelOrNoVolumeAreLeftOut()
    {
        var labels = FieldExits.ParseLabels(LabelTable(
            (new byte[16], "collision_a"), (Convert.FromHexString(NoLabel), "collision_b"),
            (Convert.FromHexString(Hash(Window)), "")))!;

        Assert.Empty(labels);
        Assert.Null(FieldExits.ParseLabels("NOTTBL\0\0\0\0\0\0\0\0\0\0"u8));
    }

    [Fact]
    public void OnAThingToExamineTakesTheNearestPointsName()
    {
        var view = Gate(View(new FieldUnit(FieldKind.Examinable, -2600, 24, 11400))).Read()!;

        Assert.Equal("Shop Igniter", view.Units[0].Name);
    }

    [Fact]
    public void APersonToCheckIsNamedButAPersonToTalkToIsNot()
    {
        var view = Gate(View(
            new FieldUnit(FieldKind.Person, -2650, 0, 11300, CheckPrompt: true),
            new FieldUnit(FieldKind.Person, 2725, 0, 4000))).Read()!;

        Assert.Equal("Shop Igniter", view.Units[0].Name);
        Assert.Null(view.Units[1].Name);
    }

    [Fact]
    public void BeyondReachOrWithAPlacesLabelItStaysNameless()
    {
        var view = Gate(View(
            new FieldUnit(FieldKind.Examinable, 2725 + ExamineNamesGate.Reach + 1, 0, 3980),
            new FieldUnit(FieldKind.Examinable, 0, 0, -8854))).Read()!;

        Assert.All(view.Units, unit => Assert.Null(unit.Name));
    }

    [Fact]
    public void ANamedThingKeepsItsName()
    {
        var view = Gate(View(new FieldUnit(FieldKind.Examinable, 2725, 0, 3980, Name: "Mine"))).Read()!;

        Assert.Equal("Mine", view.Units[0].Name);
    }

    [Fact]
    public void OffOrOnAnUnknownMapTheViewIsUnchanged()
    {
        var view = View(new FieldUnit(FieldKind.Examinable, 2725, 0, 3980));

        Assert.Same(view, Gate(view, on: false).Read());
        Assert.Same(view, Gate(view, fileMap: 99).Read());
    }

    [Fact]
    public void WordsAreTheFirstCleanedLineOfAnExamineLabel()
    {
        Assert.Equal("Glass Window", ExamineNamesGate.Words(
            new(Window, null, "<x>Glass Window\nmore"), text => text.Replace("<x>", "", StringComparison.Ordinal)));
        Assert.Null(ExamineNamesGate.Words(new(Place, null, "Somewhere"), text => text));
        Assert.Null(ExamineNamesGate.Words(new(Window, null, " "), text => text));
        Assert.Null(ExamineNamesGate.Words(null, text => text));
    }

    private sealed class ViewField(FieldView view) : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => view;

        public int? MapId() => view.MapId;

        public FieldPose? ReadPose() => view.Pose;
    }
}
