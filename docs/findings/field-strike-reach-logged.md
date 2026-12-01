# A field strike lands on an enemy within about 400 units and 0.4 rad of the character's facing

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`field-enemy-strikes-and-notice-static.md`](field-enemy-strikes-and-notice-static.md)
- **Functions:** none

For #186. Every field strike of the player's logged on 2026-11-30 and 2026-12-01 landed on an enemy at most 401.9
units away on the ground and, past 200 units, at most 0.375 rad (about 21°) either side of the character's facing,
measured on the first read after the HP drop. The one attack press logged with an enemy farther off, at about 680
units, missed. The mod's strike-in-reach cue (`StrikeReach`) takes 400 units and 0.4 rad as the reach. The game's own
reach test isn't found, so where the real edge lies between about 400 and 680 units is [NEEDS VERIFICATION].

## Evidence

The Debug build's `field strike` lines (`FieldStrikes`): `distance` is the ground distance from the player to the
enemy and `bearing` the angle from the character's facing (`Nearby.Measure`, left positive), both read up to 100 ms after
the HP dropped. Only the player's own strikes are listed: on 2026-12-01 the drops marked `said=strike`; on 2026-11-30,
before `attackAgo` was logged, the drops within 250 ms of a logged attack press and the first drop of an enemy that
then took more. The other drops say nothing about reach: chain hits from an exploding enemy (#1154), 513 to 2095
units away and 0.95 s or more after the press, and three on 2026-12-01 that no attack accounts for (`said=none`, 34 s
after the last press).

| Session | Time (ms) | Distance | Bearing (rad) | Stunned |
| --- | --- | --- | --- | --- |
| 2026-11-30b | 3155710 | 281.7 | -0.223 | no |
| 2026-11-30b | 3190651 | 341.6 | -0.165 | no |
| 2026-11-30b | 3880450 | 401.9 | -0.141 | no |
| 2026-11-30b | 3880993 | 398.5 | -0.182 | no |
| 2026-11-30b | 3881649 | 360.5 | -0.254 | no |
| 2026-11-30b | 3882524 | 154.5 | -0.873 | yes |
| 2026-12-01 | 162253 | 328.3 | -0.271 | no |
| 2026-12-01 | 162690 | 339.3 | 0.337 | no |
| 2026-12-01 | 163342 | 234.6 | -0.375 | no |
| 2026-12-01 | 164003 | 134.5 | 0.681 | yes |
| 2026-12-01 | 798764 | 201.0 | -0.285 | no |
| 2026-12-01 | 871049 | 142.1 | 0.329 | no |

The two wide bearings are at 134 and 155 units, where a small sideways step turns the angle a lot, and on a stunned
enemy. All strikes were level (`heightDiff` 0).

The miss: on 2026-12-01 at 870082 ms the pad logged `buttons=0x8000` (the field attack) while the nearest enemy stood
still at (1803.9, -3758.5); the capture-zone lines for it put the player 869 units away at 869886 ms and 626 at
870136 ms (the enemy-AI line at 870375 ms agrees, 517 against the capture zone's 517.02 at 870387 ms), so about 680
units at the press. No HP drop followed within 500 ms (Step 3). The next press, at 870782 ms with the enemy between 393 (870581 ms) and 217 units away
(the capture-zone line at 870888 ms, whose origin is that enemy's position), struck at 871049 ms.

The distances are read after the swing, not at the press: in the first strike of 2026-11-30 (press at 3155468 ms,
strike read at 3155710 ms) the enemy stood still (the capture zone's origin is its position) while the gap closed from
539 units 117 ms before the press to 281.7 at the read, about 720 units a second, so about 450 at the press. So the
real edge is likely past 400 units, below the miss at about 680. [NEEDS VERIFICATION]: no press was logged between
450 and 680 units. Nor was any press logged with an enemy inside 400 units that missed, so that every enemy inside the
cue's reach can be struck is [NEEDS VERIFICATION] too.

Not seen: a strike on an enemy above or below the player, or a press with an enemy in range behind or beside the
character.

## Steps

1. A Debug build of the mod at the commit that added `attackAgo` to the `field strike` line (#1154), on the game build
   above, with an Xbox pad; sessions `session-2026-11-30b` and `session-2026-12-01` under
   `%USERPROFILE%\Documents\MetaphorSessions\` (not committed).
2. In each session's `message-log.txt`: `grep "field strike"` for the strikes, `grep "buttons=0x8000"` for the attack
   presses, and the `capture zone` and `field enemy ai` lines in the 1.2 s before each press for the enemy's distance.
3. A press is a miss when no `field strike` is read within 500 ms of it and an enemy is logged near: the logged swings
   landed 46 to 329 ms after their press (3880404 to 3880450 ms; `attackAgo=329ms` at 798764 ms), so the strike 967 ms
   after the press at 870082 ms belongs to the second press at 870782 ms. The other presses without a strike came
   during a swing already landing, or with no enemy near (menus).
4. The strike at 3190651 ms on 2026-11-30 has no pad press logged before it (only keyboard reads); it is listed as the
   first drop of an enemy that then took more, so its press isn't reproducible from these logs.
