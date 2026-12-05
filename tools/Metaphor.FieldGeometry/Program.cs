// Field geometry (#1619 item 1): reads fields' navmesh and layout files from base.cpk and writes our own derived data
// (walkable areas, gaps between them, exits and triggers, arrival points, doors) as JSON
// (docs/findings/field-geometry-chapter1-static.md).
// Usage: dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- base.cpk f_0150_002 [...] [--out <file>]
// Exit 0 on success, 1 when a file can't be read or written, 2 on a usage error.

using Metaphor.FieldGeometry;

return FieldGeometryCommand.Run(args, Environment.GetEnvironmentVariable, Console.Out, Console.Error);
