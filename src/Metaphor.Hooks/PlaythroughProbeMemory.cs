#if DEBUG
using Metaphor.Core;
using Metaphor.Core.Logging;

namespace Metaphor.Hooks;

/// <summary>The playthrough probes' reads (#1598), Debug builds with <see cref="OptInFile"/> in the mod's folder only:
/// copies of the story flag table and the quest records from the game-data block <c>G</c>, at
/// <see cref="PlaythroughProbeLayout"/>'s offsets (game build 548ddc95…, Steam build 18330018, static:
/// docs/findings/story-flags-and-quests-for-the-trail-static.md). Only read, through <see cref="GameDataRead"/>, which
/// is build-checked by its global; nothing is hooked, called or written.</summary>
internal sealed class PlaythroughProbeMemory(GameDataRead data, BgmObjectRead bgm) : IPlaythroughProbeReads
{
    /// <summary>The opt-in file; <c>session.ps1 run -OptIn playthrough-probes</c> adds it.</summary>
    public const string OptInFile = "opt-in-playthrough-probes.txt";

    /// <summary>The reads when <see cref="OptInFile"/> is in <paramref name="modFolder"/>, else null.</summary>
    public static IPlaythroughProbeReads? OptedIn(string modFolder, GameDataRead data, BgmObjectRead bgm)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(bgm);
        return HookOptIn.Decide(
                devOnly: true, OptInFile, devBuild: true, name => File.Exists(Path.Combine(modFolder, name))) ==
            HookInclusion.Included
            ? new PlaythroughProbeMemory(data, bgm)
            : null;
    }

    /// <summary>The BGM object (#1615), through <see cref="BgmObjectRead"/>, build-checked by its own global.</summary>
    public BgmState? Bgm() => bgm.State();

    public byte[]? StoryFlags() =>
        data.Block(PlaythroughProbeLayout.StoryFlagsOffset, PlaythroughProbeLayout.StoryFlagBytes);

    public byte[]? QuestRecords() => data.Block(
        PlaythroughProbeLayout.QuestRecordsOffset,
        PlaythroughProbeLayout.QuestCount * PlaythroughProbeLayout.QuestRecordSize);
}
#endif
