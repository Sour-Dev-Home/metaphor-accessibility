namespace Metaphor.Core.Menus;

/// <summary>A choice that keeps its rows as a <c>fw::StaticArray</c> of 32-bit IDs in its own object: the count at
/// <paramref name="CountOffset"/>, row 0's ID at <paramref name="IdsOffset"/> and each next row's 4 bytes on, up to
/// <paramref name="MaxRows"/> (the array's capacity), as the Equipment swap keeps its character IDs
/// (<see cref="EquipSwapMembers"/>). <paramref name="ScreenClass"/> is the choice's run-time type name. Read through
/// <see cref="CursorScreens"/>' generic row reads, so a screen of this shape needs no hook-layer change (#1917).
/// </summary>
public sealed record ChoiceIdRows(string ScreenClass, int CountOffset, int IdsOffset, int MaxRows)
{
    /// <summary>Where row <paramref name="row"/>'s ID is, from the choice, when the list's <paramref name="count"/>
    /// holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public int? IdOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= MaxRows && row >= 0 && row < rows ? IdsOffset + row * 4 : null;

    /// <summary>The generic row read of the row's ID.</summary>
    public RowIntRead RowRead => new(CountOffset, IdOffset);

    /// <summary>The Followers screen's ability list, <c>CooperationSkillMenuChoice</c> (#1917): its ability IDs in a
    /// <c>StaticArray&lt;datAbilityID,21&gt;</c> at <c>+0x458</c>, count <c>+0x460</c>, filled by its <c>vf17</c>
    /// (<c>0xdb7cd0</c>) rank 1 to 8, slot 0 to 2, skipping the empty ones; the element base inline at <c>+0x468</c> is
    /// read as on the swap, <c>[NEEDS VERIFICATION]</c> (docs/findings/follower-abilities-akademeia-party-synthesis-rows-static.md).
    /// Game build 548ddc95… (Steam build 18330018).</summary>
    public static ChoiceIdRows FollowerAbilities { get; } = new("CooperationSkillMenuChoice@ope@ui@app", 0x460, 0x468, 21);

    /// <summary>The follower whose abilities <see cref="FollowerAbilities"/> lists, a <c>datFollowerID</c>: the list's
    /// <c>vf17</c> copies it from <c>+0x4c0</c> to here before it fills the rows.</summary>
    public const int FollowerAbilitiesFollowerOffset = 0x3e0;

    /// <summary>A talk choice, <c>CommonTalkChoice</c> (#2041): the line each shown row has in the choice's message, in
    /// an <c>int</c> array at <c>+0x4f0</c>, count <c>+0x4f8</c>. Its <c>vf14</c> (<c>0xd66770</c>) fills it as it makes
    /// one row per option the choice's mask doesn't hide, so on a masked choice row <em>n</em> isn't line <em>n</em>. The
    /// 15-row capacity is the options' own (<c>0x9e8a60</c> fills an array of 15); the element base <c>+0x500</c> is the
    /// array's data accessor's (<c>0x9f1c20</c>), <c>[NEEDS VERIFICATION]</c> in memory
    /// (docs/findings/rest-area-menu-is-a-masked-talk-choice-static.md). Game build 548ddc95… (Steam build 18330018).
    /// </summary>
    public static ChoiceIdRows TalkChoice { get; } = new("CommonTalkChoice@ope@ui@app", 0x4f8, 0x500, 15);

    /// <summary>The game's system choice, <c>YesNoChoiceSample</c> (#2098), the same shape: its base's <c>vf14</c>
    /// (<c>0xd67cd0</c>) keeps each shown row's line in an <c>int</c> array at <c>+0x4f0</c>, count <c>+0x4f8</c>, so the
    /// choice after a lost battle, which hides most of its message's lines, can be told. The element base <c>+0x500</c>
    /// and the capacity are <see cref="TalkChoice"/>'s by analogy, <c>[NEEDS VERIFICATION]</c> in memory
    /// (docs/findings/mine-questions-and-prompts-static.md). Game build 548ddc95… (Steam build 18330018).</summary>
    public static ChoiceIdRows SystemChoice { get; } = new(CursorScreens.YesNoDialogClass, 0x4f8, 0x500, 15);

    /// <summary>Which of a choice's <paramref name="lines"/> message lines its focused row is: the row itself when
    /// every line is shown, else <paramref name="rowId"/>, the number the screen keeps for it, or null when that can't be
    /// so. Rows keep the lines' order, so the rows above and below must fit the lines above and below. With no lines to
    /// check it against, the number is taken as it is; with no <paramref name="total"/> (0), it is only kept inside the
    /// lines.</summary>
    public static int? LineOf(int row, int? rowId, int total, int lines) =>
        total > 0 && total == lines ? row
        : rowId is { } line && line >= row && (lines == 0 || line - row <= lines - Math.Max(total, row + 1)) ? line
        : null;

    /// <summary>The Akademeia's top menu, <c>AcademiaTopChoice</c> (#1917): its rows' <c>academia::TOP_MENU</c> values in a
    /// <c>StaticArray&lt;TOP_MENU,7&gt;</c> at <c>+0x460</c>, count <c>+0x468</c>, filled by <c>0xe42aa0</c>; element base
    /// <c>+0x470</c> <c>[NEEDS VERIFICATION]</c> (same note). Game build 548ddc95… (Steam build 18330018).</summary>
    public static ChoiceIdRows AkademeiaMenu { get; } = new("AcademiaTopChoice@ope@ui@app", 0x468, 0x470, 7);

    /// <summary>Battle's Order, Party, Synthesis view, <c>BTL_OrderPartyChgSynthesis</c> (#1917): its rows'
    /// <c>datSynthesisID</c>s in a <c>StaticArray&lt;datSynthesisID,196&gt;</c> at <c>+0xa28</c>, count <c>+0xa30</c>, which
    /// its <c>vf16</c> (<c>0xd8fd60</c>) gives the cursor as its row count; element base <c>+0xa38</c>
    /// <c>[NEEDS VERIFICATION]</c> (same note). Game build 548ddc95… (Steam build 18330018).</summary>
    public static ChoiceIdRows PartySynthesis { get; } = new("BTL_OrderPartyChgSynthesis@ope@ui@app", 0xa30, 0xa38, 196);

    /// <summary>The member <see cref="PartySynthesis"/> lists, <c>+0xd48</c>: its constructor sets it to <c>0xffff</c> and
    /// its <c>vf14</c> (<c>0xd92390</c>) builds the rows for it.</summary>
    public const int PartySynthesisMemberOffset = 0xd48;

    /// <summary>The Item menu's archetype pick, <c>ItemMenuClassSelectChoice</c> (#1917): its rows' <c>datClassID</c>s in a
    /// <c>StaticVector&lt;datClassID,58&gt;</c> at <c>+0x7a0</c>, count <c>+0x7a8</c>, which its <c>vf16</c> (<c>0xde3370</c>)
    /// gives the cursor as its row count; filled by <c>0xf2b7f0</c> with class 1 to 58 in order, each the character has;
    /// element base <c>+0x7b0</c> <c>[NEEDS VERIFICATION]</c>
    /// (docs/findings/item-menu-archetype-pick-rows-static.md). Game build 548ddc95… (Steam build 18330018).</summary>
    public static ChoiceIdRows ItemArchetypes { get; } = new("ItemMenuClassSelectChoice@ope@ui@app", 0x7a8, 0x7b0, 58);

    /// <summary>The character whose archetypes <see cref="ItemArchetypes"/> lists: its <c>vf0</c> sets it from the
    /// screen's set-up argument, and the fill passes it to the has-this-class check (<c>0x37dbb0</c>).</summary>
    public const int ItemArchetypesCharacterOffset = 0x3e4;
}
