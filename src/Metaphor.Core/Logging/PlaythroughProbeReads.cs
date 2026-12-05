namespace Metaphor.Core.Logging;

/// <summary>The game-data reads behind the Debug playthrough probes (#1598): the whole story flag table and the quest
/// records, each as one copy of its bytes, or null when unread. Provided only by a Debug build with the probes' opt-in
/// file; the layout is <see cref="PlaythroughProbeLayout"/>'s.</summary>
public interface IPlaythroughProbeReads
{
    /// <summary>The story flag table, <see cref="PlaythroughProbeLayout.StoryFlagBytes"/> bytes, or null.</summary>
    byte[]? StoryFlags();

    /// <summary>The quest records, <see cref="PlaythroughProbeLayout.QuestCount"/> ×
    /// <see cref="PlaythroughProbeLayout.QuestRecordSize"/> bytes, or null.</summary>
    byte[]? QuestRecords();

    /// <summary>The playing BGM's state (#1615), or null when unread.</summary>
    BgmState? Bgm();

    /// <summary>The follower manager's per-follower map (#196, <see cref="FollowerMapWalk"/>), or null when unread.
    /// </summary>
    FollowerMap? Followers() => null;
}

/// <summary>What the BGM object holds (#1615; docs/findings/bgm-cue-and-start-static.md, game build 548ddc95…):
/// <paramref name="Cue"/>, the cue <c>BgmPlay</c> wrote at its <c>+0x84</c>; <paramref name="Playback"/>, its player's
/// <c>+0x10</c>, read as the CRI playback id, new at each start <c>[NEEDS VERIFICATION]</c>; and
/// <paramref name="PlayerCue"/>, the cue <c>CuePlay</c> keeps at the player's <c>+0x28</c>. The playback status itself
/// is only read by calling code in <c>.text1</c>, which the probe doesn't do.</summary>
public readonly record struct BgmState(int Cue, uint Playback, int PlayerCue);

/// <summary>Where the probes' tables sit in the game-data block <c>G</c>, on game build 548ddc95… (Steam build
/// 18330018), static (docs/findings/story-flags-and-quests-for-the-trail-static.md).</summary>
public static class PlaythroughProbeLayout
{
    /// <summary>The story flags: flag <c>n</c> is bit <c>n &amp; 31</c> of the <c>int</c> at <c>+(n &gt;&gt; 5) × 4</c>
    /// (the flag test <c>0x3b0ab0</c>).</summary>
    public const int StoryFlagsOffset = 0x22c5c;

    /// <summary>The flag table's size: up to the counters at <c>G+0x233f4</c>, as the new-game reset lays them out.
    /// </summary>
    public const int StoryFlagBytes = 0x798;

    /// <summary>The quest records (<c>0x3b1340</c>: <c>G+0x247b4 + id × 0x18</c>).</summary>
    public const int QuestRecordsOffset = 0x247b4;

    /// <summary>One quest record: state <c>u16 +0x0</c>, order <c>u16 +0x2</c>, progression <c>u16 +0x4</c>.</summary>
    public const int QuestRecordSize = 0x18;

    /// <summary>The quest records' count, the bound of the quest loops in <c>0x3ca100</c> and <c>0x3cc750</c>.</summary>
    public const int QuestCount = 135;
}
