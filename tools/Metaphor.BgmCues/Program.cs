// Writes the BGM cue table (#1619 item 4) to the git-ignored out/bgm-cues/: every cue of COMMON/sound/bgm.acb with
// its id, name, length, waveforms, loop points and tempo, read from the sheet's @UTF tables only
// (docs/findings/bgm-cue-table-static.md). The soundtrack command (#1615) puts a soundtrack analysis' tempo and keys on
// the matched cues in data/music/bgm-tempo.json (docs/findings/bgm-cue-soundtrack-keys.md).
// Usage: dotnet run --project tools/Metaphor.BgmCues -c Release -v q -- [--game <folder> | --acb <file>]
//        dotnet run --project tools/Metaphor.BgmCues -c Release -v q -- soundtrack --analysis <file> [--check]
// Exit 0 on success, 1 when the sheet couldn't be read (or the table is out of date), 2 on a usage error or a refused
// path.

using Metaphor.BgmCues;

return args is ["soundtrack", .. var rest]
    ? SoundtrackCommand.Run(rest, Directory.GetCurrentDirectory(), Console.Out, Console.Error)
    : BgmCuesCommand.Run(args, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Console.Error);
