# The prompt bar's per-screen prompts are rows of three `guide_out` tables: a set, a `System_Guide_` label, actions

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`action-default-keys-by-log-2026-12-01c.md`](../raw-sources/action-default-keys-by-log-2026-12-01c.md),
  [`action-default-pad-masks-by-log-2026-12-01c.md`](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md),
  [`button-prompt-guide-bar-static.md`](button-prompt-guide-bar-static.md),
  [`message-serials-from-file-positions.md`](message-serials-from-file-positions.md)
- **Functions:** none

For #1029 and #1417 (tracker #1619, item 6). `COMMON/init/data/guide_out.bin`, `guide_out_input_action.bin` and
`guide_out_pad.bin` hold the prompt bar's contents per guide set: 597 rows of (set, guide ID, `System_Guide_` label,
two pad icons, two flags), the same 597 rows' (set, guide ID, action, second action), and 27 rows of pad icon to pad
masks. The highest set is 162, which fits `InputGuide`'s 163 tables in
[`button-prompt-guide-bar-static.md`](button-prompt-guide-bar-static.md) `[NEEDS VERIFICATION]`. No set is named:
the exe holds no `GUIDESET` names and `guide_GUIDESET_TYPE.bin` is 4 bytes. So a set is matched to a screen by its
prompts, and each match below is `[NEEDS VERIFICATION]` by ear unless noted. A menu screen's set is also
returned by its class, read for #1761: [`guide-set-by-screen-class-static.md`](guide-set-by-screen-class-static.md)
confirms 12 as Party. The screen keys (`GamePrompts.cs`) take
the field's, battle's and dialogue's keys from here.

## Evidence

**Layout.** Each file starts with a `u16` of unknown use (`0x20a8`, `0x12aa`, `0x0110`) and a `u16` field count (7, 4,
5). Then come `(u16 offset, u16 length)` pairs, one per field of every row, each offset the previous one's end; the
first pair whose offset breaks that run is the data's start. A 4-byte field is an `int`, any other a NUL-padded name.
`guide_out` has 4179 fields (597 × 7), `guide_out_input_action` 2388 (597 × 4) and `guide_out_pad` 135 (27 × 5). The
two 597-row tables agree on set and guide ID in every row.

**Rows.** In `guide_out`, the label is a `System_Message.msg` label (a few are `CommandBattle_` or `System_Dummy`),
and guide ID *n* is `System_Guide_` *n*+1 throughout. Its fourth field is a pad icon: `guide_out_pad` maps icon 3 to
`0x8000` (X), 4 to `0x1000` (Y), 16 to `0x0100` (LT), 19 to `0x0001` (View), the buttons of actions 78, 77, 83 and 85
in the pad-mask source, which those rows hold. The sixth field is 1 or 2; `System_Dummy` rows are always 2, but so
are some worded rows (Log, Gallica, Fae Sight in set 75), so what it means is `[NEEDS VERIFICATION]`. A label's serial is 1142 plus its position in the file, as in
[`message-serials-from-file-positions.md`](message-serials-from-file-positions.md): `System_Guide_01` is 1142.

**Sets matched to chapter 1's screens** (action: default key, from the default-keys source):

| Set | Screen | Prompts in table order | How matched |
|---|---|---|---|
| 75 | field (town) | Map 34, wordless 67 (E, pad A), Menu 68, Save 63, Log 18, Royal Virtues 56, Gallica 61, Travellers' Voices 57, Fae Sight 62, Requests 51, Follower 58, Memorandum 64, Blade-riding 50, Popularity Ranking 60 | only set with Map, Save and Fae Sight together |
| 76 | field (dungeon) | Map 73, wordless 70 (E, pad A), Menu 71, Attack 45 (Space), Sheathe 46, Lock On 48, … | as 75 plus Attack and Lock On |
| 45 | battle | the wheel's 77, 78, 4, 5, 81 to 86, 91, 92; `CommandBattle_CommandText_08` (Formation) on 90+89; `CommandBattle_CommandName_13` (Target) on 87+88 | only set with the wheel's actions |
| 40, 123 | message window | both: Auto 25 (X), Log 18 (B); 40 starts with `System_Guide_42` "Skip" on 4 (Space), then also Skip 26 (F), Memorandum 27, Normal Speed and Fast-Forward 24; 123 also Confirm, Back, Menu 6 | Auto, Log and Skip |
| 21 | a settings page | Confirm, Test 4, Back, Default 6 (Tab), Max 65, Min 66 | Default on 6 matches Tab's Restore Defaults by ear 2026-12-04 (#1565) |
| 31 | the points screens (level-up, Status) | Confirm 4, Back 5, Allocate Points 2+3 (pad icon 7: D-pad right and left), Reset Stats 5 | only set with either; "Allocate Points" and, once a point is in, "Reset Stats" are drawn on the level-up screen (2026-12-15 recording) |
| 12 | likely Party | Details 11, Back, Change Party 4, Formation 8+9, Tactics 17 | Change Party; set 8 is the other candidate |

So in the field, E (action 67 or 70, the only pad-A action in both field sets) is the likely talk or check, not
Space, which set 76 gives to Attack. The screen keys say the wordless action first, then set 75's rows in order;
in a dungeon set 76's own actions (70, 73, 71) hold the same default keys, so only a rebinding of those would be said
wrong there. Set 40's Space row is worded "Skip" (a whole line, likely), which the screen keys still call Next line
`[NEEDS VERIFICATION]`. The field's Travellers' Voices (N) is the mod's Nearby key, a known overlap (#1575). Formation and Target are 89/90 and 87/88, which the wheel's line already uses.
Sets 46 to 48 label action 82 "Yield Turn" where the battle wheel has 82 as Item `[NEEDS VERIFICATION]`.

**Not matched.** The main menu (`COMMON/ui/bin/camp_top_guide.bin` is 162 floats, layout only), the shop, the travel
map (sets 96 and 98 are map screens: Zoom, Rapid Movement, Location; Toggle Roads) and the name entry (sets 136 to
139 hold only Confirm or Next). Their keys stay derived and `[NEEDS VERIFICATION]`.

## The Party warning box (#1417)

The 2026-12-04 session's message log (local, not committed) shows the box opening at 1461530 ms with the Party list's
cursor at index 1, a member in a party slot (`party-row index=1 … front row` at 1452413). That list opened with
`MainMenu_Party_18` (1450), the change-party prompt. No serial from 1440 to 1449 is resolved anywhere in the log. The
`MainMenu_Party_` warnings and their serials: `_06` 1440 (Gallica can't be added), `_07` 1441 (the protagonist can't be
removed), `_08` 1442 (guests), `_09` 1443 (party full), `_10` 1444 (Gallica), `_17` 1449 (that character can't be
removed). A slotted member who is neither the protagonist nor Gallica leaves `_08` and `_17` as the fits; which one,
and why that member can't be removed, is `[NEEDS VERIFICATION]`. In the box's manager dump, look for the `int`s 1442
(`0x5a2`) and 1449 (`0x5a9`), then 1440 to 1444.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk` with the seven
   `COMMON/init/data/guide_*.bin` files, `EN/message/system/System_Message.msg` and
   `EN/message/system/CommandBattle_Message.msg`, `--out extracted/guide` (this repository at the commit that adds
   this note).
2. A Python 3 standard-library script (not committed) walked the offset pairs as above, printed each set's rows with
   their labels and actions, and counted `System_Message.msg`'s labels (790, as the serials finding has).
3. The 2026-12-04 session's `message-log.txt`, grep for `CommonWarningChoiceWithLayout`, `StatusCharaSelChoice`,
   `party-row` and `MainMenu_Party_`.
