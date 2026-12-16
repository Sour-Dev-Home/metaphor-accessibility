using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core;

/// <summary>One map request the dev-mode map jump asks for (#2055, ADR 0036): the map and the arrival position in it, and
/// what to do once the field frame has made the call (<paramref name="Called"/>, with the id the game gave) or hasn't
/// (<paramref name="Dropped"/>, with the reason). At most one of the two is called, once.</summary>
public sealed record MapJumpRequest(int Map, int Position, Action<int> Called, Action<string> Dropped)
{
    /// <summary>The size of the request the game's function <c>0x522510</c> copies.</summary>
    public const int Size = 0x38;

    /// <summary>Writes the request as the game's own quest menu fills it in (<c>0x5229b0</c>): the map at <c>+0x0</c>,
    /// 0 at <c>+0x4</c>, the position at <c>+0x8</c>, 0.0 at <c>+0xc</c>, -1 from <c>+0x10</c> to <c>+0x2b</c>, no flags
    /// at <c>+0x2c</c> and -1 from <c>+0x30</c> (docs/findings/script-function-calls-for-a-dev-jump-static.md, game build
    /// 548ddc95…, Steam 18330018). That this shape works for other maps is [NEEDS VERIFICATION].</summary>
    public void Fill(Span<byte> request)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(request.Length, Size);
        request.Fill(0xff);
        BinaryPrimitives.WriteInt32LittleEndian(request, Map);
        BinaryPrimitives.WriteInt32LittleEndian(request[0x4..], 0);
        BinaryPrimitives.WriteInt32LittleEndian(request[0x8..], Position);
        BinaryPrimitives.WriteInt32LittleEndian(request[0xc..], 0);
        BinaryPrimitives.WriteInt32LittleEndian(request[0x2c..], 0);
    }
}

/// <summary>What the field frame hook takes from <see cref="MapJumps"/>: a port the recording decorates (ADR 0035).
/// </summary>
public interface IMapJumps
{
    /// <inheritdoc cref="MapJumps.Wanted"/>
    bool Wanted { get; }

    /// <inheritdoc cref="MapJumps.Take"/>
    MapJumpRequest? Take();
}

/// <summary>The dev-mode map jump's one waiting request (#2055, ADR 0036), handed from the confirming press to the
/// field's frame, which makes the one call on the game's own thread. It takes a request only in dev mode, with the jump's
/// setting on and none waiting; the frame gets each request once, and only if the jump is still allowed then.</summary>
public sealed class MapJumps : IMapJumps
{
    /// <summary>The signature of the game's map request, the one call ADR 0036 allows.</summary>
    public const string Signature = "FldMapRequestFile";

    private readonly Lock gate = new();
    private readonly DevMode devMode;
    private readonly Func<bool> on;
    private readonly Func<string?> refusal;
    private MapJumpRequest? waiting;

    /// <param name="devMode">Dev mode (ADR 0034); off, nothing is ever taken or handed over.</param>
    /// <param name="on">Whether the jump's own setting is on.</param>
    /// <param name="refusal">Why a jump can't be made now, or null when it can; asked again on the game's frame.</param>
    public MapJumps(DevMode devMode, Func<bool> on, Func<string?> refusal)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(refusal);
        this.devMode = devMode;
        this.on = on;
        this.refusal = refusal;
    }

    /// <summary>The signatures the field frame hook calls: <paramref name="always"/>, and the map request only when
    /// <paramref name="jumps"/> is <see cref="Wanted"/> as the hook goes in, so no other run looks for it.</summary>
    public static IReadOnlyList<string> CallsWith(string always, IMapJumps? jumps) =>
        jumps is { Wanted: true } ? [always, Signature] : [always];

    /// <summary>Whether a jump may be asked for at all: dev mode and the jump's own setting.</summary>
    public bool Wanted => devMode.IsOn && on();

    /// <summary>Asks for <paramref name="request"/>; false, and nothing asked, without dev mode, with the setting off or
    /// while another waits.</summary>
    public bool Request(MapJumpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Wanted)
        {
            return false;
        }
        lock (gate)
        {
            if (waiting is not null)
            {
                return false;
            }
            waiting = request;
            return true;
        }
    }

    /// <summary>Takes back a request the frame hasn't taken; false when none waits.</summary>
    public bool Withdraw()
    {
        lock (gate)
        {
            var had = waiting is not null;
            waiting = null;
            return had;
        }
    }

    /// <summary>The waiting request, handed over once; null when none waits, or when the jump is no longer allowed,
    /// which drops it with the reason.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed guard read must refuse the call, not reach the game.")]
    public MapJumpRequest? Take()
    {
        MapJumpRequest? taken;
        lock (gate)
        {
            taken = waiting;
            waiting = null;
        }
        if (taken is null)
        {
            return null;
        }
        string? why;
        try
        {
            why = !Wanted ? "setting-off" : refusal();
        }
        catch (Exception)
        {
            why = "guard-unread";
        }
        if (why is null)
        {
            return taken;
        }
        taken.Dropped(why);
        return null;
    }
}
