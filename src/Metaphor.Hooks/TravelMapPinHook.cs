using Metaphor.Features.Menus;

namespace Metaphor.Hooks;

/// <summary>The travel map's pointer step (#1579), <c>0xcd4670</c> in <c>.ecode</c>: <c>void (Main* layout, float
/// seconds)</c>, a whole function body that <c>sortie::map::Main::vf1</c> (<c>0xcd8550</c>) runs each frame while the
/// pin is free (states 1 to 3). It hit-tests the pin against the map's places and shows the one under it
/// (docs/findings/travel-map-pin-jump-static.md, game build 548ddc95…, Steam 18330018). Observed before the original
/// runs, on the game's own thread, each frame hands <see cref="TravelMapList"/> a view of the layout: the place the pin
/// is on, whether it's free, the region's places, read through <see cref="ModuleMemoryReader"/>, and the jump.
/// <para>The jump calls the game's own place-the-pin, <c>0xccdcc0(Main* layout, u32 kind, u8 id)</c>, also a whole
/// <c>.ecode</c> body and not a jump stub into <c>.text1</c> (ADR 0010), which <c>fclSortieTownMap::vf2</c> calls to
/// put the pin on a place when the map opens: it looks the place's pin position up (an unknown id gives the corner, so
/// only a place read from the layout's lists is passed), sets the pin there, and turns the map's input on, which the
/// list asks only while it's already on in the free-pin states, 1 to 3 (<see cref="TravelMapLayout.TakesInput"/>). The
/// next hit-test shows the place's panel as a hand move would. It comes through <see cref="Calls"/>, so the loader hands it over only on a game build this hook names and
/// only where both signatures matched exactly once (ground rule 2); on any other build nothing is installed or called.
/// The frame's float travels in <c>xmm1</c>, which the shape passes on untouched.</para></summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed unsafe class TravelMapPinHook : IGameHook, IObserves2WithDouble
{
    private const string PlacePin = "TravelMapPinPlace";

    private readonly ITravelMapList? list;
    private readonly MenusOpenRead menus;

    // (layout in rcx, kind in edx, id in r8b): pointer-sized, as rule 9 asks. It returns nothing.
    private delegate* unmanaged<nint, nint, nint, void> placePin;

    public TravelMapPinHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        list = services.TravelMapList;
        menus = services.MenusOpen;
    }

    public string SignatureName => "TravelMapPointerStep";

    public IReadOnlyList<string> Calls => [PlacePin];

    public void UseCalls(IReadOnlyDictionary<string, nint> calls)
    {
        ArgumentNullException.ThrowIfNull(calls);
        placePin = (delegate* unmanaged<nint, nint, nint, void>)calls[PlacePin];
    }

    public void Observe(nint first, double second)
    {
        if (list is null || first == 0)
        {
            return;
        }
        // The step itself returns at once while scene 6 is in the menus' scene map (CampStatusIsOpenBody with key 6,
        // before the input byte), so the list takes no input then either. Not the menus' handle alone, which any open
        // field menu sets: by-ear run 4 refused the keys on it with the map opened from the camp menu (#1579); that
        // scene 6 was absent then is [NEEDS VERIFICATION] by ear
        // (docs/findings/travel-map-camp-check-is-scene-6-static.md).
        list.Frame(new View(first, Jump, menus.IsSceneOpen(TravelMapLayout.CampScene)));
    }

    private void Jump(nint layout, TravelMapPlace place)
    {
        if (placePin != null && place.Kind is >= 0 and < TravelMapLayout.MaxRegions && place.Id is >= 0 and <= 0xff)
        {
            placePin(layout, place.Kind, place.Id);
        }
    }

    /// <summary>One frame's view of the layout at <paramref name="layout"/>; every read is guarded and a failed one
    /// reads as nothing there.</summary>
    private sealed class View(nint layout, Action<nint, TravelMapPlace> jump, bool campOpen) : ITravelMapView
    {
        public (int Kind, int Id)? Pin =>
            Byte(TravelMapLayout.ShownSet) is { } set && set != 0 &&
            ModuleMemoryReader.ReadInt32(layout + TravelMapLayout.ShownKind) is { } kind &&
            Byte(TravelMapLayout.ShownId) is { } id && id != 0xff
                ? (kind, id)
                : null;

        public bool TakesInput =>
            TravelMapLayout.TakesInput(
                ModuleMemoryReader.ReadInt32(layout + TravelMapLayout.State), Byte(TravelMapLayout.InputOn), campOpen);

        public string InputNote =>
            TravelMapLayout.InputNote(
                ModuleMemoryReader.ReadInt32(layout + TravelMapLayout.State), Byte(TravelMapLayout.InputOn), campOpen);

        public IReadOnlyList<TravelMapPlace> Places(int kind)
        {
            if (kind is < 0 or >= TravelMapLayout.MaxRegions ||
                ModuleMemoryReader.ReadInt32(layout + TravelMapLayout.RegionCount) is not { } count || kind >= count)
            {
                return [];
            }
            var region = new byte[TravelMapLayout.RegionSize];
            return ModuleMemoryReader.ReadBytes(
                layout + TravelMapLayout.Regions + (kind * TravelMapLayout.RegionSize), region)
                ? TravelMapLayout.Places(kind, region)
                : [];
        }

        public void Jump(TravelMapPlace place) => jump(layout, place);

        private byte? Byte(int offset)
        {
            var one = new byte[1];
            return ModuleMemoryReader.ReadBytes(layout + offset, one) ? one[0] : null;
        }
    }
}
