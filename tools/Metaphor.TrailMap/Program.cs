// The trail map (#1586): reads a Debug session's trail.txt and writes each map's points and events and the map-link
// graph as Markdown (docs/contributors/how-to/fit-objective-markers.md).
// Usage: dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- <trail.txt> [--out <map.md>]
// Exit 0 on success, 2 on a usage error or a missing file.

using Metaphor.TrailMap;

return TrailCommand.Run(args, Console.Out, Console.Error);
