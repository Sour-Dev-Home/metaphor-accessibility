# A follower's rank is the int at `G+0x24674 + id × 4`, indexed by the community's follower ID

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (a Debug build's capture probe and message log, read only)
- **Sources:** [`metaphor-010-templates-follower-id-2026-12-03.md`](../raw-sources/metaphor-010-templates-follower-id-2026-12-03.md),
  [`money-follower-rank-and-shop-static.md`](money-follower-rank-and-shop-static.md)
- **Functions:** none

For #199. The rank array the [money note](money-follower-rank-and-shop-static.md) pinned statically holds the rank the
Followers screen shows, at index `FollowerID` of the 010 templates' enum (Gallica 1, Eupha 7, More 15, the prince 22).
A Followers row is matched to its ID by the `CharaName.msg` label the list fetches for it.

## Evidence

The by-ear session of 2026-12-03 (evening), Debug, main `c793b913`, on the build above:

- The capture probe (`CaptureProbes`, `G+0x24674`, 23 ints) logged `follower-ranks
  0,8,8,8,8,8,0,6,6,8,8,7,8,8,8,8,0,0,0,0,0,0,8` at 3 592 538 ms, and nothing different before the Followers list.
- The list opened at 3 807 344 ms and fetched 14 name and archetype pairs, top first: `CharaName_PC11_Gallica`,
  `PC02_Stroll`, `PC03_Hulkenberg`, `PC04_Haizame`, `PC05_Junus`, `PC06_Eupha`, `PC08_Basilio`, `PC13_Neueirus`,
  `FO01_Maria`, `FO02_Cathelina`, `FO04_Aronzo`, `FO07_Bardon`, `FO05_Bergitta`, `FO12_Mor`.
- The maintainer read Gallica at rank 8 on the screen (mark 25, 3 812 371 ms, cursor on row 0) and Eupha at rank 6
  (mark 26, 3 846 377 ms, cursor on row 5 since 3 844 451 ms).
- The enum gives Gallica 1 and Eupha 7: entries 1 and 7 of the capture are 8 and 6. ID 6 is unnamed in the enum and
  0 in the capture; the 15 nonzero entries are the enum's 15 IDs, the prince's (22) being the one with no row.

The other 12 followers' ranks weren't read off the screen, so the rest of the mapping rests on the enum alone
`[NEEDS VERIFICATION]` by ear. The two read values rule out plain row order (row 5 as ID 6, rank 0), but not row order
with ID 6 skipped, which gives the same IDs here; the mod keys rows by their name label, so a list that hides a follower
or reorders them still finds the right rank. No listed follower was at rank 0; such a row
fetches serial 9276 in place of a name
([note](followers-list-draws-every-row-and-unmet-rows-static.md)).

## Steps

1. In the mod folder's `message-log.txt` of that session: `grep -n "capture follower-ranks"` (5 lines; the two
   nonzero ones match), then `grep -n "CooperationMenuChoice"` and the `resolve` records between `serial=1451`
   (`MainMenu_Follower_01`) and the first cursor.
2. In its `report-log.txt`: `grep -n "mark number=2[56]"`, then the cursor `index=` at each mark's time in the message
   log.
3. The enum: `gh api repos/DeathChaos25/metaphor-010-templates/contents/metaphor_enums.bt?ref=cfccaa2f…`, line 4256.
