# No evidenced field gives the enemies' left-to-right screen order yet; the list order is not it

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (by ear, the 2026-12-03 evening session on #1447); and opening the shipped executable in a disassembler as-is,
  accepting that protected parts may be unreadable (the earlier notes this builds on)
- **Sources:** none, see Steps; builds on
  [`battle-enemy-list-order-and-update-hook-static.md`](battle-enemy-list-order-and-update-hook-static.md),
  [`battle-enemy-list-maps-hits-to-slots-static.md`](battle-enemy-list-maps-hits-to-slots-static.md) and
  [`battle-target-cursor-index-static.md`](battle-target-cursor-index-static.md)
- **Functions:** none

Update 2026-12-05: step 3 found a world X on the unit for one 3-enemy fight, and the mod sorts by it behind
`battleScreenOrder` ([`battle-enemy-screen-x-on-the-unit.md`](battle-enemy-screen-x-on-the-unit.md)); step 4 is still
open.

For #1447. With `battleEnemyList` on, every enemy number the mod says ("N of M" on the target cursor and the K/J keys,
the hit lines' "First enemy", the affinity lines) is the enemy's index in the battle package's enemy list, which is
the encounter record's slot order; with it off, the hit lines number enemies in the order they were first hit. By ear that order is not left to right: in a three-enemy fight the middle enemy said "1 of 3". No field read
so far holds a screen position or a formation slot, so the on-screen order is `[NEEDS VERIFICATION]` and nothing is
built yet.

## Evidence

- **The list order.** List index `i` is the `i`-th non-zero enemy id of the encounter record
  ([order note](battle-enemy-list-order-and-update-hook-static.md)). The records it walks (`+0x0` flags, `+0x8` six ids,
  `+0x14`–`+0x1b`) have no per-slot coordinates, and the unit-creating function stores a serial, not a slot, so
  placement comes from elsewhere `[NEEDS VERIFICATION]`.
- **The by-ear point.** #1447's body (2026-12-03 evening, Debug build of `c793b913`, this game build): three enemies,
  the cursor starts on the middle one, and it said "1 of 3". So list index 0 stood in the middle in that encounter. One
  encounter only: which of indices 1 and 2 is left, and whether the placement is fixed per enemy count, are
  `[NEEDS VERIFICATION]`.
- **The cursor index.** The target line maps the cursor's slot straight to the list index
  (`BattleTargetSlot.EnemyIndex`); the slot is a cursor mesh index, one per target position, and that mesh `i` is list
  enemy `i` is itself a guess ([cursor note](battle-target-cursor-index-static.md)). It gives no left-to-right order
  of its own.
- **Unread leads.** The enemy's `btl::Unit` (`[[node+0x28]+0x30]`, record at its `+0x8`) holds a
  `gfw::SmartPointer<gfw::Actor>` at `+0x10` ([list note](battle-enemy-list-maps-hits-to-slots-static.md)); with the
  smart pointer's object at its `+0x18`, the actor would be `[unit+0x28]`. The actor's fields are unread. An actor
  would hold a world position `[NEEDS VERIFICATION]`; its X against the camera would give the order.

## Steps

What settles it, in one Debug session with the
[inspector](../contributors/how-to/inspect-the-running-game.md) on and all testing features on. `P` is the
`package=0x…` the message log writes when the fight's enemy list is taken; each `enemy index=i record=0x…` line follows.

1. Start a fight with three enemies (the 2026-12-03 one if it can be found again). Before acting, for list node `n`
   (`n` times `0x0` after `P+0x130`; none for the first):
   - `follow <P+0x130> [0x0 ...] 0x28 0x30 0x8 0x0` must equal the log's `record=` for index `n`; if not, stop and
     note it.
   - `follow <P+0x130> [0x0 ...] 0x28 0x30 0x28 0x0` gives the actor; `rtti` it and expect an actor class. If it
     isn't one, try `... 0x28 0x30 0x10 0x0` and note both classes.
   - `read` 0x200 bytes of the actor, and of the unit itself (`... 0x28 0x30 0x0`).
2. Move the target cursor fully left, then right one enemy at a time, noting by ear the "N of 3" each says. That gives
   list index for left, middle and right.
3. Offline, diff the three dumps for a float (likely a triple, x y z) whose order across the three matches step 2's
   left, middle, right, and for a small integer that does the same (a formation slot). Note offsets and values.
4. Repeat steps 1–3 in a fight with two enemies and one with four or five, so the rule is checked on more than one
   count. If no field fits, step 2's per-count orders are the fallback mapping.

Post the dumps' matching offsets and step 2's orders on #1447. Building on them: sort the list once where it is taken
(`BattleEnemyList`) so every "N of M" follows it, but keep the original order for the cursor slot, since the target
line maps the slot by list index.
