# Engage presses within about 415 units of a field enemy nearly always start a battle in the logs

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** [`action-default-pad-masks-by-log-2026-12-01c.md`](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md),
  [`action-default-keys-by-log-2026-12-01c.md`](../raw-sources/action-default-keys-by-log-2026-12-01c.md); builds on
  [`field-kill-rewards-and-strike-battle-start-logged.md`](field-kill-rewards-and-strike-battle-start-logged.md)
- **Functions:** none

For #1583. In the eight Debug sessions of 2026-11-29 to 2026-12-01e, all 11 presses of the pad's Y (game mask `0x1000`)
made within 600 ms of a `capture zone` line putting an enemy under 1500 units away were followed within 3 s by a battle
start (`BattleCutInWipeLayout` 906 or 907), at 103 to 415 units. No such press missed. Most of these followed a field
strike, which may itself have started the battle, and the one start with no strike seen was at 103 units, so this does
not show the engage range; it only puts 400 units inside every logged start. The range, and whether the enemy must be
in front, are [NEEDS VERIFICATION]. The mod's Squad Battle cue takes 400 units as a guessed default
(`limits.field.squadBattleReach`).

## Evidence

The `dist=` of the last `capture zone` line before each press (the distance from the logged enemy's sight-zone origin
to the player, read every 255 ms or so, so it may lag a running player by up to that):

| Session | Press (ms) | Distance | Battle start |
| --- | --- | --- | --- |
| 2026-11-29 | 3977624 | 283 | yes |
| 2026-11-30b | 3884675 | 346 | yes |
| 2026-12-01 | 165580 | 210 | yes |
| 2026-12-01b | 83309 | 362 | yes |
| 2026-12-01c | 1105879 | 103 | yes (907; no strike seen) |
| 2026-12-01c | 2267644 | 299 | yes |
| 2026-12-01c | 3888434 | 219 | yes |
| 2026-12-01d | 2679449 | 274 | yes |
| 2026-12-01d | 3770620 | 415 | yes |
| 2026-12-01e | 1012803 | 140 | yes |
| 2026-12-01e | 1508129 | 142 | yes |

- **Which press.** Y is `0x1000` in the game's pad mask; only action 49 has both Y and a key of its own, `V` (actions
  10, 11, 25, 40, 43, 59, 61 and 77 share Y with F, X, T or E), so the keyboard engage is likely `V`.
  [NEEDS VERIFICATION]: no keyboard engage is logged.
- **Stun.** Most of these starts followed field strikes; the 12-01c 907 start at 1106994 ms had no strike before it,
  so an unstunned enemy can be engaged, as the maintainer said on #1583.
- **Later misses.** On 2026-12-04 (`2026-12-04b/run2`, map 372) a press at 1418284 ms, the last line 162 units away,
  started nothing, and the next, 969 ms later, did. On 2026-12-08 (`run2`, map 138) four presses with that distance at
  472 to 676 started nothing, and a fifth, at 615, did, so distance alone doesn't explain them. A battle start is
  credited to the last press before it. The game was handed all six. Why the five failed is [NEEDS VERIFICATION].
- **What unlocks the engage** isn't found:
  [`field-squad-battle-unlock-not-found.md`](field-squad-battle-unlock-not-found.md).
- **Only one enemy per line.** `capture zone` logs the enemy whose zone the mod tracks, which may not be the one
  engaged. [NEEDS VERIFICATION]

## Steps

1. Debug builds of the mod from `main` as of each session's date (the logs don't record the commit), on the game
   build above, with an Xbox pad; sessions `session-2026-11-29` to `session-2026-12-01e` under `%USERPROFILE%\Documents\MetaphorSessions\` (not committed).
2. In each `message-log.txt`, for every `input pad0 buttons=0x1000` line, take the last `capture zone ... dist=` line
   before it; keep presses where that line is under 600 ms old and under 1500 units.
3. Mark a press a battle start when a `BattleCutInWipeLayout` line with `anim=906` or `anim=907` follows within 3000
   ms. An awk script doing steps 2 and 3 gave the table above.
