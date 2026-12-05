using System.Text;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>Writes fields' interactables as JSON, one record per line, as <see cref="GeometryJson"/> does: ids,
/// positions, kinds, flags and label hashes only, never the game's words.</summary>
public static class InteractablesJson
{
    /// <summary>The JSON for <paramref name="fields"/>.</summary>
    public static string Write(IEnumerable<FieldInteractables> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var text = new StringBuilder();
        text.Append("{\n  \"build\": ").Append(Str(Build)).Append(",\n");
        text.Append("  \"source\": \"tools/Metaphor.FieldGeometry, docs/findings/field-items-chapter1-static.md\",\n");
        text.Append("  \"fields\": [\n");
        var first = true;
        foreach (var f in fields)
        {
            text.Append(first ? "" : ",\n");
            first = false;
            text.Append("    {\n      \"field\": ").Append(Str(f.Field)).Append(",\n");
            List(text, "pickups", f.Pickups, Pickup);
            List(text, "chests", f.Chests, Placed);
            List(text, "objects", f.Objects, Placed);
            List(text, "gimmicks", f.Gimmicks, Placed);
            List(text, "examines", f.Examines, e => $"{{\"volume\": {Str(e.Volume)}, \"label\": {Str(e.Label)}, " +
                $"\"point\": {Bool(e.Point)}, \"kind\": {Opt(e.Kind)}, \"requires\": {Flag(e.Requires)}, " +
                $"\"done\": {Flag(e.Done)}, \"at\": {Vec(e.At)}}}", last: true);
            text.Append("    }");
        }
        text.Append("\n  ]\n}\n");
        return text.ToString();
    }

    private static string Pickup(Pickup p)
    {
        var row = p.Row;
        var kind = row is not { } r ? "null" : Str(r.Access ? "access" : "item");
        return $"{{\"point\": {Int(p.Point)}, \"name\": {Str(p.Name)}, \"at\": {Vec(p.At)}, " +
            $"\"bit\": {Opt(row?.Bit)}, \"kind\": {kind}, \"item\": {Flag(row?.Item)}, " +
            $"\"itemLabel\": {OptStr(p.ItemLabel)}, \"count\": {Opt(row?.Count)}, \"flagA\": {Flag(row?.FlagA)}, " +
            $"\"flagB\": {Flag(row?.FlagB)}, \"label\": {OptStr(row?.Label)}}}";
    }

    private static string Placed(Placed p) => $"{{\"id\": {Int(p.Id)}, \"name\": {Str(p.Name)}, \"at\": {Vec(p.At)}}}";
}
