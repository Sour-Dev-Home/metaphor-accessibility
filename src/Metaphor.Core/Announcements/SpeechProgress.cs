namespace Metaphor.Core.Announcements;

/// <summary>What the speech layer can tell about speech already queued (#1109): whether the backend is still speaking,
/// and how many times speech was cut since start. Prism offers only a polling query, gated per backend, and no finished
/// event (<c>docs/raw-sources/prism-is-speaking-2026-11-29.md</c>), so a caller polls. Safe to call from any
/// thread.</summary>
public interface ISpeechProgress
{
    /// <summary>True while the backend is speaking, false when it isn't, null when it can't tell (JAWS, NVDA without
    /// <c>NvdaController3</c>, no backend, or the query failed).</summary>
    bool? IsSpeaking();

    /// <summary>Counts every cut: a line said interrupting, a stop, and a change of backend. A line queued before a
    /// cut and not finished by it was cut off.</summary>
    long Cuts { get; }
}

/// <summary>The speech progress of a speech layer that can't tell anything, such as the silent announcer.</summary>
public sealed class SpeechProgress : ISpeechProgress
{
    /// <summary>The one instance.</summary>
    public static readonly ISpeechProgress CantTell = new SpeechProgress();

    private SpeechProgress()
    {
    }

    public long Cuts => 0;

    public bool? IsSpeaking() => null;
}
