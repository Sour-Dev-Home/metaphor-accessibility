# A follower's node in the follower manager's map holds an int at `+0x18` that is 7 for every named follower late in the game and 0 early

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory (a Debug build's playthrough probe and message
  log, read only)
- **Sources:** [`metaphor-010-templates-follower-id-2026-12-03.md`](../raw-sources/metaphor-010-templates-follower-id-2026-12-03.md),
  [`follower-availability-and-shop-stock-static.md`](follower-availability-and-shop-stock-static.md),
  [`follower-rank-array-by-follower-id.md`](follower-rank-array-by-follower-id.md)
- **Functions:** none

For #196. In the map at `F+0x60` (`F = [base+0x2ee73f0]`, one node per follower ID 1 to 22), the `int` at node `+0x18`
was 7 in two month 10 saves for the 15 IDs the follower enum names (the 14 Followers rows plus the prince, 22), and 0 for
IDs 6 and 16 to 21, which the enum leaves unnamed. It was 0 for all 22 in a month 6 save and in a new game. That fits
"this follower has joined" and "the story is past some point" alike: no logged save had some named followers joined and
others not, so its meaning is `[NEEDS VERIFICATION]`. Absence isn't shown either: no follower was away in the logged
saves.

## Evidence

By-ear session 2026-12-05 15.17.55, Debug, main `8ae05fd0` (with PR #1642's probe), playthrough probes opted in, on
the build above. `trail` times are `trail.txt`'s `ms`; the others are the report-log and transcript clock, about
257 640 400 ms behind.

- A month 10, day 12, level 60 save (slot 8) loaded (transcript 879 166 ms, the load prompt). The Followers list
  (`CooperationMenuChoice`) opened at report-log 955 988 ms with `count=14`, after fetching 14 name labels. By the
  label-to-ID table of the [rank note](follower-rank-array-by-follower-id.md), its rows are IDs 1 to 5 and 7 to 15.
- The probe's `followers list` line at trail 258 596 390 read `mapOffset 0x60`, `count 22`. Node `+0x18` (bytes `+0x18`
  to `+0x1b`, little-endian) was `07000000` for IDs 1 to 5, 7 to 15 and 22, and `00000000` for IDs 6 and 16 to 21. For
  every ID but 15 the other bytes from `+0x14` to `+0x33` were the same across nodes, values that change together over
  time (`+0x14`, `+0x1c`, `+0x24`) or constant (`+0x20` `ffffffff`, `+0x28` `ffff`, `+0x2c` 0).
- ID 15's node differs at `+0x14` (1), `+0x20`, `+0x28` and `+0x2c`, which vary between reads; `+0x14` was 1 in every
  save, a new game too. ID 11 also had `+0x14` = 1 in the month 6 save, and IDs 11 and 14 in the 17.19.15 session, with
  `+0x18` 0. These read as field layout, not joined state `[NEEDS VERIFICATION]`.
- A second save of the same day (slot 9) loaded (transcript 1 076 382 ms): the change lines at trail 258 719 343 kept
  `+0x18` at 7 for the same 15 IDs.
- A new game started (transcript 1 565 832 ms). `+0x18` stayed 7 through its first scenes and went to 0 for all 15 at
  trail 259 306 828, a map change.
- The month 6, day 2, level 1 save loaded (transcript 514 256 ms): the first read after it (trail 258 156 765) had
  `+0x18` 0 for all 22. The Followers list wasn't opened in that save.
- The 2026-12-03 rank capture ([rank note](follower-rank-array-by-follower-id.md)) had a rank above 0 (6, 7 or 8) for the
  same 15 IDs, the prince's 8 included. That capture's save isn't pinned as this one, so whether `+0x18` follows the rank
  isn't shown.

Change lines go missing after a load: the trail keeps 64 pending events from other threads and drops the rest
(`FieldTrail`), and a load's quest-flag burst fills it. That hid the 0 to 7 lines of the first month 10 load here (trail
258 521 984), and every node but ID 15's after the month 10 load in session 17.19.15 (mod `3f362401`, trail
266 279 265), which never opened the Followers list. The `followers list` line, raised on opening the list, came through.

## What would settle it

A save in which some named followers have joined and others haven't (mid chapter 1 to 3), with the Followers list
opened and each row read: `+0x18` 7 for exactly the listed IDs means joined. For absence, a save where the Followers
screen shows a follower as away, with the list opened there.

## Steps

1. Build Debug and run `pwsh scripts/dev/session.ps1 run -OptIn playthrough-probes` (PR #1642's `FollowerProbes`).
2. Load a save, open main menu, then Followers.
3. In the session folder, find the `"why":"followers"` line in `trail.txt` and read each `f<id>` value: byte `n` of the
   hex string is node `+0x14 + n`. Compare against the `resolve ... flags=8` name labels the message log shows at the
   list's opening, mapped to IDs by `FollowerRanks`.
4. Start a new game, or load an early save, and read the `"why":"follower"` change lines for `+0x18`.
