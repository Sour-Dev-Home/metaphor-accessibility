using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>Which people open a shop (#2169): a people-table row is a shopkeeper when one of its talk functions
/// (<see cref="PersonRow.Talks"/>) in its own script (<see cref="PersonRow.Code"/>) calls a shop-opening script
/// function, directly or through the script's own functions. The game builds the script's file name as
/// <c>%s.cnut</c> from the row's <c>+0xcc</c> (<c>fldNpcLayout::vf5</c>, <c>0x5a37f0</c>, game build 548ddc95…, Steam
/// build 18330018; docs/findings/people-placements-static.md, "Shopkeepers from the scripts").</summary>
public static class ShopScripts
{
    /// <summary>The talk scripts' folder under the extracted folder.</summary>
    public const string Folder = "COMMON/field/source/script/npc";

    /// <summary>The script functions that open a shop, from the game's registered names
    /// (docs/raw-sources/squirrel-script-functions-all-2026-11-16.md): <c>FclShopStart</c> opens the shop screen
    /// (<c>ItemShopMenuChoice</c>, docs/findings/screen-routes-audit-static.md), <c>MsgRequestSelect_Shop</c> the
    /// market stalls' buy choice, read from its callers, which check the money and hand over an item; that it shows a
    /// buy choice is [NEEDS VERIFICATION] by ear.</summary>
    public static readonly IReadOnlyList<string> Openers = ["FclShopStart", "MsgRequestSelect_Shop"];

    /// <summary>The names of a script's functions that open a shop: those calling an <see cref="Openers"/> name, and
    /// those calling one of the script's own functions that does, to any depth. A call the static read can't name
    /// (<see cref="FunctionCalls.Unnamed"/>) is not followed.</summary>
    public static IReadOnlySet<string> Opening(IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var calls = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is not { } name)
            {
                continue;
            }
            if (!calls.TryGetValue(name, out var callees))
            {
                calls[name] = callees = new(StringComparer.Ordinal);
            }
            callees.UnionWith(ScriptCalls.Read(function).Named.Select(c => c.Name));
        }
        var opening = calls.Where(c => c.Value.Overlaps(Openers)).Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var (name, callees) in calls)
            {
                if (!opening.Contains(name) && callees.Overlaps(opening))
                {
                    grew = opening.Add(name);
                }
            }
        }
        return opening;
    }

    /// <summary>Each talk script under <paramref name="root"/>'s <see cref="Folder"/> that opens a shop, by file name
    /// without <c>.cnut</c>, with its opening functions; a script that can't be read is left out.</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Read(string root)
    {
        var folder = Path.Combine(root, Folder);
        var shops = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        if (!Directory.Exists(folder))
        {
            return shops;
        }
        foreach (var file in Directory.EnumerateFiles(folder, "*.cnut").Order(StringComparer.Ordinal))
        {
            if (SquirrelScript.Read(File.ReadAllBytes(file)) is { } functions && Opening(functions) is { Count: > 0 } opening)
            {
                shops[Path.GetFileNameWithoutExtension(file)] = opening;
            }
        }
        return shops;
    }

    /// <summary>Whether one of the row's talk functions opens a shop in its script, by <paramref name="shops"/> from
    /// <see cref="Read"/>.</summary>
    public static bool Opens(PersonRow row, IReadOnlyDictionary<string, IReadOnlySet<string>> shops)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(shops);
        return shops.TryGetValue(row.Code, out var opening) && row.Talks.Any(opening.Contains);
    }
}
