# A follower's rank-up splash is known by its abilities' names and descriptions, fetched by serial as it opens

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (its message log); opening the shipped executable in a disassembler as-is, accepting that protected parts may
  be unreadable (the message-file table's range tests)
- **Sources:** none, see Steps; builds on
  [`item-skill-message-serials-static.md`](item-skill-message-serials-static.md) (the table's layout),
  [`follower-rank-array-by-follower-id.md`](follower-rank-array-by-follower-id.md) (the follower IDs) and
  [`shop-rows-quantity-and-rank-up-notice-static.md`](shop-rows-quantity-and-rank-up-notice-static.md) (the UI part)
- **Functions:**
  - UUIC_Common_FollowerRankUp constructor | 0xf5a6c0 | .ecode | Menus | known only | Makes the splash and its own cursor manager at `+0x50`. | finding
  - UUIC_Common_FollowerRankUp update | 0xf5c060 | .ecode | Menus | known only | Gives that cursor its input in state 4 only; confirm there runs the script `OnRankUp`. | finding
  - unnamed, at 0xd2f9e0 | 0xd2f9e0 | .ecode | Menus | known only | Fills the layout: name, ability rows, rank, Archetype Tree panel. | finding
  - unnamed, at 0xabfb40 | 0xabfb40 | .ecode | Menus | known only | Fills the splash's Archetype Tree panel, given the archetypes the rank unlocks. | finding

For #199. The splash after a bond scene ("NEW BOND", the follower and rank, "NEW ABILITY" with each ability and its
description) raises no screen, `ui-anim` or `ui-request` line; one cursor line with no screen name (`screen=?`,
count 2) follows 4875 ms after its fetches. It opens with one batch of `GetMessageBySerial`
fetches: the follower's name from `CharaName.msg` with `flags=8`, then for each ability its name from
`Ability_Message_1.msg` with `flags=9` and its description from `Ability_Message_2.msg` with `flags=7`. The ability
labels are `Abilityname_<follower>_<rank>_<n>` and `Abilitytext_<follower>_<rank>_<n>`, so the label gives the
follower and the new rank.

## Evidence

**The two files' serials.** The exe's message-file table (layout in the item and skill note) has
`Ability_Message_1.msg`'s entry at `0x27b1b68` (path at `0x2122d60`, length `0x24`, range test `0x9f4ae0`) and
`Ability_Message_2.msg`'s at `0x27b1c38` (test `0x9f4af0`). The tests:

| Test | Bytes | First serial | Last offset | Count | File |
|---|---|---|---|---|---|
| `0x9f4ae0` | `8D 81 49 DD FF FF`, `3D B3 00 00 00` | 8887 | 0xB3 | 180 | `message/system/Ability_Message_1.msg` |
| `0x9f4af0` | `8D 81 95 DC FF FF`, `3D AE 00 00 00` | 9067 | 0xAE | 175 | `message/system/Ability_Message_2.msg` |

The Debug message log of session 2026-12-08 run 2 holds both files as compiled at boot (12001 and 12002 ms, `id=19`
and `id=20`): 180 and 175 labels, the counts above. 8887 follows `Skill_Message_2.msg`'s last serial (7835 + 1052 - 1).

**The splash.** Same session (Debug, mod `b8daf254`), F8 mark 12 at 3494752 ms: the maintainer's note says the NEW BOND
splash showed, a follower at rank 1 with an archetype and a party ability, and nothing was said. The fetches before it,
serials, flags and labels only (the label is from the compiled file at that position):

| ms | serial | flags | label | what it is on screen |
|---|---|---|---|---|
| 3487674 | | | | `capture follower-ranks`: ID 15 goes from 0 to 1 |
| 3487893 | 57 | 8 | `CharaName_FO12_Mor` | the follower's name |
| 3487893 | 9050 | 9 | `Abilityname_15_01_01` (position 163) | the first ability, an archetype |
| 3487893 | 9229 | 7 | `Abilitytext_15_01_01` (position 162) | its description |
| 3487893 | 9051 | 9 | `Abilityname_15_01_02` (position 164) | the second ability, a party ability |
| 3487893 | 9230 | 7 | `Abilitytext_15_01_02` (position 163) | its description |

The log's own `resolve` lines say `label=(unknown)` for the four, because the mod's serial table had no range for the
two files then. Follower ID 15 is `CharaName_FO12_Mor`'s in the rank array note, and the rank capture moved ID 15 to 1
the same moment, so `<follower>` and `<rank>` in the label match the follower and new rank. Every ability name in the
file starts with `<FOLLOWER_ICON>` (176 of 180 messages; the other four, `Abilityname_Support_01` to `_04`, name a
follower's support), so the mod drops that icon.

The label numbers run `01` to `08` for the second part, the rank range, and the first part is a follower ID of the
rank array note (1 to 5 and 7 to 15, and 22). Some ranks of a follower have no label: for example follower 02 has
none for rank 5.

**Other screens.** A scan of all 36 message logs in the session folders (every `resolve` line with a serial from 8887
to 9241) found only these four fetches: no other logged screen fetched either file, the Followers list of the
2026-12-04 sessions included.

**The 2026-12-09 replay** (Release build `a7a0ce52`) notes the splash silent again at 2268075 ms; that build had no
reader for it.

## The cursor after the notice (#2529, 2026-12-30)

The cursor with no screen name that comes some 4.9 s after the notice looks like the splash itself
starting to take input, not a second window. No line ties the cursor's address to the splash; the code and the two gaps do.

| Session | Fetches | Cursor | Gap | Count | New abilities |
|---|---|---|---|---|---|
| 2026-12-30 (mod `7315b5ee`) | 193513 ms | 198397 ms | 4884 ms | 1 | 1 |
| 2026-12-08 run 2 (control) | 3487893 ms | 3492768 ms | 4875 ms | 2 | 2 |

- **Its own cursor.** `UUIC_Common_FollowerRankUp`'s constructor (`0xf5a6c0`) makes a cursor manager at `+0x50`, which
  belongs to no `ope` choice class, hence `screen=?`. Its update (`0xf5c060`) gives that cursor input only when the state
  at `+0x3c` is 4; confirm then runs the layout's `OnRankUp` script. How it closes wasn't followed. That the cursor's rows are the abilities rests on the two counts.
- **Nothing more is fetched.** From the opening batch (serials 34, 8987 and 9166: name, ability, description) to the
  confirm at 212142 ms, after which the next scene loads, the log has no other `resolve`. The cursor at 210772 ms has the
  same manager address.
- **What the layout holds.** The setter (`0xf5ba80`, through `0xd2f930` to `0xd2f9e0`) fills
  `app::ui::FollowerRankupLayout`: the follower's name, up to three ability rows (`+0x1ff0`, stride `0x640`, each a name
  and a description), the rank, and an Archetype Tree panel (`+0x32c0`, filled by `0xabfb40`) given the class IDs the rank
  unlocks (`0xf2a730`, which leaves out royal ones, [archetype gain note](archetype-gain-paths-static.md)). The mod says
  all but the panel. `0xd2f930` hides the panel first and nothing read here shows it again, so whether and when it is on
  screen is `[NEEDS VERIFICATION]`.
- **What was heard.** The notice was said from 193544 ms, and a pad press at 196966 ms cut it (stopped at 197068 ms),
  before the splash takes input. The archetype's name is both the ability's name, said early, and the last word of its description, so the
  press may have cut the second. The repeat at 201476 ms was not cut until 212242 ms.

What the archetype's "type" the maintainer misses is stays `[NEEDS VERIFICATION]`. It may be in that panel, as a word, an
icon or a place in the tree, or it may be the cut words. Each marked node also gets an element made from the class ID
(`0xabf8f0`, through `0xefc270`), which wasn't followed. The mod says nothing new until a screenshot settles it.

## What the mod does with it

`src/Metaphor.Features.Menus/FollowerRankUpNotice.cs`: an ability name with `flags=9` opens or continues the splash
for its label's follower and rank, a description with `flags=7` fills its ability, and each says the whole splash so
far through the menus' speech, interrupting the last. The follower's name is said when the name fetched in the batch
belongs to the label's follower.

## Not established `[NEEDS VERIFICATION]`

- What the header says above rank 1: it is drawn by the layout, not fetched. The mod says "Rank up".
- Whether a rank with no ability label (follower 02 rank 5, for example) shows the splash at all, and what it fetches.
  The mod says nothing for it.
- Whether the fetches always come in this order and within 150 ms; one splash is logged.
- Whether any screen not yet logged (a follower's detail page, say) fetches ability names with `flags=9` and
  descriptions with `flags=7`.

## Steps

1. Message log of a Debug session: `grep ' ms resolve ' message-log.txt` and keep serials 8887 to 9241; read the
   batch at the F8 mark.
2. The compiled files: the source dumped under the `compile ... Ability_Message_1.msg` and `_2.msg` lines; count the
   `@` labels up to the next `compile` line, and read the labels at positions 162 to 164.
3. The range tests: `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes <exe> 0x27b1a98 0x1a0`
   for the table entries, `--bytes <exe> 0x2122d60 0x30` for the path, `--bytes <exe> 0x9f4ae0 0x20` for both tests.
4. #2529: Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-30: `vtable 0x2252508` and
   `vtable 0x21c00f8` (the layout's), then `decompile` on `0xf5a550`, `0xf5a6c0`, `0xf5c060`, `0xf5ba80`, `0xd2f930`,
   `0xd2f9e0`, `0xd305b0`, `0xabfb40`, `0xabf8f0` and `0xf2a730`. The addresses lie
   between ones other findings place in `.ecode`. In the message log, the `resolve` and cursor lines from 193513 to
   212143 ms.

## By-ear checks

With `speech.followerRankUp` on (the default) and `speech.repeatRow` on, on a save before a bond scene:

1. Finish a bond scene that starts a bond (rank 1). As the splash opens, hear "New bond", the follower's name, "rank
   1", "New ability", then each ability's name and description, in the screen's order.
2. While the splash is up, press X: the same line again.
3. Finish a bond scene that ranks a follower up past 1 with a new ability: hear "Rank up", the name, the rank and the
   abilities. Note what the header on screen says.
4. A rank-up with no new ability, if one comes: note whether a splash shows and whether anything is said.
5. Open Followers and a follower's details: nothing from this feature is said.
