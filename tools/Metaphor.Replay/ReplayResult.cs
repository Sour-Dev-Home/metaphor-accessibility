using Metaphor.Composition;

namespace Metaphor.Replay;

/// <summary>How a replay runs.</summary>
public sealed record ReplayOptions
{
    /// <summary>The folder the modules read their data files from: a deployed mod's, or none.</summary>
    public string ModFolder { get; init; } = Path.Combine(Path.GetTempPath(), "metaphor-replay-no-mod-folder");

    /// <summary>Opens the game's archive, when the replay has one; without it, a feature that opens it gets a
    /// <see cref="FileNotFoundException"/>, as it would without the file.</summary>
    public Func<Stream>? OpenArchive { get; init; }

    /// <summary>Waits the given milliseconds between entries, for features that time themselves by the clock; none by
    /// default, so the replay runs as fast as it can.</summary>
    public Action<long> Wait { get; init; } = _ => { };

    /// <summary>The feature modules to compose: every one the mod has, unless a test adds its own.</summary>
    public Func<IReadOnlyList<Core.Features.IFeatureModule>> Modules { get; init; } = FeatureModules.Create;

    /// <summary>The commit the replaying mod was built from: this build's. A recording whose <c>mod</c> header names
    /// another may lack reads this build added, which are then taken as unread (#2309); one made by this build, or with
    /// no header, is held to every read.</summary>
    public string Build { get; init; } = Core.SourceRevision.Of(typeof(Replayer).Assembly).CommitSha;
}

/// <summary>What a replay did: what the mod said, what the recording says it said, and where it stopped.</summary>
/// <param name="Said">Each line the replayed mod said, as a recording keeps it.</param>
/// <param name="Recorded">Each line the recording says was said.</param>
/// <param name="StoppedOn">The entry the replay could not go past, or null when it ran to the end. A read the
/// recording lacks doesn't stop it; it is in <paramref name="Unmatched"/> (#1983).</param>
/// <param name="StoppedAt">The index of the entry it stopped at, or the entry count.</param>
/// <param name="SaidAfter">For each line in <paramref name="Said"/>, the index of the entry it was said on, for the
/// screen-against-speech diff of a replay (#1916); null when not known.</param>
/// <param name="Unmatched">Each read the recording has no value for, with where it was first asked and how many
/// times (#1983); a replay with any is not proven.</param>
/// <param name="RecordedAt">For each line in <paramref name="Recorded"/>, the index of its entry; null when not
/// known.</param>
/// <param name="StartsMidRun">Whether the mod had run for a while before the recording's first event, so the features
/// had said and seen things the replay can't know (#1991).</param>
/// <param name="SaidInterrupting">For each line in <paramref name="Said"/>, whether it interrupted; null when not
/// known.</param>
/// <param name="RecordedInterrupting">The same for <paramref name="Recorded"/>.</param>
/// <param name="Faults">Each exception thrown while the entries were handled that isn't about a missing read, with how
/// often: the mod's events keep a feature's fault from the others, so nothing else shows it (#1991).</param>
/// <param name="Filled">Each member added to a recorded type since the recording was made (#2100), and each nullable read
/// added since (#2309), given to the mod as its type's value for unread; a replay with any is not proven.</param>
public sealed record ReplayResult(
    IReadOnlyList<string> Said, IReadOnlyList<string> Recorded, string? StoppedOn, int StoppedAt,
    IReadOnlyList<int>? SaidAfter = null, IReadOnlyList<UnmatchedRead>? Unmatched = null,
    IReadOnlyList<int>? RecordedAt = null, bool StartsMidRun = false,
    IReadOnlyList<bool>? SaidInterrupting = null, IReadOnlyList<bool>? RecordedInterrupting = null,
    IReadOnlyList<UnmatchedRead>? Faults = null, IReadOnlyList<FilledMember>? Filled = null)
{
    /// <summary>How many times a read had no value in the recording, repeats included.</summary>
    public int UnmatchedCount => Unmatched?.Sum(read => read.Count) ?? 0;

    /// <summary>The replay's lines, each marked when it interrupted, for a comparison.</summary>
    public IReadOnlyList<string> SaidMarked => Marked(Said, SaidInterrupting);

    /// <summary>The live run's lines, marked as <see cref="SaidMarked"/>.</summary>
    public IReadOnlyList<string> RecordedMarked => Marked(Recorded, RecordedInterrupting);

    private static IReadOnlyList<string> Marked(IReadOnlyList<string> lines, IReadOnlyList<bool>? interrupting) =>
        interrupting is null ? lines : [.. lines.Select((line, at) => interrupting[at] ? line + " [interrupting]" : line)];
}

/// <summary>A member the recording lacks, taken as unread (#2100).</summary>
/// <param name="Member">The member and the read that has it, such as <c>FieldUnit.Door in Field.Read</c>.</param>
/// <param name="FirstAt">The index of the entry whose handling met it first.</param>
public sealed record FilledMember(string Member, int FirstAt);

/// <summary>A read the replayed mod made that the recording has no value for (#1983): the replay can't know what the
/// game gave the mod there, so what the mod did next is unproven. It threw to the feature and the replay went on.</summary>
/// <param name="Read">The read and its arguments, as the recording names them.</param>
/// <param name="FirstAt">The index of the entry whose handling asked first.</param>
/// <param name="Count">How many times it was asked.</param>
public sealed record UnmatchedRead(string Read, int FirstAt, int Count);
