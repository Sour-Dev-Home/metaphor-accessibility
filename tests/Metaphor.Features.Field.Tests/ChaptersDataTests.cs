using System.Text.Json;

namespace Metaphor.Features.Field.Tests;

/// <summary>The shipped <c>data/objectives/chapters.json</c> (#2226): one chapter per main mission, covering every
/// objective row of <c>row-setters.json</c> exactly once, in order, each starting at its main mission's flag
/// (docs/findings/chapters-whole-game-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class ChaptersDataTests
{
    private static readonly Lazy<JsonDocument> Chapters = new(() => Load("chapters.json"));

    private static readonly Lazy<JsonDocument> Rows = new(() => Load("row-setters.json"));

    [Fact]
    public void TheChaptersCoverEveryObjectiveRowExactlyOnceInOrder()
    {
        var rows = Rows.Value.RootElement.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("row").GetInt32()).ToList();
        var chapters = Chapters.Value.RootElement.GetProperty("chapters").EnumerateArray().ToList();

        var covered = chapters.SelectMany(c => Enumerable.Range(c.GetProperty("rows")[0].GetInt32(),
            c.GetProperty("rows")[1].GetInt32() - c.GetProperty("rows")[0].GetInt32() + 1)).ToList();

        Assert.Equal(rows, covered);
        Assert.Equal(Enumerable.Range(1, chapters.Count), chapters.Select(c => c.GetProperty("chapter").GetInt32()));
    }

    [Fact]
    public void EachChapterStartsAtItsMainMissionsFlag()
    {
        var starts = Rows.Value.RootElement.GetProperty("rows").EnumerateArray()
            .ToDictionary(r => r.GetProperty("row").GetInt32(), r => r.GetProperty("starts").GetString());

        foreach (var chapter in Chapters.Value.RootElement.GetProperty("chapters").EnumerateArray())
        {
            Assert.Equal(chapter.GetProperty("starts").GetString(), starts[chapter.GetProperty("rows")[0].GetInt32()]);
            Assert.StartsWith("MissionText_MainMission_", chapter.GetProperty("mission").GetString(), StringComparison.Ordinal);
        }
    }

    private static JsonDocument Load(string name)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent;
        }
        var root = folder?.FullName ?? throw new InvalidOperationException("no repository root");
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "data", "objectives", name)));
    }
}
