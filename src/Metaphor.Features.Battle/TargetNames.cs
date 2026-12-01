using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says the battle target by name (#253): each time the game fetches an enemy's name from the enemy names file
/// with flags 8 in a battle, that name, cutting off the line before. A skill that covers several enemies fetches each
/// one's name in one burst; the names after the first are said after it, not over it, and a name twice in a burst once.
/// Safe to call from several threads.</summary>
/// <remarks>The maintainer's message logs on build 548ddc95 (Steam 18330018), sessions 2026-12-01b and 2026-12-01c
/// (docs/findings/battle-target-name-fetch-logged.md): each logged fetch on a target move was the enemy the press led to,
/// in the move's own millisecond (14 of 27 moves logged; the log drops repeats within 2 s), and the battle also fetched an
/// enemy name when the command menu came back; that this is the current target is <c>[NEEDS VERIFICATION]</c>. The
/// target's HP and its place in the line ("2 of 3") aren't said: the name doesn't tell two enemies of one name apart.
/// Ally targets, and whether anything else in a battle fetches enemy names with flags 8, are
/// <c>[NEEDS VERIFICATION]</c> by ear, so this is a testing setting.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleTargetSpeech)]
public sealed class TargetNames : ISerialResolveObserver
{
    /// <summary>The flags the battle fetches the target's name with.</summary>
    public const int NameFlags = 8;

    /// <summary>How long after a name another counts as the same burst: one skill's targets came in one millisecond.
    /// </summary>
    public const long BurstMilliseconds = 50;

    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly IBattleScene scene;
    private readonly IAnnouncer announcer;
    private readonly Func<long> millisecondsNow;
    private readonly Lock gate = new();
    private readonly HashSet<int> burst = [];
    private long burstAt = long.MinValue / 2;

    /// <summary>Names from <paramref name="serials"/> said through <paramref name="announcer"/> while
    /// <paramref name="scene"/> is a battle, timed by <paramref name="millisecondsNow"/>.</summary>
    public TargetNames(
        MessageSerials serials, TextCleaner cleaner, IBattleScene scene, IAnnouncer announcer, Func<long> millisecondsNow)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        this.serials = serials;
        this.cleaner = cleaner;
        this.scene = scene;
        this.announcer = announcer;
        this.millisecondsNow = millisecondsNow;
    }

    /// <summary>Whether a target is said: the target speech setting; on when unset.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>Wants fetches only while on, so the hook reads nothing for it otherwise.</summary>
    public bool Listening => On();

    /// <summary>Says an enemy name fetched with <see cref="NameFlags"/> in a battle.</summary>
    public void Observe(SerialResolved resolve)
    {
        // The cheap checks first: the game fetches messages from about 250 places, and the scene read is a memory read.
        if (resolve.Flags != NameFlags || !serials.InFile(resolve.Serial, MessageSerials.EnemyNames) || !On() ||
            !scene.InBattle())
        {
            return;
        }
        var now = millisecondsNow();
        bool interrupt;
        lock (gate)
        {
            interrupt = now - burstAt > BurstMilliseconds;
            if (interrupt)
            {
                burst.Clear();
            }
            burstAt = now;
            if (!burst.Add(resolve.Serial))
            {
                return;
            }
        }
        if (serials.TextOf(resolve.Serial, cleaner) is { Length: > 0 } name)
        {
            announcer.Announce(new Announcement(name, Interrupt: interrupt));
        }
    }
}
