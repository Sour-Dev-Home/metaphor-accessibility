namespace Metaphor.Core.Announcements;

/// <summary>What a line is, which the speech policy (#1326) turns into how it is said: each speak call names one, and
/// <see cref="SpeechKinds.ClassOf"/> is the one table from kind to class. Features never pick the class themselves.
/// The rows of <c>docs/contributors/reference/voicings.md</c> name each call's kind.</summary>
public enum SpeechKind
{
    /// <summary>A focus move: the player's own move in a list, a menu or a screen.</summary>
    Navigation,

    /// <summary>An explicit key the player pressed, such as the repeat, details or help key.</summary>
    Key,

    /// <summary>A dialogue line the player advanced to.</summary>
    Dialogue,

    /// <summary>Something the mod or the game reports on its own, such as the load line or a settings reload.</summary>
    Notice,

    /// <summary>A field callout, such as a door in reach.</summary>
    Callout,

    /// <summary>A help line, tied to the focus it explains.</summary>
    Help,

    /// <summary>The battle's target line.</summary>
    Target,

    /// <summary>A battle event: a move, a hit, a banner, a result.</summary>
    BattleEvent,

    /// <summary>A pop-up the game shows, such as a tutorial or an item got.</summary>
    Popup,

    /// <summary>The short closed list that cuts anything but dialogue: enemy noticed, chase start, ambush, the timed
    /// run's start (#2042).</summary>
    Urgent,

    /// <summary>A low-priority status line the game's state brings (#1485): the area, the date, the mission,
    /// "Autosaving". Made by <see cref="StatusLine"/>: it waits its turn, and never takes a press's cut
    /// (<see cref="StoppableAnnouncer.StopBeforeNextLine"/>).</summary>
    Status,
}

/// <summary>How the speech policy (#1326) says a line.</summary>
public enum SpeechClass
{
    /// <summary>The player's own action: cuts the line being said.</summary>
    Interrupt,

    /// <summary>What the game or world starts: waits its turn, first in first out.</summary>
    Queue,

    /// <summary>Cuts anything but a dialogue line, behind which it goes first.</summary>
    Urgent,
}

/// <summary>The one table from <see cref="SpeechKind"/> to <see cref="SpeechClass"/> (#1326's decisions, 2026-12-03).
/// </summary>
public static class SpeechKinds
{
    /// <summary>The class <paramref name="kind"/> is said in.</summary>
    public static SpeechClass ClassOf(SpeechKind kind) => kind switch
    {
        SpeechKind.Navigation or SpeechKind.Key or SpeechKind.Dialogue => SpeechClass.Interrupt,
        SpeechKind.Notice or SpeechKind.Callout or SpeechKind.Help or SpeechKind.Target or SpeechKind.BattleEvent
            or SpeechKind.Popup or SpeechKind.Status => SpeechClass.Queue,
        SpeechKind.Urgent => SpeechClass.Urgent,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A speech kind without a class."),
    };

    /// <summary>Whether a line of <paramref name="kind"/> skips the repeat filter: the player asked to hear it again
    /// (the repeat and details keys), or it is a dialogue line.</summary>
    public static bool SkipsRepeatFilter(SpeechKind kind) => kind is SpeechKind.Key or SpeechKind.Dialogue;
}
