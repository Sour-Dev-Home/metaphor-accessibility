using System.Globalization;

namespace Metaphor.Core.Cues;

/// <summary>Writes each one-shot sound cue the player plays to the report log (#1671), and lists the last few at each F8
/// mark, so a mark shows what was just heard. A line holds the cue's name, the sound set, the side, the volume and the
/// sample file, never game text. The continuous tones (<see cref="ICuePlayer.Hold"/>) aren't logged here: the sonar
/// already appears at marks. Made only when the report log is on, so a player without one pays nothing.</summary>
public sealed class CueTrail
{
    /// <summary>How far back a mark looks, in milliseconds.</summary>
    public const long RecentMilliseconds = 5000;

    /// <summary>The most cues a mark lists.</summary>
    public const int MostRecent = 5;

    private const double CentreWidth = 0.05;

    private readonly ReportLog report;
    private readonly Func<long> milliseconds;
    private readonly Func<int> soundSet;
    private readonly Lock gate = new();
    private readonly Queue<(long At, string Name)> recent = new();

    /// <summary>A trail writing to <paramref name="report"/>, timed by <paramref name="milliseconds"/>, naming the sound
    /// set <paramref name="soundSet"/> gives (1 to 3).</summary>
    public CueTrail(ReportLog report, Func<long> milliseconds, Func<int> soundSet)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(soundSet);
        this.report = report;
        this.milliseconds = milliseconds;
        this.soundSet = soundSet;
        report.Marked += OnMark;
    }

    /// <summary>Notes that <paramref name="cue"/> played at <paramref name="pan"/> and <paramref name="volume"/>, as
    /// <paramref name="sample"/> when it has one.</summary>
    public void Played(Cue cue, double pan, int volume, CueSample? sample)
    {
        var now = milliseconds();
        var name = cue.ToString();
        lock (gate)
        {
            recent.Enqueue((now, name));
            while (recent.Count > MostRecent * 2)
            {
                recent.Dequeue();
            }
        }

        var side = pan < -CentreWidth ? "left" : pan > CentreWidth ? "right" : "centre";
        var set = (char)('A' + Math.Clamp(soundSet(), 1, 3) - 1);
        var file = sample is null ? "none" : sample.Name;
        report.Note(string.Create(
            CultureInfo.InvariantCulture,
            $"cue name={name} soundSet={set} side={side} pan={pan:0.##} volume={volume} file={file}"));
    }

    private void OnMark(int number)
    {
        var now = milliseconds();
        string[] last;
        lock (gate)
        {
            last = [.. recent.Where(c => now - c.At <= RecentMilliseconds).TakeLast(MostRecent)
                .Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Name}@-{(now - c.At) / 1000.0:0.0}s"))];
        }

        report.Note($"mark cues number={number} last5s={(last.Length == 0 ? "none" : string.Join(",", last))}");
    }
}
