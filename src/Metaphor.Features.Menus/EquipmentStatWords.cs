using System.Globalization;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>An equipment item's stats in words, as the Equipment, Item and Shop screens say them (#197, #217, #932),
/// and the record and description a fetched name belongs to.</summary>
public static class EquipmentStatWords
{
    // The stats spoken in full, by EquipmentStat kind: NVDA reads the game's ATK, HIT, DEF and EVA (System_General_01
    // to _04) badly (#217).
    // "Hit" as the screen shows HIT, written so NVDA says the word (maintainer, by ear 2026-12-01e, #217).
    private static readonly string[] Words = ["Attack", "Hit", "Defence", "Evasion"];

    /// <summary>"Attack 299, Hit 99." for an item, in words; null when it has no stats.</summary>
    public static string? Stats(EquipmentItem? item) => List(item) is { } list ? list + "." : null;

    /// <summary>"Attack 299, Hit 99" with no full stop, for the Equipment slot line (#217); null when it has no
    /// stats.</summary>
    public static string? List(EquipmentItem? item) =>
        item is { Stats.Count: > 0 }
            ? string.Join(", ", item.Stats.Select(stat => string.Create(CultureInfo.InvariantCulture,
                $"{Words[stat.Kind]} {stat.Value}")))
            : null;

    // St, Ma, En, Ag and Lk in full, as the level-up screen says them (#156's bonuses, in that order).
    private static readonly string[] BonusWords = ["Strength", "Magic", "Endurance", "Agility", "Luck"];

    /// <summary>What wearing <paramref name="item"/> instead of <paramref name="worn"/> changes (#157), as the
    /// Equipment item list draws it with arrows: "Attack up 20, Hit down 5", then the bonuses to St to Lk when both
    /// items' are read; a stat that stays the same is left out, and "no change" when none differs. Null when the two
    /// have nothing to compare (an accessory's has no stats).</summary>
    /// <remarks>Each stat is compared by kind, so a weapon against armour compares nothing. The table values are
    /// compared; that the screen's arrows show the same difference is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
    public static string? Changes(EquipmentItem item, EquipmentItem worn)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(worn);
        var compared = 0;
        List<string> said = [];
        foreach (var stat in item.Stats)
        {
            if (worn.Stats.FirstOrDefault(other => other.Kind == stat.Kind) is { } before)
            {
                compared++;
                Add(said, Words[stat.Kind], stat.Value - before.Value);
            }
        }
        if (item.Bonuses.Count == EquipmentTables.BonusCount && worn.Bonuses.Count == EquipmentTables.BonusCount)
        {
            compared++;
            for (var i = 0; i < EquipmentTables.BonusCount; i++)
            {
                Add(said, BonusWords[i], item.Bonuses[i] - worn.Bonuses[i]);
            }
        }
        return compared == 0 ? null : said.Count == 0 ? "no change" : string.Join(", ", said);
    }

    private static void Add(List<string> said, string word, int by)
    {
        if (by != 0)
        {
            said.Add(string.Create(CultureInfo.InvariantCulture, $"{word} {(by > 0 ? "up" : "down")} {Math.Abs(by)}"));
        }
    }

    /// <summary>The equipment record whose name label is serial <paramref name="name"/>'s: a record holds its name
    /// label's MD5 (docs/findings/equipment-tables-names-and-stats.md). Null for a name that isn't gear.</summary>
    public static EquipmentItem? Named(MessageSerials serials, IEquipmentItems items, int name) =>
        serials.FindBySerial(name)?.Label is { } label ? items.ByName(MessageLibrary.LabelHash(label)) : null;

    /// <summary>The description serial of the item named by serial <paramref name="name"/>: WeaponName_X's is
    /// WeaponText_X, as the slot block fetches them (ArmorName_Clothes_23 and ArmorText_Clothes_23 in the 2026-11-30
    /// session log). Null when the name isn't an equipment name or has no description.</summary>
    public static int? DescriptionOf(MessageSerials serials, int name) =>
        serials.FindBySerial(name)?.Label is { } label && label.IndexOf("Name_", StringComparison.Ordinal) is var at and >= 0
            ? serials.FindByLabelHash(MessageSerials.EquipmentDescriptions,
                MessageLibrary.LabelHash(string.Concat(label.AsSpan(0, at), "Text_", label.AsSpan(at + 5))))
            : null;
}
