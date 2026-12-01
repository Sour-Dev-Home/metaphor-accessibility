namespace Metaphor.Core.Menus;

/// <summary>The item names battle's item list has said, by the item ID of the row they were said for (#1272). A battle
/// item banner (<c>BattleMessageShow</c> kind 1) carries only that ID, and no table joining it to a name is known on
/// build 548ddc95… (Steam build 18330018), so the mod learns the join from the list: an item is used from a row, and the
/// row's ID and name were both read when it was focused. An item never focused has no name. Safe to call from several
/// threads.</summary>
public sealed class BattleItemNames
{
    private readonly Dictionary<int, string> names = [];
    private readonly Lock gate = new();

    /// <summary>The list showed <paramref name="name"/> for the row whose item ID is <paramref name="id"/>.</summary>
    public void Learn(int id, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (gate)
        {
            names[id] = name;
        }
    }

    /// <summary>The name learned for item <paramref name="id"/>, or null.</summary>
    public string? NameOf(int id)
    {
        lock (gate)
        {
            return names.GetValueOrDefault(id);
        }
    }
}
