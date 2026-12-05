// Writes the BGM cue table (#1619 item 4) to the git-ignored out/bgm-cues/: every cue of COMMON/sound/bgm.acb with
// its id, name, length, waveforms, loop points and tempo, read from the sheet's @UTF tables only
// (docs/findings/bgm-cue-table-static.md).
// Usage: dotnet run --project tools/Metaphor.BgmCues -c Release -v q -- [--game <folder> | --acb <file>]
// Exit 0 on success, 1 when the sheet couldn't be read, 2 on a usage error or a refused path.

using Metaphor.BgmCues;

return BgmCuesCommand.Run(args, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Console.Error);
