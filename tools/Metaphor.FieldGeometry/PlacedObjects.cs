using System.Globalization;
using System.Numerics;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>A placed object of a field: its kind (one of <see cref="PlacedObjects.Kinds"/>), the layout file it came
/// from, its record id (null for a volume, which the file names only) and name, where it stands, the walkable area
/// there (null off the navmesh), the raw type a chest or a <c>.obj</c> or <c>.gmk</c> record carries, its script link
/// (file and function), when known, and a person's message file (the <c>.npctbl</c>'s <c>.msg</c>; #2339).</summary>
public readonly record struct PlacedObject(string Kind, string Source, int? Id, string Name, Vector3 At, int? Area,
    string? Raw, string? Script, string? Function, string? Messages = null);

/// <summary>Every placed object of a field (#1869 item 2), from its layout files, read with
/// <see cref="LayoutRecords"/>: people (<c>.npc</c>, with the <c>.npctbl</c> talk script), enemy spawns (<c>.enm</c>),
/// chests (<c>.tbx</c>), gather points (<c>.gps</c>), and the <c>.hit</c> volumes that aren't exits (examine points and
/// triggers, with their collision script function). <c>.obj</c> and <c>.gmk</c> records keep their raw type and are
/// examine points, <see cref="Gimmick"/>s or <see cref="Prop"/>s by what names them. On game build 548ddc95… (Steam
/// build 18330018; docs/findings/world-model-objects-static.md,
/// docs/findings/world-model-objects-classified-static.md).</summary>
public static class PlacedObjects
{
    /// <summary>A person, from the field's <c>.npc</c>.</summary>
    public const string Npc = "npc";

    /// <summary>An enemy spawn point, from the field's <c>.enm</c>.</summary>
    public const string Enemy = "enemy";

    /// <summary>A chest, from the field's <c>.tbx</c>.</summary>
    public const string Chest = "chest";

    /// <summary>A gather point, from the field's <c>.gps</c>.</summary>
    public const string Gather = "gather";

    /// <summary>A <c>.hit</c> volume whose label is an examine prompt (<c>AccessPointName.msg</c>).</summary>
    public const string Examine = "examine";

    /// <summary>A <c>.hit</c> volume with a script function that loads no map and isn't an examine point.</summary>
    public const string Trigger = "trigger";

    /// <summary>A <c>.obj</c> or <c>.gmk</c> record the game's data names: a <see cref="GimmickTable"/> row of its
    /// field and name (<c>.gmk</c> only), or a function of its name in the field's gimmick or object script, which is
    /// then its script link. What the game does with it is [NEEDS VERIFICATION]
    /// (docs/findings/world-model-objects-classified-static.md).</summary>
    public const string Gimmick = "gimmick";

    /// <summary>A <c>.obj</c> or <c>.gmk</c> record nothing names: no gimmick table row, no prompt, no script function
    /// of its name. A placed model, by its raw type; that the player can't act on it is [NEEDS VERIFICATION].</summary>
    public const string Prop = "prop";

    /// <summary>A volume with no <c>.hittbl</c> row, so no function.</summary>
    public const string Unknown = "unknown";

    /// <summary>Every kind, in the order the files list them.</summary>
    public static IReadOnlyList<string> Kinds { get; } = [Npc, Enemy, Chest, Gather, Examine, Trigger, Gimmick, Prop, Unknown];

    private const string Layout = "COMMON/field/source/layout/";

    /// <summary>The field's people.</summary>
    public static string NpcPath(int a, int b) => $"{Layout}npc/{MapIconPoints.FieldName(a, b)}.npc";

    /// <summary>The field's enemy spawns.</summary>
    public static string EnemyPath(int a, int b) => $"{Layout}enemy/{MapIconPoints.FieldName(a, b)}.enm";

    /// <summary>The object files a field may have, each with its magic, the kind its records get, and whether they
    /// carry a raw type.</summary>
    public static IReadOnlyList<(string Label, string Magic, Func<int, int, string> Path, string Kind, bool Raw)> Files
    { get; } =
    [
        (".npc", "NPC", NpcPath, Npc, false),
        (".enm", "ENM", EnemyPath, Enemy, false),
        (".tbx", "TBX", InteractablesBuilder.ChestPath, Chest, true),
        (".gps", "GPS", InteractablesBuilder.GatherPath, Gather, false),
        (".obj", "OBJ", InteractablesBuilder.ObjectPath, Prop, true),
        (".gmk", "GMK", InteractablesBuilder.GimmickPath, Prop, true),
    ];

    /// <summary>The field's gimmick script, whose functions take the names of the <c>.gmk</c> records they serve.
    /// </summary>
    public static string GimmickScriptPath(int a, int b) => Script("gimmick", a, b);

    /// <summary>The field's object script, whose functions take the names of the <c>.obj</c> records they serve.
    /// </summary>
    public static string ObjectScriptPath(int a, int b) => Script("obj", a, b);

    /// <summary>Every archive path <see cref="Build"/> reads for field <c>f_&lt;a&gt;_&lt;b&gt;</c> besides the
    /// geometry's own.</summary>
    public static IReadOnlyList<string> PathsOf(int a, int b) =>
        [.. Files.Select(f => f.Path(a, b)), NpcTable.Path(a, b), GimmickTable.Path, GimmickScriptPath(a, b),
            ObjectScriptPath(a, b)];

    private static string Script(string folder, int a, int b) => $"COMMON/field/source/script/{ScriptName(folder, a, b)}.cnut";

    // A script as the objects' links name it: folder and file name, as "collision/f_0150_002" names a volume's.
    private static string ScriptName(string folder, int a, int b) => string.Create(CultureInfo.InvariantCulture,
        $"{folder}/{folder}_{a:0000}_{b:000}");

    // The names a script defines functions of, or none when it is missing or unreadable.
    private static HashSet<string> FunctionNames(byte[]? script) =>
        script is not null && SquirrelScript.Read(script) is { } functions
            ? functions.Where(f => f.Name is not null).Select(f => f.Name!).ToHashSet(StringComparer.Ordinal)
            : [];

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s objects from <paramref name="read"/> (null for a file the archive
    /// hasn't), with its built <paramref name="volumes"/>, the examine prompts' label hashes
    /// (<paramref name="pointLabels"/>; null when not read, so no volume is an examine point) and
    /// <paramref name="areaAt"/> for the walkable area at a position.</summary>
    public static IReadOnlyList<PlacedObject> Build(int a, int b, Func<string, byte[]?> read,
        IReadOnlyList<Volume> volumes, IReadOnlySet<string>? pointLabels, Func<Vector3, int?> areaAt)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(volumes);
        ArgumentNullException.ThrowIfNull(areaAt);
        var scripts = read(NpcTable.Path(a, b)) is { } table ? NpcTable.Parse(table) : null;
        var objects = new List<PlacedObject>();
        foreach (var (label, magic, path, kind, raw) in Files)
        {
            var records = read(path(a, b)) is { } bytes ? LayoutRecords.Parse(bytes, magic) ?? [] : [];
            if (kind == Prop && records.Count > 0)
            {
                objects.AddRange(Classified(a, b, label, records, read, pointLabels, areaAt));
                continue;
            }
            objects.AddRange(records.Select(r =>
            {
                // A link is a function to run: a row whose function is "-" links nothing, whatever its file.
                var script = kind == Npc && scripts is not null && scripts.TryGetValue(r.Name, out var s) &&
                    s.Function is not null ? s : default;
                return new PlacedObject(kind, label, r.Id, r.Name, r.Position, areaAt(r.Position),
                    raw ? RawType(r.Raw) : null, script.Script, script.Function, script.Messages);
            }));
        }

        var labels = read(FieldExits.TablePath(a, b)) is { } tableBytes ? FieldExits.ParseLabels(tableBytes) : null;
        var collision = Path.GetFileNameWithoutExtension(FieldExits.ScriptPath(a, b));
        // An exit whose map call the script tracing didn't resolve lands here as a trigger; the checks list those.
        foreach (var v in volumes.Where(v => v.To is null))
        {
            var examine = pointLabels is not null && labels is not null && labels.TryGetValue(v.Name, out var hash) &&
                pointLabels.Contains(hash);
            var kind = examine ? Examine : v.Function is not null ? Trigger : Unknown;
            // A volume is unknown only with no .hittbl row, and a .hit record holds no type, so it has no raw type.
            objects.Add(new(kind, ".hit", null, v.Name, v.At, v.Area, null,
                v.Function is null ? null : "collision/" + collision, v.Function));
        }
        return objects;
    }

    // A .obj or .gmk file's records: an examine point when its gimmick table row has a prompt label, a gimmick when
    // that table or the field's script names it, a prop otherwise.
    private static IEnumerable<PlacedObject> Classified(int a, int b, string label, IReadOnlyList<LayoutRecord> records,
        Func<string, byte[]?> read, IReadOnlySet<string>? pointLabels, Func<Vector3, int?> areaAt)
    {
        var folder = label == ".gmk" ? "gimmick" : "obj";
        var rows = folder == "gimmick" && read(GimmickTable.Path) is { } table ? GimmickTable.Parse(table) : null;
        var functions = FunctionNames(read(Script(folder, a, b)));
        var script = ScriptName(folder, a, b);
        foreach (var r in records)
        {
            string? hash = null;
            var inTable = rows is not null && rows.TryGetValue((a, b, r.Name), out hash);
            var prompt = hash is not null && pointLabels is not null && pointLabels.Contains(hash);
            var named = functions.Contains(r.Name);
            var kind = prompt ? Examine : inTable || named ? Gimmick : Prop;
            yield return new(kind, label, r.Id, r.Name, r.Position, areaAt(r.Position), RawType(r.Raw),
                named ? script : null, named ? r.Name : null);
        }
    }

    /// <summary>A raw type as the files write it: eight hex digits.</summary>
    public static string RawType(int raw) => "0x" + raw.ToString("x8", CultureInfo.InvariantCulture);
}
