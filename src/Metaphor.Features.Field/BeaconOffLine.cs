using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Features.Field;

/// <summary>What the <see cref="Beacon"/> says when guidance ends by itself (#1581), and when: <see cref="Beacon.OffText"/>,
/// with <paramref name="nextStep"/>'s hint the first time only. A line owed after a scene is due once
/// <paramref name="settleMilliseconds"/> have passed since it was owed and <paramref name="roam"/> is open, so a scene
/// file compiled just before free roam ends is not talked over. Safe from any thread; <see cref="Due"/> is called from
/// the beacon's tick only, as the gate it shares is.</summary>
internal sealed class BeaconOffLine(
    FreeRoamGate roam, Func<long> milliseconds, long settleMilliseconds, Func<string?> nextStep)
{
    private readonly Lock gate = new();
    private volatile bool owed;
    private long owedSince;
    private bool hinted;

    /// <summary>Owes the line from now.</summary>
    public void Owe()
    {
        lock (gate)
        {
            owedSince = milliseconds();
            owed = true;
        }
    }

    /// <summary>Drops a line still owed, as a new start does.</summary>
    public void Forget() => owed = false;

    /// <summary>The line, with the next-step hint the first time.</summary>
    public string Line()
    {
        lock (gate)
        {
            if (!hinted && nextStep() is { Length: > 0 } hint)
            {
                hinted = true;
                return $"{Beacon.OffText}. {hint}";
            }
            return Beacon.OffText;
        }
    }

    /// <summary>The owed line when it is due, once; else null. A read that throws drops it, so nothing reaches the
    /// game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it drops the line.")]
    public string? Due()
    {
        if (!owed)
        {
            return null;
        }
        try
        {
            lock (gate)
            {
                if (!owed || milliseconds() - owedSince < settleMilliseconds || !roam.Open())
                {
                    return null;
                }
                owed = false;
            }
            return Line();
        }
        catch (Exception)
        {
            owed = false;
            return null;
        }
    }
}
