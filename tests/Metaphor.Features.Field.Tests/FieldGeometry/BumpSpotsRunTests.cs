using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The <c>--bump-spots</c> stage (#2198): a made-up bump log into the files for review; only confirmed spots, only
/// positions and counts. No game data.</summary>
[Trait("Category", "Unit")]
public sealed class BumpSpotsRunTests
{
    private static Bump At(float x, float z, double degrees, long at = 1700000000) => new(x, 0, z, degrees * Math.PI / 180, at);

    private static string Log(params (string Field, Bump[] Bumps)[] fields) =>
        BumpLogFile.Write(fields.ToDictionary(f => f.Field, f => f.Bumps.ToList()));

    [Fact]
    public void OnlyConfirmedSpotsAreExportedAsPositionsAndCountsWithoutTimesOrFacings()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var log = Path.Combine(root, "log.json");
            File.WriteAllText(log, Log(
                ("f_0151_007", [At(100, 100, 0), At(110, 100, 90), At(900, 900, 0), At(900, 900, 10)]),
                ("f_0151_008", [At(5, 5, 0)])));
            var output = new StringWriter();

            var code = BumpSpotsRun.Run(log, root, BumpSpotsRun.Folder, output, new StringWriter());

            Assert.Equal(0, code);
            var written = File.ReadAllText(Path.Combine(root, BumpSpotsRun.Folder, "f_0151_007.json"));
            Assert.False(File.Exists(Path.Combine(root, BumpSpotsRun.Folder, "f_0151_008.json")));
            using var document = System.Text.Json.JsonDocument.Parse(written);
            var spot = Assert.Single(document.RootElement.GetProperty("spots").EnumerateArray());
            Assert.Equal(["x", "y", "z", "bumps"], spot.EnumerateObject().Select(p => p.Name));
            Assert.Equal(105, spot.GetProperty("x").GetDouble());
            Assert.Equal(2, spot.GetProperty("bumps").GetInt32());
            Assert.DoesNotContain("1700000000", written, StringComparison.Ordinal);
            Assert.Contains("1 fields, 1 spots", output.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AFileThatIsNotABumpLogIsRefusedAndWritesNothing()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var log = Path.Combine(root, "log.json");
            File.WriteAllText(log, "{\"maps\": {}}");
            var error = new StringWriter();

            Assert.Equal(1, BumpSpotsRun.Run(log, root, BumpSpotsRun.Folder, new StringWriter(), error));
            Assert.Equal(1, BumpSpotsRun.Run(Path.Combine(root, "missing.json"), root, BumpSpotsRun.Folder, new StringWriter(), error));
            Assert.False(Directory.Exists(Path.Combine(root, BumpSpotsRun.Folder)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AFieldNameThatIsNoFileNameIsNeverWritten()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var log = Path.Combine(root, "log.json");
            File.WriteAllText(log, Log(("..\\..\\evil", [At(1, 1, 0), At(1, 1, 90)])));

            Assert.Equal(0, BumpSpotsRun.Run(log, root, BumpSpotsRun.Folder, new StringWriter(), new StringWriter()));
            Assert.False(Directory.Exists(Path.Combine(root, BumpSpotsRun.Folder)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AnOutputFolderOutsideTheRepositoryIsRefused()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var log = Path.Combine(root, "log.json");
            File.WriteAllText(log, Log(("f_0151_007", [At(1, 1, 0), At(1, 1, 90)])));

            Assert.Equal(1, BumpSpotsRun.Run(log, root, "..", new StringWriter(), new StringWriter()));
            Assert.Equal(1, BumpSpotsRun.Run(log, root, Path.GetTempPath(), new StringWriter(), new StringWriter()));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheCommandRoutesTheStageAndAnswersAWrongCallWithItsUsage()
    {
        var error = new StringWriter();

        var code = FieldGeometryCommand.Run(["--bump-spots"], _ => null, new StringWriter(), error);

        Assert.Equal(2, code);
        Assert.Contains("--bump-spots", error.ToString(), StringComparison.Ordinal);
    }
}
