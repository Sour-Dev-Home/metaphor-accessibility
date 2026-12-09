namespace Metaphor.Core.Recording;

/// <summary>What one entry of a recording is (#1872, ADR 0035).</summary>
public enum RecordKind
{
    /// <summary>A fact about the run: the mod's build, the game's, whether testing features are on.</summary>
    Header,

    /// <summary>The settings file's text as loaded or reloaded.</summary>
    Settings,

    /// <summary>A message file the game compiled, kept for the whole recording because the stores need it.</summary>
    File,

    /// <summary>A value the mod read from the game, by read name and arguments; written only when it changed.</summary>
    Read,

    /// <summary>A hook event the composition heard.</summary>
    Event,

    /// <summary>A read of the pad or keys handed to the controls, and what they handed on.</summary>
    Input,

    /// <summary>What reached the speech backend.</summary>
    Spoken,

    /// <summary>A sound cue the mod played.</summary>
    Cue,

    /// <summary>A value that couldn't be written down; a replay stops on it.</summary>
    Unrecordable,
}

/// <summary>One entry of a recording: when, what kind, a name, and its arguments and value as JSON text.</summary>
/// <param name="Milliseconds">Milliseconds since the mod started.</param>
/// <param name="Kind">What the entry is.</param>
/// <param name="Name">The read, event, input or output's name, such as <c>BattleUnits.Hp</c>.</param>
/// <param name="Args">The arguments as a JSON array, or null for none.</param>
/// <param name="Value">The value or payload as JSON, or null for none.</param>
public readonly record struct RecordEntry(long Milliseconds, RecordKind Kind, string Name, string? Args, string? Value)
{
    /// <summary>The entry's key among those of its kind: its name and arguments. A later entry of the same key
    /// replaces an earlier one in a recording's kept state.</summary>
    public string Key => Args is null ? Name : Name + Args;

    /// <summary>Roughly how many characters the entry holds, for the buffer's cap.</summary>
    public long Size => 32 + Name.Length + (Args?.Length ?? 0) + (Value?.Length ?? 0);
}

/// <summary>Where the recording seams (#1872) write: a rolling buffer in dev mode, nothing otherwise. Every call is
/// cheap and never throws into the game.</summary>
public interface IRecorder
{
    /// <summary>Whether anything is kept; false means the seams aren't put in at all.</summary>
    bool IsOn { get; }

    /// <summary>Adds an entry timed now. A <see cref="RecordKind.Read"/> whose value equals its key's last one is
    /// dropped.</summary>
    void Add(RecordKind kind, string name, string? args, string? value);

    /// <summary>The entries kept: the state at the start of the window (header, settings, files and each read's last
    /// value), then the window in order.</summary>
    IReadOnlyList<RecordEntry> Snapshot();
}

/// <summary>The recorder with dev mode off: it keeps nothing.</summary>
public sealed class NoRecorder : IRecorder
{
    private NoRecorder()
    {
    }

    /// <summary>The one instance.</summary>
    public static NoRecorder Instance { get; } = new();

    /// <inheritdoc/>
    public bool IsOn => false;

    /// <inheritdoc/>
    public void Add(RecordKind kind, string name, string? args, string? value)
    {
    }

    /// <inheritdoc/>
    public IReadOnlyList<RecordEntry> Snapshot() => [];
}
