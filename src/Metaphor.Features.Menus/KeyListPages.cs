using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>One action of the key list (#2074): what it does and its keys on the device in use.</summary>
public sealed record KeyListAction(string Does, string Keys);

/// <summary>The key list as opened: where it is, its actions in order, and what follows its first line, if anything.
/// </summary>
public sealed record KeyListPage(string Title, IReadOnlyList<KeyListAction> Rows, string? After = null);

/// <summary>Makes the key list's page (#2074) from the keys the modules listed, as the help key's one line is made
/// (<see cref="KeyHelp"/>): what works where the player is, only while its feature is on, in <see cref="KeyListOrder"/>'s
/// order, with the bindings of one device alone (<see cref="ModKey.KeysOn"/>). An action with none on that device isn't
/// listed, nor is one for developers (<see cref="ModKey.ForDevelopers"/>), nor one of a screen the player isn't on.
/// </summary>
/// <param name="keys">Every listed key; read at each opening.</param>
/// <param name="settings">The settings in force.</param>
/// <param name="help">The help key, which tells where the player is and what follows its line.</param>
/// <param name="screen">The screen of its own the player is on, or null: the travel map, the Archetype Tree or the name
/// entry.</param>
/// <param name="inDungeon">Whether the field is a dungeon.</param>
public sealed class KeyListPages(
    IReadOnlyList<KeyEntry> keys, Func<ModSettings> settings, KeyHelp help, Func<KeyListContext?> screen,
    Func<bool> inDungeon)
{
    // The features whose keys work on one screen only.
    private static readonly Dictionary<Enum, KeyListContext> OneScreen = new()
    {
        [MenusFeature.NameReadBack] = KeyListContext.NameEntry,
        [CampMenusFeature.TravelMapList] = KeyListContext.TravelMap,
        [CampMenusFeature.ArchetypeTreeList] = KeyListContext.ArchetypeTree,
    };

    /// <summary>The page for where the player is now, in <paramref name="device"/>'s names.</summary>
    public KeyListPage Page(InputDevice device)
    {
        var where = help.Where();
        var context = Context(where);
        var now = settings();
        var order = KeyListOrder.Of(context);
        var rows = keys
            .Where(entry => (entry.Places & where) != 0 && !entry.Key.Hidden && !entry.Key.ForDevelopers
                && !entry.Key.SaidElsewhere
                && now.IsOn(entry.Feature)
                && (!OneScreen.TryGetValue(entry.Feature, out var only) || only == context))
            .OrderBy(entry => Rank(order, entry.Key))
            .Select(entry => entry.Key.KeysOn(now, device) is { } said ? new KeyListAction(entry.Key.Does, said) : null)
            .OfType<KeyListAction>()
            .Distinct()
            .ToList();
        return new($"Keys {Said(context)}.", rows, help.Extra());
    }

    // Past the end for an action the order doesn't name, so it comes last; a stable sort keeps the rest as listed.
    private static int Rank(IReadOnlyList<string> order, ModKey key)
    {
        var id = KeyListOrder.Id(key);
        return order.TakeWhile(each => each != id).Count();
    }

    private KeyListContext Context(KeyPlaces where) =>
        where.HasFlag(KeyPlaces.SettingsMenu) ? KeyListContext.SettingsMenu
        : where.HasFlag(KeyPlaces.Dialogue) ? KeyListContext.Dialogue
        : where.HasFlag(KeyPlaces.Battle) ? KeyListContext.Battle
        : where.HasFlag(KeyPlaces.Menu) ? screen() ?? KeyListContext.Menus
        : inDungeon() ? KeyListContext.Dungeon : KeyListContext.Field;

    private static string Said(KeyListContext context) => context switch
    {
        KeyListContext.Dungeon => "in a dungeon",
        KeyListContext.Battle => "in battle",
        KeyListContext.Dialogue => "in dialogue",
        KeyListContext.Menus => "in menus",
        KeyListContext.TravelMap => "on the travel map",
        KeyListContext.ArchetypeTree => "on the Archetype Tree",
        KeyListContext.NameEntry => "on the name entry screen",
        KeyListContext.SettingsMenu => "in the settings menu",
        _ => "in the field",
    };
}
