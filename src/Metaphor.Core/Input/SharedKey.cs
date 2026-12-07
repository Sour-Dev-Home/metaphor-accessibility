using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>A mod key that shares its keyboard key with the game by hold or tap (#1739, the maintainer's decisions of
/// 2026-12-06). How it shares is decided from the key bound now, at each press (<paramref name="share"/>, from the
/// game's keys where it works, <see cref="GameKeyUses.Share"/>), so a rebinding acts at once:
/// <list type="bullet">
/// <item><see cref="KeyShare.Free"/>: the press calls <paramref name="pressed"/> at once and the game never sees it, as
/// <see cref="ScopedKey"/> does.</item>
/// <item><see cref="KeyShare.HoldOrTap"/>: the key is kept from the game while held. Held for the hold time
/// (<see cref="HoldTime"/>, <see cref="HoldLimit"/>) it calls <paramref name="pressed"/> and the game never sees it;
/// let go sooner, in scope still, it reaches the game as a tap: sent (<see cref="IKeySender"/>) from the read it is let
/// go on for at least <see cref="TapReads"/> reads and <see cref="TapMilliseconds"/>, at most
/// <see cref="TapWithinMilliseconds"/>.</item>
/// <item><see cref="KeyShare.NeverShared"/>: the game holds or repeats the key, so it reaches the game and the mod
/// key does nothing; F2 refuses such a binding.</item>
/// </list>
/// A press is the key alone, the battle keys' match (#631, <see cref="BindingMatch.Alone"/>); once pressed, the key is
/// followed by its code until let go, so another key pressed with it (rollover) never hands it to the game. Whether it
/// is in scope is asked at the press, at the hold and at the release, so neither the mod's action nor a tap reaches a
/// screen it wasn't pressed on. Safe to call from any of the game's threads; <paramref name="pressed"/> runs outside
/// its lock, the other delegates inside it, so they must not call back into it.</summary>
/// <remarks>The tap's length copies a real key press: on name entry the keyboard is read about 8 times a frame, a real
/// Enter stayed in the read for 22 to 29 reads (93 to 124 ms), and an Enter injected on one read only was ignored
/// (docs/findings/name-entry-enter-held-over-reads.md, game build 548ddc95…). That a battle takes a tap that long is
/// <c>[NEEDS VERIFICATION]</c> by ear (#1739).</remarks>
public sealed class SharedKey(Func<int> key, Func<bool> inScope, Func<int, KeyShare> share, Action pressed)
    : IInputControls, IKeySender
{
    /// <summary>The fewest reads a tap is sent on: the shortest real press in the finding above.</summary>
    public const int TapReads = 22;

    /// <summary>The shortest a tap is sent for, in milliseconds: about the shortest real press, 93 ms.</summary>
    public const long TapMilliseconds = 100;

    /// <summary>The longest a tap is sent for, however few reads came, as <see cref="NameEntryEnter"/> holds its Enter.
    /// </summary>
    public const long TapWithinMilliseconds = 500;

    /// <summary>The hold time, in F2 and the settings file's <c>limits.sharedKeys.holdTime</c>: 200 ms, 100 to 1000 in
    /// steps of 50.</summary>
    public static SliderLimit HoldLimit { get; } = new("sharedKeys", "holdTime", 200, 100, 1000, 50)
    {
        Spoken = "Shared key hold time",
        Description = "How long, in milliseconds, a mod key that shares its key with the game where you are is held " +
            "before it does the mod's action; let go sooner, the game gets it as a tap. In a battle the party member " +
            "keys (`battlePartyKeys`) share 1 to 3 with the game's Retry, Status and Auto-Battle. Raise it if a quick " +
            "press does the mod's action.",
        Order = 72,
    };

    private readonly Lock gate = new();
    private readonly KeyPress press = new(BindingMatch.Alone);
    private Phase phase;
    private int code;
    private long downAt;
    private int tap;
    private long tapFrom;
    private int tapReads;

    private enum Phase
    {
        Idle,
        Deciding,
        Taken,
        Passed,
    }

    /// <summary>The hold time now, in milliseconds, read on each keyboard read.</summary>
    public Func<int> HoldTime { get; init; } = () => HoldLimit.Default;

    /// <summary>The clock, in milliseconds.</summary>
    public Func<long> Milliseconds { get; init; } = () => Environment.TickCount64;

    /// <summary>Pad reads pass unchanged: the pad's sharing is the held buttons' (<see cref="ShoulderTaps"/>).</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        bool fire;
        IReadOnlyList<int> handed;
        lock (gate)
        {
            (fire, handed) = Read(keys);
        }
        if (fire)
        {
            pressed();
        }
        return handed;
    }

    public IReadOnlyList<int> Sent(IReadOnlyList<int> held)
    {
        lock (gate)
        {
            if (tap == 0)
            {
                return [];
            }
            var lasted = Milliseconds() - tapFrom;
            if ((tapReads >= TapReads && lasted >= TapMilliseconds) || lasted >= TapWithinMilliseconds)
            {
                tap = 0;
                return [];
            }
            tapReads++;
            return [tap];
        }
    }

    // One keyboard read: whether it fires the mod's action, and the keys handed on. A press starts with the key alone;
    // from then on the key pressed is followed by its own code, so another key joining it (rollover) neither lets it
    // reach the game nor, once let go, counts as a new press.
    private (bool Fire, IReadOnlyList<int> Handed) Read(IReadOnlyList<int> keys)
    {
        var now = Milliseconds();
        if (phase != Phase.Idle)
        {
            if (keys.Contains(code))
            {
                if (phase == Phase.Passed)
                {
                    return (false, keys);
                }
                var fire = false;
                if (phase == Phase.Deciding && now - downAt >= HoldTime())
                {
                    // Out of scope by now (the battle ended), the hold says nothing; the key stays kept till let go.
                    phase = Phase.Taken;
                    fire = inScope();
                }
                return (fire, [.. keys.Where(each => each != code)]);
            }
            if (phase == Phase.Deciding && inScope())
            {
                tap = code;
                tapFrom = now;
                tapReads = 0;
            }
            phase = Phase.Idle;
        }
        var bound = key();
        if (!press.Holds(keys, bound))
        {
            return (false, keys);
        }
        // A new press ends a tap still being sent.
        tap = 0;
        code = bound;
        downAt = now;
        phase = !inScope() ? Phase.Passed : share(bound) switch
        {
            KeyShare.Free => Phase.Taken,
            KeyShare.HoldOrTap => Phase.Deciding,
            _ => Phase.Passed,
        };
        return phase switch
        {
            Phase.Taken => (true, []),
            Phase.Deciding => (false, []),
            _ => (false, keys),
        };
    }
}
