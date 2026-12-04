using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The game's movement keys, which auto-walk sends with no controller (#1502), in the settings file's
/// <c>keys.field</c>: Windows virtual-key codes, 0 for none. They are the game's keys, not the mod's, so the help key
/// and the clash check leave them out.</summary>
/// <param name="Up">Walks ahead.</param>
/// <param name="Left">Walks left.</param>
/// <param name="Down">Walks back.</param>
/// <param name="Right">Walks right.</param>
public sealed record MoveKeys(int Up, int Left, int Down, int Right)
{
    private const double Eighth = Math.PI / 4;

    /// <summary>W, A, S and D. That the game walks on them outside battle, by default, is [NEEDS VERIFICATION] (#1503):
    /// a by-ear binding session settles it. They are within the game's keyboard read of 8 to <c>0xEF</c>
    /// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, game build 548ddc95…, Steam build 18330018).</summary>
    public static MoveKeys Default { get; } = new(0x57, 0x41, 0x53, 0x44);

    /// <summary>The keys the settings file's <c>keys.field</c> object names, each missing or unusable one the default.
    /// </summary>
    public static MoveKeys From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "moveUpKey", Default.Up),
            settings.Binding("field", "moveLeftKey", Default.Left),
            settings.Binding("field", "moveDownKey", Default.Down),
            settings.Binding("field", "moveRightKey", Default.Right));
    }

    /// <summary>The one or two keys that walk toward <paramref name="bearing"/> (radians from the screen's facing, left
    /// positive, as <see cref="Beacon.Bearing"/>), to the nearest eighth of a turn; an unbound one is left out.</summary>
    public IReadOnlyList<int> Toward(double bearing)
    {
        var eighth = ((int)Math.Round(bearing / Eighth) % 8 + 8) % 8;
        int[] keys = eighth switch
        {
            0 => [Up],
            1 => [Up, Left],
            2 => [Left],
            3 => [Down, Left],
            4 => [Down],
            5 => [Down, Right],
            6 => [Right],
            _ => [Up, Right],
        };
        return [.. keys.Where(key => key != 0)];
    }
}
