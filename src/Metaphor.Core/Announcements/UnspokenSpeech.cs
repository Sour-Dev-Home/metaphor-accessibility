namespace Metaphor.Core.Announcements;

/// <summary>Notices that the screen reader takes the mod's lines and speaks none of them, such as NVDA in sleep mode in
/// the game window (#2502), so the mod can play a warning sound: a spoken warning wouldn't be heard either.
/// <para>The sign: <see cref="LinesNeeded"/> long lines running, each handed over, left alone and never once heard
/// speaking by the poll that <see cref="SpeechTiming"/> runs. In the session with sleep mode on (2026-12-22, NVDA
/// through Prism) no poll heard speech for the whole stretch and every line "finished" at the first moment it could,
/// <see cref="PacedBackend.Settle"/> after it was handed over. Replayed over the 22
/// other sessions logged since 2026-12-04, this rule never counted two lines running.</para>
/// <para>One poll that hears speech clears the count, so none of these fires it: normal speech, a fast rate, or a line
/// the player silenced in the screen reader, which was speaking until then. A line counts only once
/// <see cref="LateStart"/> has passed with nothing heard, for a voice that starts late, and not when it was stopped, when
/// the next line came or when the player pressed something before then. Nothing is counted until the reader has been
/// heard speaking once, since one with no voice, used for braille only, never is. Speech the player turned off in the
/// reader looks the same as sleep mode, so it warns too.</para>
/// <para>Not thread-safe: <see cref="SpeechTiming"/> calls it under its own lock.</para></summary>
public sealed class UnspokenSpeech
{
    /// <summary>How many long lines running go unheard before the warning.</summary>
    public const int LinesNeeded = 3;

    /// <summary>The fewest characters, over the lines spoken together, that count as long: about 1.5 seconds at
    /// <see cref="SpeakingEstimate.PerCharacter"/>, 30 polls.</summary>
    public const int LongLine = 25;

    /// <summary>The fewest polls that must have found a line not speaking, of the twenty in <see cref="LateStart"/>: a
    /// poll held up by a busy PC proves nothing.</summary>
    public const int PollsNeeded = 10;

    /// <summary>How long after a line was handed over speech may still start.</summary>
    public static readonly TimeSpan LateStart = TimeSpan.FromSeconds(1);

    /// <summary>The least time between two warnings.</summary>
    public static readonly TimeSpan RepeatAfter = TimeSpan.FromMinutes(1);

    private readonly TimeProvider clock;
    private bool everHeard; // The reader has been heard speaking since it took over.
    private int unspoken; // The long lines running that nothing was heard of.
    private int chars; // Of the lines handed over since the backend last fell silent.
    private int polls; // Since the last of them.
    private bool settled = true; // Whether they count is decided: counted, heard, stopped or pressed during.
    private long sentAt;
    private long? warnedAt;

    public UnspokenSpeech(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        this.clock = clock;
    }

    /// <summary>Whether the last line may still turn out unspoken or late, so the poll goes on past its end.</summary>
    public bool Waiting => everHeard && !settled;

    /// <summary>A line of <paramref name="length"/> characters was handed over, <paramref name="behind"/> others not
    /// known to have ended.</summary>
    public void Sent(int length, bool behind)
    {
        if (!behind)
        {
            chars = 0;
            settled = false;
        }
        chars += length;
        polls = 0;
        sentAt = clock.GetTimestamp();
    }

    /// <summary>Speech was stopped, or the player pressed something: the line proves nothing.</summary>
    public void Excused() => settled = true;

    /// <summary>The backend speaking now isn't one the rule is for: another one starts afresh.</summary>
    public void NotForThisBackend()
    {
        everHeard = false;
        unspoken = 0;
        settled = true;
    }

    /// <summary>The poll's answer: speaking, or not. True when the warning is due.</summary>
    public bool Polled(bool speaking)
    {
        if (speaking)
        {
            everHeard = true;
            settled = true;
            unspoken = 0;
            return false;
        }
        polls++;
        if (!Waiting || clock.GetElapsedTime(sentAt) < LateStart)
        {
            return false;
        }
        settled = true;
        if (chars < LongLine || polls < PollsNeeded)
        {
            return false;
        }
        unspoken++;
        if (unspoken < LinesNeeded || (warnedAt is { } last && clock.GetElapsedTime(last) < RepeatAfter))
        {
            return false;
        }
        warnedAt = clock.GetTimestamp();
        unspoken = 0;
        return true;
    }
}
