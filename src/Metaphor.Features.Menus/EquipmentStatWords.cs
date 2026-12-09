using System.Globalization;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>An equipment item's stats in words, as the Equipment, Item and Shop screens say them (#197, #217, #932),
/// and the record and description a fetched name belongs to.</summary>
internal static class EquipmentStatWords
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
