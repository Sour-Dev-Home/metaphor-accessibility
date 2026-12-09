namespace Metaphor.Features.Field;

/// <summary>An objective row that advances through a menu action, not a place (#1863): the rest area's safe-room menu on
/// row 7. <paramref name="Menu"/> is the menu's short name, spoken as "Use the rest menu".</summary>
/// <param name="Field">The field, <c>f_3020_001</c>.</param>
/// <param name="Row">The objective table's row.</param>
/// <param name="Menu">The menu's name, <c>rest</c>.</param>
public sealed record MenuRow(string Field, int Row, string Menu);

/// <summary>The rows of <c>waypoints.json</c>'s <c>menus</c> list, and the line the objective key says on one while
/// <c>enabled</c> (a testing setting: that the menu advances the row is a guess from the game's scripts).</summary>
public sealed class ObjectiveMenuRows(IReadOnlyList<MenuRow> rows, Func<bool> enabled)
{
    /// <summary>No rows: the objective key says what it did before.</summary>
    public static ObjectiveMenuRows None { get; } = new([], () => false);

    /// <summary>What to say on <paramref name="field"/> at objective <paramref name="row"/>, or null when the row is no
    /// menu row or the setting is off.</summary>
    public string? Says(string field, int row) =>
        enabled() && rows.FirstOrDefault(menu => menu.Field == field && menu.Row == row) is { } found
            ? $"Use the {found.Menu} menu"
            : null;
}
