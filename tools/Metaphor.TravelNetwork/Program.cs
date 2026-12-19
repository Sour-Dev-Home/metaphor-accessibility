// The travel network (#2195): reads the travel map's point and path tables from base.cpk and writes each region's
// destinations, routes and unlock flags as JSON (docs/findings/travel-network-static.md).
// Usage: dotnet run --project tools/Metaphor.TravelNetwork -c Release -v q -- base.cpk [--out-dir data/travel]
// Exit 0 on success, 1 when a table can't be read, 2 on a usage error.

using Metaphor.TravelNetwork;

return TravelNetworkCommand.Run(args, Environment.GetEnvironmentVariable, Console.Out, Console.Error);
