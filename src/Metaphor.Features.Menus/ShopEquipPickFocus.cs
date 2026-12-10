using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the shop's pick of who wears new gear (#1917): on entering it "Who equips it" and the focused row,
/// then each move's row, each cutting off the last: the member (the protagonist's typed name, else the name of the
/// character the row holds, as the Equipment swap names its rows), what the gear changes against what the member wears
/// in its slot, as the Equipment item list says it (<see cref="EquipmentStatWords.Changes"/>), or "equipped" when they
/// wear it, then the position ("Strohl, Attack up 20, 2 of 3"). Each part is left out when it isn't known. Safe to call
/// from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the rows are character IDs and the gear's item ID is the choice's
/// (<see cref="ShopEquipPick"/>, docs/findings/shop-appraisal-and-equip-pick-rows-static.md). No session has logged the
/// screen, so the IDs' numbering, and that the screen shows the same changes, are <c>[NEEDS VERIFICATION]</c>: the
/// feature is tested.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ShopEquipPick)]
public sealed class ShopEquipPickFocus : IScreenObserver
{
    /// <summary>What a row says when the member already wears the gear.</summary>
    public const string Equipped = "equipped";

    /// <summary>The pick, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Who equips it", ShopEquipPick.ScreenClass);

    // An item ID's category is its top bits: weapons 0, armour 1, gear 2 and accessories 3 (0xf2bd70's ID ranges), and
    // its low 12 bits 0 are an empty slot (docs/findings/shop-appraisal-and-equip-pick-rows-static.md).
    private const int CategoryShift = 12;
    private const int RecordMask = 0xfff;

    private readonly IAnnouncer announcer;

    public ShopEquipPickFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>The name a character ID goes by now, or null when it can't be read.</summary>
    public Func<int, string?>? MemberName { get; init; }

    /// <summary>The equipment tables, by item ID; null says no change.</summary>
    public IEquipmentItems? Equipment { get; init; }

    /// <summary>The party's units, for what each member wears; null says no change.</summary>
    public IBattleParty? Party { get; init; }

    /// <summary>Speaks the focus when the pick is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var heading = change.Change == ScreenChange.Entered ? $"{Screen.Name}, " : "";
        var member = change.RowId is { } id
            ? id == EquipSwapMembers.Protagonist ? ProtagonistName?.Invoke() : MemberName?.Invoke(id)
            : null;
        announcer.Announce(new Announcement(
            heading + change.Positioned(member, Changes(change.RowId, change.Shown)), Interrupt: true));
    }

    // What gear item changes against what the member with character ID character wears in its slot, "equipped" when
    // that is the gear; null when either isn't known.
    private string? Changes(int? character, int? gear)
    {
        if (character is not { } id || gear is not { } itemId || itemId == ShopEquipPick.NoItem
            || (itemId & RecordMask) == 0 || Party?.Member(id)?.Equipment is not { } worn)
        {
            return null;
        }
        var category = itemId >> CategoryShift;
        var current = worn.FirstOrDefault(wornId => wornId >> CategoryShift == category && (wornId & RecordMask) != 0);
        if (current == itemId)
        {
            return Equipped;
        }
        return current != 0 && Equipment?.ById(itemId) is { } item && Equipment.ById(current) is { } before
            ? EquipmentStatWords.Changes(item, before)
            : null;
    }
}
