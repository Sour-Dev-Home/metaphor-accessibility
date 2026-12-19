// The story flag graph (#1619 item 3): reads the game's compiled scripts extracted with Metaphor.CpkExtract and writes,
// for each guarded block of each script function, the story flags it needs and the ones it sets, in story order
// (docs/findings/story-order-from-scripts-static.md).
// Usage: dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- <scripts folder> [--from 0x1166]
//        [--to 0x1193] [--out out/story-flags] [--check <evidence.txt>]
//        [--objectives data/objectives/story-triggers.json] (the objective key's story triggers, #652)
//        dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --inventory <extracted folder>
//        [--out out/script-inventory] (every format, its reader and failures, and the scripts' calls, #1870;
//        docs/findings/script-inventory-for-the-flag-graph-static.md)
//        dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --calendar <extracted folder> [--out data/calendar]
//        [--check] (the calendar data, #2190; docs/findings/calendar-schedule-and-time-gates-static.md)
// Exit 0 on success, 2 on a usage error or a missing folder or file.

using Metaphor.StoryFlags;

return StoryFlagsCommand.Run(args, Console.Out, Console.Error);
