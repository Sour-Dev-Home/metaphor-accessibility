namespace Metaphor.FieldWalk;

/// <summary>A dungeon whose stages the sweep walks (#2037, #1871): its dungeon flags, the objective row current in each,
/// the event past its last flag that ends the walk, and the clear script whose row that walk ends. Over the story events
/// of #1870 (game build 548ddc95).</summary>
/// <param name="Name">What the table calls it.</param>
/// <param name="FirstFlag">Its first dungeon flag.</param>
/// <param name="LastFlag">Its last walked dungeon flag.</param>
/// <param name="RowOf">The objective row current in each stage, from the first flag on.</param>
/// <param name="LastField">The field of the event that ends the last stage, which sets no later dungeon flag.</param>
/// <param name="LastThing">That event's function.</param>
/// <param name="Clear">The clear script whose row the last stage's walk ends, as the row setters name it.</param>
public sealed record Dungeon(
    string Name, int FirstFlag, int LastFlag, IReadOnlyList<int> RowOf, string LastField, string LastThing, string Clear)
{
    /// <summary>Chapter 1's dungeons, maps 137 to 176: the stages of the mine and the cathedral, cleared by
    /// <c>common_D4_clear_yoru</c> (row 18). The rows each stage holds are the rows' maps in the table on #1871
    /// (2026-12-16), and <c>row-setters.json</c>'s and <c>story-triggers.json</c>'s steps; that each stays current for
    /// its whole stage is [NEEDS VERIFICATION]. No event of chapter 1 sets the flag after 0x3c25 (<c>f_0153_021</c>,
    /// map 176, sets it on entry), so its stage ends at that map's <c>e_2</c>, whose scene the story events name; that
    /// the scene leads on to map 389, where row 17 ends, is [NEEDS VERIFICATION].</summary>
    public static readonly Dungeon ChapterOne = new(
        "chapter 1", StageWalks.FirstFlag, StageWalks.LastFlag,
        [
            1, 1, 4, 5, 5, // 0x3c0c to 0x3c10: maps 137, 151 and 138
            7, 7, 7, 7, 7, // 0x3c11 to 0x3c15: maps 139 to 146
            11, 11, 11, 14, // 0x3c16 to 0x3c19: maps 156 and 159
            16, 16, 16, 16, 16, 16, 16, 16, // 0x3c1a to 0x3c21: maps 157 to 168
            17, 17, 17, 17, // 0x3c22 to 0x3c25: maps 169 to 176
        ],
        "f_0153_021", "e_2", "common_D4_clear");

    /// <summary>The waterway past map 184, maps 185 and 187 to 189: dungeon flags 0x3c2e (map 185's
    /// <c>post_fadein_init</c>) to 0x3c3e (map 188's <c>post_fadein_init</c> on the way back, with 0x2d03 from map 189's
    /// <c>e_end</c>), then map 188's <c>door_0006</c>, which sets 0x11a8 and calls the calendar; with it on,
    /// <c>common_D6_clear_yugata</c> sets row 41's 0x11a9 the next <c>yugata</c>
    /// (docs/findings/chapter5-story-steps-static.md, steps 3 to 8). Row 41 is current throughout.</summary>
    public static readonly Dungeon Waterway = new(
        "the waterway", 0x3c2e, 0x3c3e, [.. Enumerable.Repeat(41, 0x3c3e - 0x3c2e + 1)], "f_0155_006", "door_0006",
        "common_D6_clear");

    /// <summary>The warship, maps 211 to 225 and 232: dungeon flags 0x3c3f (map 211) to 0x3c48 (map 220's <c>e_1</c>),
    /// then map 219's <c>door10</c> (needs 0x2e06, which <c>e_1</c> sets with 0x3c48), which sets 0x2e08; with it on,
    /// <c>common_D7_clear_yoru</c> sets row 49's 0x11b5 that night (docs/findings/chapter7-story-steps-static.md). The
    /// first stage is chapter 6's visit: map 225's <c>e_1</c> sets 0x3c40 with row 47's 0x11b3
    /// (docs/findings/chapter6-story-steps-static.md, step 6); row 49 is current from 0x11b4 for the rest. The second
    /// night's flags (0x3c49 to 0x3c4b, row 51) follow a calendar placement, not a way on, and aren't walked.</summary>
    public static readonly Dungeon Warship = new(
        "the warship", 0x3c3f, 0x3c48, [47, 49, 49, 49, 49, 49, 49, 49, 49, 49], "f_0156_009", "door10", "common_D7_clear");

    /// <summary>The temple, maps 203 to 210, 197 and 194: dungeon flags 0x3c4c (map 203's <c>init</c>) to 0x3c51 (map
    /// 207's <c>gimmick_0157_005</c> <c>s_1</c>, story-events.json, build 548ddc95), then map 209's <c>e_1</c>, which sets
    /// 0x2f0a and 0x11cb and calls the calendar; with 0x2f0a on, <c>common_D8_clear_yoru</c> sets row 63's end, 0x11cc, that
    /// night and <c>common_D8_clear_shinya</c> row 64's, 0x11cd, after it (docs/findings/chapter8-story-steps-static.md,
    /// steps 2 and 3). Row 63 is current throughout.</summary>
    public static readonly Dungeon Temple = new(
        "the temple", 0x3c4c, 0x3c51, [63, 63, 63, 63, 63, 63], "f_0157_007", "e_1", "common_D8_clear");

    /// <summary>Chapter 10's dungeon, maps 565 to 572 and 574: dungeon flags 0x3c54 (map 565's <c>init</c>) to 0x3c5f (map
    /// 574's <c>door_0003</c>), then map 574's <c>door_0002</c>, which sets 0x3104 and calls the calendar; with it on,
    /// <c>D11_clear_yoru</c> sets row 89's 0x1202 that night (docs/findings/chapter10-story-steps-static.md, steps 3 to 13).
    /// The west wing's 0x3c5c and the east wing's 0x3c5d may come in either order: map 569's icon points hold a #79 marker
    /// by each wing's door, and neither wing's event needs the other's flags. The walk takes the east wing first, one
    /// crossing away, as the guidance leads (<see cref="StageWalks"/>, #2377). Row 89 is current throughout.</summary>
    public static readonly Dungeon CapitalDungeon = new(
        "the capital's dungeon", 0x3c54, 0x3c5f, [.. Enumerable.Repeat(89, 0x3c5f - 0x3c54 + 1)], "f_0161_010", "door_0002",
        "D11_clear");

    /// <summary>The dungeons the sweep walks, in story order.</summary>
    public static readonly IReadOnlyList<Dungeon> Walked = [ChapterOne, Waterway, Warship, Temple, CapitalDungeon];

    /// <summary>The row current in <paramref name="flag"/>'s stage.</summary>
    public int Row(int flag) => RowOf[flag - FirstFlag];

    /// <summary>Whether this dungeon's clear script ends <paramref name="row"/>: one of its setters is a copy of
    /// <see cref="Clear"/>, and the row is not before the one current in the last stage. Row 41's setters are copies of
    /// both <c>common_D6_clear_yugata</c> and <c>common_D7_clear_yoru</c> (row-setters.json, build 548ddc95): the
    /// waterway clears it, not the warship, whose stages hold rows 47 and 49.</summary>
    public bool Clears(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Row >= Row(LastFlag) && row.Setters.Any(setter => setter.Id.Contains(Clear, StringComparison.Ordinal));
    }

    /// <summary>Whether <paramref name="flag"/> is one of this dungeon's walked flags.</summary>
    public bool Holds(int flag) => flag >= FirstFlag && flag <= LastFlag;
}
