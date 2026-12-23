using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The map cursor's own keys (#877): the key held to move it (V), the bookmark key (B) and, with the field's
/// hold buttons (LB), the bookmark button (R3). The settings file can rebind each under <c>keys.field</c>.</summary>
/// <remarks>V (<c>0x56</c>) and B (<c>0x42</c>) are free of the mod's field and dialogue keys and inside the game's
/// keyboard read of 8 to <c>0xEF</c> (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md); whether the game's own
/// field keyboard map uses them is <c>[NEEDS VERIFICATION]</c>, to check in a session as the decision asks. R3 is
/// <c>0x0004</c> in the game's pad mask (same source).</remarks>
public sealed record CursorBindings(int CursorKey, int BookmarkKey, int BookmarkButton)
{
    /// <summary>V, B and R3.</summary>
    public static CursorBindings Default { get; } = new(0x56, 0x42, 0x0004);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static CursorBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new CursorBindings(
            settings.Binding("field", "cursorKey", Default.CursorKey),
            settings.Binding("field", "bookmarkKey", Default.BookmarkKey),
            settings.Binding("field", "bookmarkButton", Default.BookmarkButton));
    }
}

/// <summary>The map cursor's options from #1028, each its own testing setting, read on each use.</summary>
/// <param name="NorthUp">The arrows move it north, west, south and east whatever the camera does, and it says its
/// direction from the player as a compass point (<see cref="Nearby.Compass"/>).</param>
/// <param name="Listener">The sonar and the wall tones are heard from the cursor, as if the player stood there
/// (<see cref="MapCursor.Listener"/>).</param>
/// <param name="Walls">A move stops at the walking map's wall, saying "Wall" first.</param>
/// <param name="Walk">The auto-walk key or chord, while it is out, starts the beacon toward it first, so auto-walk walks
/// the player there.</param>
/// <param name="Clock">Its direction from the player as a clock hour (#2450, <see cref="FieldFeature.ClockHours"/>), when
/// not <paramref name="NorthUp"/>.</param>
public sealed record CursorOptions(
    bool NorthUp = false, bool Listener = false, bool Walls = false, bool Walk = false, bool Clock = false)
{
    /// <summary>All off: the cursor as #877 shipped it.</summary>
    public static CursorOptions Off { get; } = new();
}
