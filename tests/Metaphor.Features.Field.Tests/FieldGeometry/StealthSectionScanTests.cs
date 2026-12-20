using System.Text.Json;
using Metaphor.FieldGeometry;
using static Metaphor.Features.Field.Tests.FieldGeometry.DungeonMechanismsTests;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The stealth sections' generator (#2144, docs/findings/stealth-section-discover-script-static.md): a trigger
/// volume that registers an enemy-discover script starts one, one that unregisters it ends it, and the flags they set
/// bound it. Made-up scripts and world model entries only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class StealthSectionScanTests
{
    private const string Path = "COMMON/field/source/script/collision/f_0151_007.cnut";

    private static JsonElement World(params string[] volumes) => JsonDocument.Parse(
        "{\"field\": \"f_0151_007\", \"maps\": [145], \"volumes\": [" +
        string.Join(", ", volumes.Select(v => $"{{\"name\": \"{v}\", \"function\": \"{v}\", \"at\": [0, 0, 0], \"area\": 0}}")) +
        "]}").RootElement;

    // Map 145's shape: e_1 sets three flags and registers through the script's own EnemySetUp_ALL; e_2 clears one of
    // them, sets two more and unregisters through EnemySetUp_Clear.
    private static byte[] Mine(bool withEnd = true) => Script(
        [
            Fn("e_1", ("EnemySetUp_ALL", []), ("BitOn", [0x2903L]), ("BitOn", [0x2a16L]), ("BitOn", [0x3c13L])),
            Fn("EnemySetUp_ALL", (StealthSectionScan.Register, ["Hakken1", 0xf9L])),
            .. withEnd
                ? new[]
                {
                    Fn("e_2", ("EnemySetUp_Clear", []), ("BitOff", [0x2903L]), ("BitOn", [0x3c14L]), ("BitOn", [0x2a04L])),
                    Fn("EnemySetUp_Clear", (StealthSectionScan.Unregister, ["Hakken1"])),
                }
                : [],
            Fn("w_1", ("DNG_G_callfield_areachange_runfront", [0x90L, 1L])),
        ]);

    [Fact]
    public void AVolumeThatRegistersADiscoverScriptStartsASectionBoundByTheFlagsBothSet()
    {
        var section = StealthSectionScan.ForField(World("e_1", "e_2", "w_1"), p => p == Path ? Mine() : null);

        Assert.NotNull(section);
        Assert.Equal([145], section.Maps);
        Assert.Equal("e_1", section.Starts);
        Assert.Equal(["e_2"], section.Ends);
        Assert.Equal([0x2a16, 0x3c13], section.On);
        Assert.Equal([0x2a04, 0x3c14], section.Off);
    }

    [Fact]
    public void ASectionWithNoEndIsLeftOut() =>
        Assert.Null(StealthSectionScan.ForField(World("e_1", "w_1"), p => p == Path ? Mine(withEnd: false) : null));

    // Every field script carries the shared library, whose DNG_ helpers register too (dungeon 7's): never followed.
    [Fact]
    public void ASharedHelperThatRegistersIsNotFollowed()
    {
        var script = Script(
            Fn("e_1", ("DNG_G_EnemySetUp_Sneak", ["Hakken1", 0x521L]), ("BitOn", [0x3c13L])),
            Fn("e_2", ("DNG_G_EnemySetUp_Re", ["Hakken1"]), ("BitOn", [0x3c14L])),
            Fn("DNG_G_EnemySetUp_Sneak", (StealthSectionScan.Register, ["Hakken1", 0x521L])),
            Fn("DNG_G_EnemySetUp_Re", (StealthSectionScan.Unregister, ["Hakken1"])));

        Assert.Null(StealthSectionScan.ForField(World("e_1", "e_2"), p => p == Path ? script : null));
    }

    // Two volumes that both register give no single start, so no window is read.
    [Fact]
    public void TwoStartingVolumesGiveNoSection()
    {
        var script = Script(
            Fn("e_1", (StealthSectionScan.Register, ["Hakken1", 0xf9L]), ("BitOn", [0x3c13L])),
            Fn("e_3", (StealthSectionScan.Register, ["Hakken2", 0xfaL]), ("BitOn", [0x3c15L])),
            Fn("e_2", (StealthSectionScan.Unregister, ["Hakken1"]), ("BitOn", [0x3c14L])));

        Assert.Null(StealthSectionScan.ForField(World("e_1", "e_2", "e_3"), p => p == Path ? script : null));
    }

    [Fact]
    public void AFieldWithoutAScriptHasNoSection() =>
        Assert.Null(StealthSectionScan.ForField(World("e_1"), _ => null));

    [Fact]
    public void TheJsonHasALinePerSectionAndTheModReadsIt()
    {
        var json = StealthSectionScan.Write([new("f_0151_007", [145], "e_1", ["e_2"], [0x2a16, 0x3c13], [0x2a04, 0x3c14])]);

        Assert.Contains(
            "    {\"field\": \"f_0151_007\", \"maps\": [145], \"starts\": \"e_1\", \"ends\": [\"e_2\"], " +
            "\"on\": [\"0x2a16\", \"0x3c13\"], \"off\": [\"0x2a04\", \"0x3c14\"]}\n", json, StringComparison.Ordinal);
        Assert.True(StealthSections.Parse(json).Live(145, f => f is 0x2a16 or 0x3c13));
    }

    [Fact]
    public void TheCommandDispatchesStealthAndNeedsAnArchive()
    {
        var error = new StringWriter();

        Assert.Equal(2, FieldGeometryCommand.Run(["--stealth", "base.cpk"], _ => null, TextWriter.Null, error));
        Assert.Equal(StealthSectionsRun.Usage, error.ToString().Trim());
    }

    // The committed file is pinned to the world model's build and lists released fields only.
    [Fact]
    public void TheCommittedFileIsOnTheWorldModelsBuildAndHoldsReleasedFieldsOnly()
    {
        var repo = Repository();
        using var doc = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(repo, StealthSectionsRun.DataPath)));
        var released = File.ReadAllLines(System.IO.Path.Combine(repo, FieldEnemiesRun.ReleasedFields))
            .Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(GeometryJson.Build, doc.RootElement.GetProperty("build").GetString());
        Assert.Equal(StealthSectionScan.Format, doc.RootElement.GetProperty("format").GetInt32());
        Assert.All(doc.RootElement.GetProperty("sections").EnumerateArray(),
            s => Assert.Contains(s.GetProperty("field").GetString()!, released));
    }

    private static string Repository()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(System.IO.Path.Combine(dir.FullName, "Metaphor.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
