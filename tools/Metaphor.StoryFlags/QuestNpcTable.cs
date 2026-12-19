using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.StoryFlags;

/// <summary>Links the quest NPC table's rows (<see cref="QuestNpcLayout"/>, #1870) to the fields their map ids name, as
/// an <c>.npctbl</c>'s talks would be. On game build 548ddc95… (Steam build 18330018).</summary>
public static class QuestNpcTable
{
    /// <summary>The table's file name, beside <c>MapData.bin</c> in <c>COMMON/init/data</c>.</summary>
    public const string FileName = "QuestNpcLayout.bin";

    private const string MapFileName = "MapData.bin";

    /// <summary>Adds each row's talks to <paramref name="tables"/>, at the field <paramref name="fileOf"/> gives its map
    /// (<c>f_&lt;a&gt;_&lt;b&gt;</c>), as an <c>.npctbl</c>'s would be; a row with no script or talk, or whose map names no
    /// field, is left out. Returns
    /// how many rows were linked.</summary>
    public static int Link(TriggerTables tables, IReadOnlyList<QuestNpc> rows, Func<int, (int A, int B)?> fileOf)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(fileOf);
        var linked = 0;
        foreach (var row in rows)
        {
            if (row.Script.Length == 0 || row.Talks.Count == 0 || row.Map is not { } map || fileOf(map) is not { } file)
            {
                continue;
            }
            var field = $"f_{file.A:D4}_{file.B:D3}";
            if (!tables.Talks.TryGetValue(row.Script, out var list))
            {
                tables.Talks[row.Script] = list = [];
            }
            foreach (var talk in row.Talks)
            {
                list.Add((field, new NpcTalk(row.Script, talk, row.Npc.Length == 0 ? [] : [row.Npc])));
            }
            linked++;
        }
        return linked;
    }

    /// <summary>Links the rows of the first <see cref="FileName"/> under <paramref name="root"/> through the
    /// <c>MapData.bin</c> beside it; 0 when either is missing or unreadable.</summary>
    public static int LinkFrom(string root, TriggerTables tables)
    {
        var file = Directory.EnumerateFiles(root, FileName, SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .FirstOrDefault();
        var maps = file is null ? null : Path.Combine(Path.GetDirectoryName(file)!, MapFileName);
        if (file is null || !File.Exists(maps) || QuestNpcLayout.Parse(File.ReadAllBytes(file)) is not { } rows ||
            NavMapFiles.Parse(File.ReadAllBytes(maps)) is not { } files)
        {
            return 0;
        }
        return Link(tables, rows, files.FileOf);
    }
}
