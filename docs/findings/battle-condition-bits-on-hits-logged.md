# A unit's condition word already holds a hit's new bit when the hit's popup is made; the row's bits aren't "inflicted"

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`enemy-stun-break-and-battle-condition-static.md`](enemy-stun-break-and-battle-condition-static.md) and
  [`battle-enemy-record-table-id-and-start-stun.md`](battle-enemy-record-table-id-and-start-stun.md)
- **Functions:** none

For #164. When `BattleHitResult` runs, the hit unit's condition word (record `+0x1c`, `unitCond=` in the log) already
holds a bit the hit gave: so a change in that word between two sightings of a unit marks a new condition. The hit row's
own bits (`+0xC`, `cond=`) are not simply the conditions inflicted: an enemy's `0x40000` (the start stun) showed in the
row on the hit after which the unit's word lost it. Which bit is poison or any other ailment was not seen: no logged run
with these fields used an ailment `[NEEDS VERIFICATION]`. Confidence: medium (one party-member hit; three row hits).

Later read (2026-12-09): the row's `+0xC` is the conditions a hit takes off, and `+0x8` the ones it gives
([`battle-hit-row-inflicted-and-removed-conditions-static.md`](battle-hit-row-inflicted-and-removed-conditions-static.md)).
So the party member's `cond=0x20000` was most likely that bit being cleared, and "already holds a bit the hit gave" is
unproven.

## Evidence

From the maintainer's Debug sessions of 2026-11-24, 2026-11-29 and 2026-11-30, whose `BattleHitResult` lines log `cond=`
and `unitCond=` (grepped, not read whole; logs are kept outside the repository):

- **New bit already set.** 2026-11-24: after an enemy's skill (move banner kind 0, id 346), a party member's hit logged
  `cond=0x20000 unitCond=0x20000`; its earlier hits that battle logged `unitCond=0x0`. The same skill later gave no bit.
- **The row's stun bit.** 2026-11-29 and 2026-11-30: each enemy's first hits logged `unitCond=0x40000` (the start stun).
  One hit per battle logged `cond=0x40000`, followed by situation banner kind 2 id 214; that enemy's next hit logged
  `unitCond=0x0`, while the other enemies kept `0x40000`.
- **No ailment.** No hit in the three sessions logged a bit other than `0x20000` and `0x40000`.

## Steps

1. A Debug build of the mod whose `BattleHitResultHook` logs `cond=` and `unitCond=` (src/Metaphor.Hooks/BattleHooks.cs),
   game build above; play battles with the hit lines on.
2. `grep "BattleHitResult" message-log.txt` and `grep "kind=[012] id"` in each session folder; pair each hit's
   `record=`, `cond=` and `unitCond=` with the banners before it, in time order.
