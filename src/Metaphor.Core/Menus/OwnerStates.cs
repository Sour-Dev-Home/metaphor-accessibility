namespace Metaphor.Core.Menus;

/// <summary>A choice's fields that dev mode logs when they change, from <paramref name="Offset"/> on, so a session
/// can check a static reading of them before a feature reads them (#806, #624, #219, #851).</summary>
public sealed record OwnerStateSpan(int Offset, int Length);

/// <summary>The choices' fields dev mode logs with each cursor input, as hex, only when they changed: each a lead
/// from static reading only, on game build 548ddc95…, that the next session's log checks. Numbers only, no game text.
/// Which screen logs which is its <see cref="CursorScreens"/> rule's (#1397). The hook layer reads each span once per
/// input through its memory reader; without dev mode it reads none.</summary>
public static class OwnerStates
{
    /// <summary>The longest span read, so no entry can make the hook read far.</summary>
    public const int MaxLength = 0x120;

    /// <summary>The System tutorial list's row IDs (count +0x1480, IDs from +0x1488) and its categories (+0x17c0, count
    /// +0x17c8, and +0x180c), #806 (docs/findings/battle-item-list-tab-index-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> Tutorials { get; } = [new(0x1478, 0x110), new(0x17c0, 0x50)];

    /// <summary>The level-up point screen's member, level, five values, caps, flags and points (+0x3e0 to +0x494), #624
    /// (docs/findings/level-up-point-distribution-choice-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> LevelUp { get; } = [new(0x3e0, 0xb8)];

    /// <summary>Archetype details' tab kinds (+0x1700), tab index (+0x1738) and the three managers (+0x1740 to +0x1768),
    /// #219 (docs/findings/archetype-details-tabs-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> ArchetypeDetails { get; } = [new(0x1700, 0x70)];

    /// <summary>Battle's item list's last item (+0x4440), tab list (+0x4450), tabs with items (+0x4498) and tab index
    /// (+0x44b8), #851 (docs/findings/battle-item-list-tab-index-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> BattleItems { get; } = [new(0x4440, 0x80)];

    /// <summary>The Equipment swap's character IDs (array +0x498, count +0x4a0, IDs from +0x4a8), #1105
    /// (docs/findings/equipment-swap-rows-are-character-ids-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> EquipSwap { get; } = [new(0x498, 0x60)];

    /// <summary>The Followers ability list's follower (+0x3e0), its row records (+0x3f0) and ability IDs (+0x458, count
    /// +0x460), and the follower it was opened for (+0x4c0), #1917
    /// (docs/findings/follower-abilities-akademeia-party-synthesis-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> FollowerAbilities { get; } = [new(0x3e0, 0xe8)];

    /// <summary>The Akademeia top menu's cursor items (+0x3e0, count +0x3e8) and its menu values (+0x460, count +0x468,
    /// values from +0x470), #1917 (same note).</summary>
    public static IReadOnlyList<OwnerStateSpan> AkademeiaMenu { get; } = [new(0x3e0, 0xb0)];

    /// <summary>Battle's Party Synthesis view's first Synthesis IDs (+0xa20 to +0xa80, count +0xa30) and its member
    /// (+0xd48), #1917 (same note).</summary>
    public static IReadOnlyList<OwnerStateSpan> PartySynthesis { get; } = [new(0xa20, 0x60), new(0xd40, 0x10)];

    /// <summary>The Item menu's archetype pick's character and the field after it (+0x3e0 to +0x3f0) and its class IDs
    /// (vector +0x7a0, count +0x7a8, the first 30 IDs from +0x7b0), #1917
    /// (docs/findings/item-menu-archetype-pick-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> ItemArchetypes { get; } = [new(0x3e0, 0x10), new(0x7a0, 0x88)];

    /// <summary>The prep screen's <c>SORTIE_MENU</c> row values (array +0x3e0, count +0x3e8, values from +0x3f0), #1917
    /// (docs/findings/prep-screen-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> Prep { get; } = [new(0x3e0, 0x20)];

    /// <summary>The recruitment menu's two row arrays (+0x3e0, count +0x3e8; +0x400, count +0x408) and the fields after
    /// them to +0x420, #1917 (docs/findings/recruitment-menu-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> Recruitment { get; } = [new(0x3e0, 0x40)];

    /// <summary>The cooking list's dish array (+0xe98, count +0xea0, the first 10 8-byte rows from +0xea8, item ID
    /// first), #1917 (docs/findings/cooking-list-and-confirm-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> Cooking { get; } = [new(0xe98, 0x60)];

    /// <summary>The Equipment archetype list's rows (array +0x3e8, count +0x3f0, 8-byte rows from +0x3f8, the first 34)
    /// and its character (+0x5d0 to +0x5e0, with the class vector's count), #1917
    /// (docs/findings/equipment-archetype-list-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> EquipArchetypes { get; } = [new(0x3e8, 0x120), new(0x5d0, 0x14)];

    /// <summary>The shop's Appraise list's row array (+0x3f0, count +0x3f8) and its first records' item, count and fee
    /// (from +0x400, 0x68 bytes each), #1917 (docs/findings/shop-appraisal-and-equip-pick-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> ShopAppraisal { get; } = [new(0x3f0, 0x120)];

    /// <summary>The shop's equip pick's character IDs (array +0x498, count +0x4a0, IDs from +0x4a8) and its gear
    /// (+0x638), the field after it (+0x63c) and its mode byte (+0x644), #1917
    /// (docs/findings/shop-appraisal-and-equip-pick-rows-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> ShopEquipPick { get; } = [new(0x498, 0x60), new(0x630, 0x18)];

    /// <summary>A talk choice's message file and line (+0x3e8, +0x3ec), shown row count (+0x3f0) and cancel row
    /// (+0x3f4), then the array of the rows' lines (+0x4f0, count +0x4f8, 15 from +0x500), #2041
    /// (docs/findings/rest-area-menu-is-a-masked-talk-choice-static.md). A system choice keeps the same fields (#2098,
    /// docs/findings/mine-questions-and-prompts-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> TalkChoice { get; } = [new(0x3e8, 0x18), new(0x4f0, 0x50)];

    /// <summary>The Equipment item list's item IDs (array +0x2458, count +0x2460, IDs from +0x2468, the first 68 rows),
    /// #923 (docs/findings/equipment-tables-names-and-stats.md); and its sort keys' count (+0x3f0), keys (+0x3f8, up to
    /// 9) and the shown key's position (+0x420), #217 (docs/findings/equipment-item-list-sort-fields-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> EquipItems { get; } = [new(0x2458, 0x120), new(0x3f0, 0x34)];

    /// <summary>The Brightness screen's level (+0x3e0, with 8 bytes either side in case <c>this</c> is 8 bytes in),
    /// #1087: ConfigBrightnessBaseChoice's vf72 (<c>0xdabe40</c>) passes that dword to <c>0xdab0e0</c>, which applies a
    /// brightness level with 12 as its neutral, the level Graphics' setting 21 held (12–14) in the 2026-11-29 session
    /// (docs/findings/settings-brightness-level-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> Brightness { get; } = [new(0x3d8, 0x20)];

    /// <summary>The Calendar's fields before its shown month (+0x978, +0x97c, the month +0x980, the start cell +0x984
    /// and +0x988), #193 (docs/findings/calendar-shown-month-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> Calendar { get; } = [new(0x970, 0x20)];

    /// <summary>The Memorandum list's shown tabs (+0x968, count +0x970, #1726, docs/findings/memorandum-tabs-static.md),
    /// then its entry array (+0x990), count (+0x998) and its first 68 numbers, #1087
    /// (docs/findings/memorandum-list-entry-numbers-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> Memorandum { get; } = [new(0x968, 0x28), new(0x990, 0x120)];

    /// <summary>A Memorandum entry's book (+0x3e0, pointer +0x3e8) and shown page (+0x3f8), #1087
    /// (docs/findings/memorandum-entry-page-and-brightness-level.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> MemorandumEntry { get; } = [new(0x3d8, 0x28)];

    /// <summary>The bounty counter's page (+0x6a0, five rows a page) and its row array's pointer (+0x6b0), with 8 bytes
    /// before in case <c>this</c> is 8 bytes in (docs/findings/bounty-counter-rows-and-tables-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> BountyCounter { get; } = [new(0x698, 0x28)];

    // The screens of #2124 (docs/findings/fourteen-unnamed-screens-static.md).

    /// <summary>Skill inheritance's members: the second ID list (+0x3e0, count +0x3e8) and the rows' (+0x440, count
    /// +0x448, IDs from +0x450).</summary>
    public static IReadOnlyList<OwnerStateSpan> InheritCharacters { get; } = [new(0x3e0, 0xc0)];

    /// <summary>Skill inheritance's slots: the character and archetype (+0x500, +0x504), then the 16-byte rows (+0x510,
    /// count +0x518, from +0x520).</summary>
    public static IReadOnlyList<OwnerStateSpan> InheritSlots { get; } = [new(0x500, 0x120), new(0x620, 0x10)];

    /// <summary>Skill inheritance's skills: the character and archetype (+0x61a8, +0x61ac), then the 8-byte rows
    /// (+0x61c8, count +0x61d0, the first 28 from +0x61d8), and the shown tab (+0x6ea8) with the fields after it.
    /// </summary>
    public static IReadOnlyList<OwnerStateSpan> InheritSkills { get; } = [new(0x61a8, 0x110), new(0x6ea8, 0x10)];

    /// <summary>The Purify list's row array (+0x4b8, count +0x4c0) and its first records' item, fee, state, purified item
    /// and needed items (from +0x4c8, 0x68 bytes each).</summary>
    public static IReadOnlyList<OwnerStateSpan> ShopPurify { get; } = [new(0x4b8, 0x120)];

    /// <summary>The appraisal results' items (+0x3e0, count +0x3e8, 5 8-byte entries from +0x3f0) and the array after
    /// them.</summary>
    public static IReadOnlyList<OwnerStateSpan> ShopResults { get; } = [new(0x3e0, 0x60)];

    /// <summary>Special Experiments' top menu's entries (+0x3e0, count +0x3e8, from +0x3f0)
    /// (docs/findings/special-experiments-rows-and-recipes-static.md).</summary>
    public static IReadOnlyList<OwnerStateSpan> ExperimentTop { get; } = [new(0x3e0, 0x18)];

    /// <summary>A Special Experiments list's recipes (+0x3e8, count +0x3f0, from +0x3f8), the first three of its rows'
    /// records (+0x4c8, count +0x4d0, from +0x4d8), and the list's kind (+0x818).</summary>
    public static IReadOnlyList<OwnerStateSpan> ExperimentRecipes { get; } = [new(0x3e8, 0x120), new(0x808, 0x14)];

    /// <summary>Special Experiments' count step's recipe, shown count and most (+0x3e0 to +0x3e8).</summary>
    public static IReadOnlyList<OwnerStateSpan> ExperimentCount { get; } = [new(0x3e0, 0x10)];

    /// <summary>The cooking quantity step's dish, counts and limits (+0x3e0 to +0x40c).</summary>
    public static IReadOnlyList<OwnerStateSpan> CookingQuantity { get; } = [new(0x3e0, 0x30)];
}
