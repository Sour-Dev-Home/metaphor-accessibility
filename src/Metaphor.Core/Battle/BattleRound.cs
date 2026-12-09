namespace Metaphor.Core.Battle;

/// <summary>What the battle package says about the battle's course on one frame (#257, #262), on build 548ddc95…
/// (docs/findings/battle-auto-battle-and-retry-state-static.md): its flag word, its count of player turns, and whether
/// Auto Battle is on. A field is null when its read failed.</summary>
/// <param name="Flags">The package's flag word at <c>+0x250</c>; <see cref="RetryBit"/> sends it into its Rewind phase.
/// </param>
/// <param name="PlayerTurns">The player turns the battle has begun, at <c>+0x2d8</c>.</param>
/// <param name="AutoBattle">Whether Auto Battle is on: the byte at <c>+0x10</c> of the package's <c>btl::Gui</c>
/// (<c>+0x358</c>); null with no Gui.</param>
public readonly record struct BattleRound(int? Flags, int? PlayerTurns, bool? AutoBattle)
{
    /// <summary>The package's flag word.</summary>
    public const int FlagsAt = 0x250;

    /// <summary>The flag that sends the battle into its <c>btl::phase::Rewind</c>, tested by
    /// <c>btl::phase::Fight::vf2</c>: set by a wiped party's retry, and by <c>0x1d66a0</c>. That the Retry key's Yes
    /// sets it is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int RetryBit = 0x80;

    /// <summary>The package's player-turn count, one added as each player turn begins (<c>btl::phase::Beginning</c>);
    /// <c>btl::action::Participate::vf20</c> adds one too, for a reason <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int PlayerTurnsAt = 0x2d8;

    /// <summary>The package's pointer to its <c>btl::Gui</c>.</summary>
    public const int GuiAt = 0x358;

    /// <summary>The Gui's Auto Battle byte: set to 1 by its start, cleared a frame after its stop.</summary>
    public const int AutoBattleAt = 0x10;

    /// <summary>Whether the package asks for a retry; null when the flags were unread.</summary>
    public bool? Retrying => Flags is { } flags ? (flags & RetryBit) != 0 : null;

    /// <summary>Reads one frame's round from <paramref name="package"/>.</summary>
    public static BattleRound Read(long package, Func<long, long?> readAddress, Func<long, int?> readNumber)
    {
        ArgumentNullException.ThrowIfNull(readAddress);
        ArgumentNullException.ThrowIfNull(readNumber);
        bool? auto = readAddress(package + GuiAt) is { } gui and not 0 && readNumber(gui + AutoBattleAt) is { } word
            ? (word & 0xff) != 0
            : null;
        return new BattleRound(readNumber(package + FlagsAt), readNumber(package + PlayerTurnsAt), auto);
    }
}

/// <summary>A feature that hears the battle package's round when it changes (#257, #262).</summary>
public interface IBattleRoundObserver
{
    /// <summary>Whether it wants rounds now: when none does, the package's frames read nothing for them.</summary>
    bool Wanted => true;

    /// <summary>The round of <paramref name="package"/>, told on its first frame and whenever it differs from the one
    /// before.</summary>
    void Round(long package, BattleRound round);
}

/// <summary>Reads the round on each of the battle package's frames and tells <paramref name="observer"/> when it or the
/// package changed (#257, #262): three reads a frame, four with a Gui. Called on the game's battle thread; not for
/// several threads at once.</summary>
public sealed class BattleRoundWatch(
    IBattleRoundObserver observer, Func<long, long?> readAddress, Func<long, int?> readNumber)
{
    private readonly IBattleRoundObserver observer = observer ?? throw new ArgumentNullException(nameof(observer));
    private long package;
    private BattleRound? last;

    /// <summary>One update of <paramref name="framePackage"/>.</summary>
    public void Frame(long framePackage)
    {
        if (!observer.Wanted)
        {
            // Read nothing, and tell the next wanted frame as a first one.
            package = 0;
            last = null;
            return;
        }
        var round = BattleRound.Read(framePackage, readAddress, readNumber);
        if (framePackage == package && last == round)
        {
            return;
        }
        package = framePackage;
        last = round;
        observer.Round(framePackage, round);
    }
}
