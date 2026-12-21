using Metaphor.Features.Menus;

namespace Metaphor.Hooks;

// Issue #2201: the dev-mode check of the travel map's trip days. The functions, their arguments and the offset are our
// reading of game build 548ddc95… (Steam build 18330018) in docs/findings/travel-network-static.md (Days and Dev-mode
// hooks); the names are ours. Both functions are whole .ecode functions with their own prologues. Both hooks are
// development-only, only read, and pass every argument on unchanged.

/// <summary>The travel map's trip to the pointed destination, <c>0x4d8f90</c>, seven arguments: the second's low byte is
/// the destination point, and the fifth is an object holding the map's region at <c>+0x3a70</c>. It hands both to
/// <see cref="TravelDaysCheck"/> before the original, which counts the days through
/// <see cref="TravelDaysCountHook"/>'s function and stores them at the travel map state's <c>+0x34</c>.</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true)]
internal sealed class TravelDaysPointHook : IGameHook, IObserves7
{
    private const int RegionOffset = 0x3a70;

    private readonly ITravelDaysCheck? check;

    public TravelDaysPointHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        check = services.TravelDays;
    }

    public string SignatureName => "TravelDaysPoint";

    public void Observe(nint first, nint second, nint third, nint fourth, nint fifth, nint sixth, nint seventh) =>
        check?.Pointed(ModuleMemoryReader.ReadInt32(fifth + RegionOffset), (byte)second);

    public void Returned() => check?.Done();
}

/// <summary>A route's day count, <c>0xf2e670</c>: <c>int (route*, u32 region)</c>, 1 plus the camps strictly between the
/// route's ends; observed after it returns. It hands the count to <see cref="TravelDaysCheck"/>.</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true)]
internal sealed class TravelDaysCountHook : IGameHook, IObserves4WithResult
{
    private readonly ITravelDaysCheck? check;

    public TravelDaysCountHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        check = services.TravelDays;
    }

    public string SignatureName => "TravelDaysCount";

    public void Observe(nint first, nint second, nint third, nint fourth, nint result) =>
        check?.Counted((int)second, (int)result);
}
