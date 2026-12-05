using System.Numerics;
using Metaphor.Core.Messages;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>A gather point from the field's <c>.gps</c> layout, with its gather table row when one names it: the taken
/// bit, whether it is an access point, the item, its name label hash from the item tables, the count, the flags and
/// the prompt label. The row's fields are null when no row names the point.</summary>
public readonly record struct Pickup(int Point, string Name, Vector3 At, GatherRow? Row, string? ItemLabel);

/// <summary>A record of a layout file placed as it is (a chest, an object or a gimmick): its id, name and position.
/// </summary>
public readonly record struct Placed(int Id, string Name, Vector3 At);

/// <summary>A labelled <c>.hit</c> volume: its name, the label hash its <c>.hittbl</c> row holds, whether that is an
/// <c>AccessPointName.msg</c> label (an examine point's prompt; null when the message file wasn't read), the row's
/// kind and flags, and its centre.</summary>
public readonly record struct Examine(string Volume, string Label, bool? Point, int? Kind, int? Requires, int? Done,
    Vector3 At);

/// <summary>One field's things to pick up, open or examine.</summary>
public sealed record FieldInteractables(
    string Field,
    IReadOnlyList<Pickup> Pickups,
    IReadOnlyList<Placed> Chests,
    IReadOnlyList<Placed> Objects,
    IReadOnlyList<Placed> Gimmicks,
    IReadOnlyList<Examine> Examines);

/// <summary>Builds <see cref="FieldInteractables"/> from a field's layout files (#1619 item 2), read with the one
/// layout decoder, <see cref="LayoutRecords"/>. Pure: the archive and the tables are the caller's
/// (docs/findings/field-items-chapter1-static.md).</summary>
public static class InteractablesBuilder
{
    /// <summary>The English examine prompts' message file, read only for its labels.</summary>
    public const string PointNamesPath = "EN/message/AccessPointName.msg";

    private const string Layout = "COMMON/field/source/layout/";

    /// <summary>The field's gather points.</summary>
    public static string GatherPath(int a, int b) => $"{Layout}pos/{MapIconPoints.FieldName(a, b)}.gps";

    /// <summary>The field's chests.</summary>
    public static string ChestPath(int a, int b) => $"{Layout}tbox/{MapIconPoints.FieldName(a, b)}.tbx";

    /// <summary>The field's objects.</summary>
    public static string ObjectPath(int a, int b) => $"{Layout}obj/{MapIconPoints.FieldName(a, b)}.obj";

    /// <summary>The field's gimmicks.</summary>
    public static string GimmickPath(int a, int b) => $"{Layout}gimmick/{MapIconPoints.FieldName(a, b)}.gmk";

    /// <summary>The labels of an <c>AccessPointName.msg</c> source, as their hashes.</summary>
    public static IReadOnlySet<string> PointLabels(string source) =>
        MessageLibrary.Parse(source).Select(m => MessageLibrary.LabelHash(m.Label)).ToHashSet(StringComparer.Ordinal);

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c> from <paramref name="read"/> (null for a file the archive hasn't),
    /// joined to <paramref name="gathers"/>' rows, <paramref name="itemLabel"/> (an item id's name label hash) and
    /// <paramref name="pointLabels"/>, each null when not read.</summary>
    public static FieldInteractables Build(int a, int b, Func<string, byte[]?> read, IReadOnlyList<GatherRow>? gathers,
        Func<int, string?>? itemLabel, IReadOnlySet<string>? pointLabels)
    {
        ArgumentNullException.ThrowIfNull(read);
        IReadOnlyList<LayoutRecord> Records(string path, string magic) =>
            read(path) is { } bytes ? LayoutRecords.Parse(bytes, magic) ?? [] : [];
        static Placed Place(LayoutRecord r) => new(r.Id, r.Name, r.Position);

        var rows = (gathers ?? []).Where(r => r.A == a && r.B == b).GroupBy(r => r.Point)
            .ToDictionary(g => g.Key, g => g.First());
        var pickups = Records(GatherPath(a, b), "GPS").Select(r =>
        {
            GatherRow? row = rows.TryGetValue(r.Id, out var known) ? known : null;
            var label = row?.Item is { } item && itemLabel is not null ? itemLabel(item) : null;
            return new Pickup(r.Id, r.Name, r.Position, row, label);
        }).ToList();

        var examines = new List<Examine>();
        if (read(FieldExits.HitPath(a, b)) is { } hitBytes && read(FieldExits.TablePath(a, b)) is { } tableBytes &&
            FieldExits.ParseHits(hitBytes) is { } hits && FieldExits.ParseLabels(tableBytes) is { } labels)
        {
            examines.AddRange(ExaminePointSource.Join(hits, labels, FieldExits.ParseTable(tableBytes)).Select(p =>
                new Examine(p.Volume, p.LabelHash, pointLabels?.Contains(p.LabelHash), p.Row?.Kind, p.Row?.Requires,
                    p.Row?.Done, new(p.X, p.Y, p.Z))));
        }

        return new(MapIconPoints.FieldName(a, b), pickups, [.. Records(ChestPath(a, b), "TBX").Select(Place)],
            [.. Records(ObjectPath(a, b), "OBJ").Select(Place)], [.. Records(GimmickPath(a, b), "GMK").Select(Place)],
            examines);
    }
}
