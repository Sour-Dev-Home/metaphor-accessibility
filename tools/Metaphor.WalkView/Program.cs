// The walk viewer (#2401): turns a virtual walk's trace into one SVG and HTML page per walk and map, plus an index.
// Usage: dotnet run --project tools/Metaphor.WalkView -c Release -v q -- <trace folder> [--data data/fields] [--out out/walk-view]
// Exit 0 on success, 2 on a usage error or an unreadable trace.

using Metaphor.WalkView;

return WalkViewCommand.Run(args, Console.Out, Console.Error);
