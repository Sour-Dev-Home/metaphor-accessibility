#if DEBUG
using Metaphor.Core;
using Metaphor.Core.Logging;

namespace Metaphor.Hooks;

/// <summary>The playthrough probes' reads (#1598), Debug builds with <see cref="OptInFile"/> in the mod's folder only:
/// copies of the story flag table and the quest records from the game-data block <c>G</c>, at
/// <see cref="PlaythroughProbeLayout"/>'s offsets (game build 548ddc95…, Steam build 18330018, static:
/// docs/findings/story-flags-and-quests-for-the-trail-static.md). Only read, through <see cref="GameDataRead"/>, which
/// is build-checked by its global; nothing is hooked, called or written. The follower map (#196) is walked under the
/// field follower layout global, build-checked by its own signature, with <see cref="FollowerMapWalk"/>.</summary>
internal sealed class PlaythroughProbeMemory(GameDataRead data, BgmObjectRead bgm, FieldGlobal followers)
    : IPlaythroughProbeReads
{
    /// <summary>The opt-in file; <c>session.ps1 run -OptIn playthrough-probes</c> adds it.</summary>
    public const string OptInFile = "opt-in-playthrough-probes.txt";

    /// <summary>The reads in <paramref name="devMode"/> when <see cref="OptInFile"/> is in <paramref name="modFolder"/>,
    /// else null.</summary>
    public static IPlaythroughProbeReads? OptedIn(
        string modFolder, DevMode devMode, GameDataRead data, BgmObjectRead bgm, FieldGlobal followers)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(bgm);
        ArgumentNullException.ThrowIfNull(followers);
        return HookOptIn.Decide(
                devOnly: true, OptInFile, devMode, name => File.Exists(Path.Combine(modFolder, name))) ==
            HookInclusion.Included
            ? new PlaythroughProbeMemory(data, bgm, followers)
            : null;
    }

    /// <summary>The BGM object (#1615), through <see cref="BgmObjectRead"/>, build-checked by its own global.</summary>
    public BgmState? Bgm() => bgm.State();

    public byte[]? StoryFlags() =>
        data.Block(PlaythroughProbeLayout.StoryFlagsOffset, PlaythroughProbeLayout.StoryFlagBytes);

    public byte[]? QuestRecords() => data.Block(
        PlaythroughProbeLayout.QuestRecordsOffset,
        PlaythroughProbeLayout.QuestCount * PlaythroughProbeLayout.QuestRecordSize);

    /// <summary>The follower map (#196): heap nodes nobody vouches for, so every read past the manager is made only
    /// from committed, unguarded pages.</summary>
    public FollowerMap? Followers() => followers.Object() is { } manager
        ? FollowerMapWalk.Read(
            manager,
            at => Bytes(at, sizeof(long)) is { } p ? BitConverter.ToInt64(p) : null,
            at => Bytes(at, sizeof(int)) is { } i ? BitConverter.ToInt32(i) : null,
            Bytes)
        : null;

    private static byte[]? Bytes(long at, int length)
    {
        var buffer = new byte[length];
        return ModuleMemoryReader.ReadBytesAvoidingGuardPages((nint)at, buffer) ? buffer : null;
    }
}
#endif
