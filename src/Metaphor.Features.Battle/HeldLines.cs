using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Lines held behind another line (#1092): each sent <see cref="Behind"/> while its owner holds, or while
/// held lines are being said, waits in the order sent, and <see cref="Release"/> says them, then whatever was sent
/// meanwhile, until none is left. Shares its owner's <paramref name="gate"/>: <see cref="Releasing"/>,
/// <see cref="Count"/>, <see cref="Clear"/> and <see cref="MoveTo"/> are called under it; <see cref="Release"/> outside
/// it. <see cref="BattleRewards"/> holds lines behind its results line with it, so its setting turns this off too.
/// </summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleRewards)]
internal sealed class HeldLines(Lock gate)
{
    private readonly Lock gate = gate;
    private readonly List<(IAnnouncer Through, Announcement Line)> queued = [];

    /// <summary>Whether held lines are being said, so lines sent behind meanwhile still wait for them.</summary>
    public bool Releasing { get; set; }

    /// <summary>How many lines wait.</summary>
    public int Count => queued.Count;

    /// <summary>Drops every waiting line.</summary>
    public void Clear() => queued.Clear();

    /// <summary>Moves every waiting line, in order, to the end of <paramref name="due"/>.</summary>
    public void MoveTo(List<(IAnnouncer Through, Announcement Line)> due)
    {
        due.AddRange(queued);
        queued.Clear();
    }

    /// <summary>An announcer that says through <paramref name="next"/>, but holds each line while
    /// <paramref name="holds"/>, asked under the gate, is true or held lines are being said.</summary>
    public IAnnouncer Behind(IAnnouncer next, Func<bool> holds) => new HeldBehind(this, next, holds);

    /// <summary>Says <paramref name="due"/>, then whatever was sent behind meanwhile, until none is left; only then do
    /// lines sent behind go straight through.</summary>
    public void Release(List<(IAnnouncer Through, Announcement Line)> due)
    {
        while (true)
        {
            foreach (var (through, line) in due)
            {
                through.Announce(line);
            }
            lock (gate)
            {
                if (queued.Count == 0)
                {
                    Releasing = false;
                    return;
                }
                due = [.. queued];
                queued.Clear();
            }
        }
    }

    private sealed class HeldBehind(HeldLines held, IAnnouncer next, Func<bool> holds) : IAnnouncer
    {
        public void Announce(Announcement announcement)
        {
            ArgumentNullException.ThrowIfNull(announcement);
            lock (held.gate)
            {
                if (held.Releasing || holds())
                {
                    held.queued.Add((next, announcement));
                    return;
                }
            }
            next.Announce(announcement);
        }
    }
}
