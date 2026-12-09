using System.Text;
using System.Text.RegularExpressions;

namespace Metaphor.StoryFlags;

/// <summary>A talk an <c>.npctbl</c> names: the NPC's script (<c>npc_0001_001_KING_01</c>, the file name of
/// <c>script/npc/npc_0001_001_KING_01.cnut</c>), its talk function (<c>talk01</c>), and the placed NPCs whose records
/// name it (<c>npc_0001_001_KING_01_01</c>).</summary>
public sealed record NpcTalk(string Script, string Function, IReadOnlyList<string> Npcs);

/// <summary>Reads the talk functions a field's NPC table, <c>layout/npc/f_&lt;a&gt;_&lt;b&gt;.npctbl</c>, names
/// (#1870). The table starts <c>NPCTBL</c>; its records are not decoded whole. A record holds NUL-padded NPC names, the
/// placed NPC's and, <see cref="NameSize"/> bytes on, its script's, then a third, and after them its talk functions,
/// <c>talkNN</c>, before the next record's names (docs/findings/story-events-from-scripts-static.md). On game
/// build 548ddc95… (Steam build 18330018).</summary>
public static partial class NpcTable
{
    /// <summary>The space each of a record's three names takes.</summary>
    public const int NameSize = 0x20;

    private const int MinName = 3;

    private static bool IsNpc(string name) => name.StartsWith("npc_", StringComparison.Ordinal);

    private static ReadOnlySpan<byte> Magic => "NPCTBL"u8;

    [GeneratedRegex("^talk[0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex TalkName();

    /// <summary>The talks in <paramref name="bytes"/>, one per script and function, in file order; null when the bytes
    /// aren't an NPC table.</summary>
    public static IReadOnlyList<NpcTalk>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (!bytes.StartsWith(Magic))
        {
            return null;
        }
        var names = Names(bytes);
        var talks = new List<(string Script, string Function)>();
        var npcs = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        string? script = null;
        var record = int.MinValue / 2;
        foreach (var (at, name) in names)
        {
            if (TalkName().IsMatch(name))
            {
                if (script is not null && !talks.Contains((script, name)))
                {
                    talks.Add((script, name));
                }
                continue;
            }
            // Two NPC names NameSize apart start a record, the placed NPC's then its script's, unless the first is the
            // script's of the record just started.
            if (!IsNpc(name) || at == record + NameSize || !names.TryGetValue(at + NameSize, out var second) ||
                !IsNpc(second))
            {
                continue;
            }
            record = at;
            script = second;
            if (!npcs.TryGetValue(script, out var list))
            {
                npcs[script] = list = [];
            }
            if (!list.Contains(name))
            {
                list.Add(name);
            }
        }
        return [.. talks.Select(t => new NpcTalk(t.Script, t.Function, npcs.TryGetValue(t.Script, out var n) ? n : []))];
    }

    // The runs of at least MinName printable ASCII bytes that end in a NUL, by where they start.
    private static SortedDictionary<int, string> Names(ReadOnlySpan<byte> bytes)
    {
        var names = new SortedDictionary<int, string>();
        var start = Magic.Length;
        for (var i = start; i < bytes.Length; i++)
        {
            var b = bytes[i];
            if (b is > 0x20 and < 0x7f)
            {
                continue;
            }
            if (b == 0 && i - start >= MinName)
            {
                names[start] = Encoding.ASCII.GetString(bytes[start..i]);
            }
            start = i + 1;
        }
        return names;
    }
}
