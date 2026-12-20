namespace Metaphor.FieldWalk;

/// <summary>Where a field's entry script sets the party down on arrival, whatever arrival the way in leads to, while
/// <paramref name="Needs"/> are set and <paramref name="NeedsOff"/> are not; the walk moves the player there before the
/// entry's story effects apply, which can turn the test off.</summary>
public sealed record EntryPlacement(
    string Field, IReadOnlyList<int> Needs, IReadOnlyList<int> NeedsOff, float X, float Y, float Z)
{
    /// <summary>The placements read so far, game build 548ddc95. Map 215 (<c>f_0156_005</c>): with <c>0x2e04</c> on (map
    /// 216's entry sets it) and <c>0x2e1a</c> off, <c>fini_0156_005</c>'s <c>post_fadein_init</c> sets the party at
    /// (11330, -191, -290) on the upper deck (<c>DNG_G_SetFormation</c>) and sets <c>0x2e1a</c>
    /// (docs/findings/ladders-join-the-warship-decks-static.md, "The flags"). The ladders are shut by then, so the
    /// lower deck <c>door3</c>'s arrival leads nowhere else.</summary>
    public static IReadOnlyList<EntryPlacement> Known { get; } =
    [
        new("f_0156_005", [0x2e04], [0x2e1a], 11330, -191, -290),
    ];

    /// <summary>Whether it applies while the flags read as <paramref name="flags"/> says.</summary>
    public bool Applies(Func<int, bool> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        return Needs.All(flags) && !NeedsOff.Any(flags);
    }
}
