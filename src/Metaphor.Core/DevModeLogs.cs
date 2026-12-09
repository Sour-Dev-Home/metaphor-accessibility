using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Core;

/// <summary>What dev mode (ADR 0034) opens at the start of a run: the message log and the transcript, which hold game
/// text and what the player hears, the testing switch (#783) and the update check's outcome line (ADR 0018). With dev
/// mode off each is closed and no file is touched, so a player's run keeps no game text on disk. The report log is not
/// one of them: it runs in both modes, through its scrubber.</summary>
public static class DevModeLogs
{
    /// <summary>#55's message log in <paramref name="folder"/>, fresh each run and readable while the game writes it,
    /// each line timed by <paramref name="millisecondsSinceStart"/>. Null with dev mode off, when no file is opened, or
    /// when it can't be opened. The capture probes and the field trail are made only with it, so they are off without
    /// it.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev log must never stop the mod.")]
    [SuppressMessage("Reliability", "CA2000", Justification = "Lives as long as the game process.")]
    public static MessageLog? OpenMessageLog(DevMode devMode, string folder, Func<long> millisecondsSinceStart)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        if (!devMode.IsOn)
        {
            return null;
        }
        try
        {
            var stream = new FileStream(
                Path.Combine(folder, MessageLog.FileName), FileMode.Create, FileAccess.Write, FileShare.Read);
            return new MessageLog(new StreamWriter(stream), millisecondsSinceStart);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The transcript (ADR 0004) in <paramref name="folder"/>, wrapping <paramref name="speech"/>; null with
    /// dev mode off, when no file is touched.</summary>
    public static TranscriptAnnouncer? Transcript(
        DevMode devMode, IAnnouncer speech, string folder, Func<long> millisecondsSinceStart)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        return devMode.IsOn ? new TranscriptAnnouncer(speech, folder, millisecondsSinceStart) : null;
    }

    /// <summary>Whether a by-ear session turns every testing feature on (#783): dev mode, and
    /// <see cref="ModSettings.TestingFile"/> in the mod's folder, which <paramref name="exists"/> is asked about only
    /// in dev mode.</summary>
    public static bool TestingOn(DevMode devMode, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        ArgumentNullException.ThrowIfNull(exists);
        return devMode.IsOn && exists(ModSettings.TestingFile);
    }

    /// <summary>Where the update check's outcome line goes: <paramref name="log"/> in dev mode, nowhere otherwise.
    /// </summary>
    public static Action<string> UpdateOutcome(DevMode devMode, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        return devMode.IsOn ? log : _ => { };
    }
}
