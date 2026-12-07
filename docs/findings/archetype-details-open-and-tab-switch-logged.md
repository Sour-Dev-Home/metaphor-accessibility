# Archetype details fetches System_Class_Detail only as it opens, and the tree's list jumps landed only after the mod stopped moving

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`result-class-detail-owner-static.md`](result-class-detail-owner-static.md),
  [`archetype-details-tabs-static.md`](archetype-details-tabs-static.md) and
  [`archetype-tree-cursor-jump-static.md`](archetype-tree-cursor-jump-static.md)
- **Functions:** none

For #219 and #1728, from by-ear run 6 (2026-12-07, a Debug build with #1735; the logs don't name its commit).

## Archetype details

- **Opening.** Each time the camp's details view opened (from Status, for the protagonist), the game fetched
  `System_General_05` to `_09`, `System_Guide_94` and `System_Class_Detail` (flags 8), then `MainMenu_Skill_06`, `_08`,
  `_07` (flags 6) and the archetype's class name (flags 9), then a new cursor manager's first input. No member name was
  fetched for the protagonist. The 2026-12-01 new-skill view fetched the same opening labels
  ([raw source](../raw-sources/new-skill-view-message-log-2026-12-01.md)), plus the member's name.
- **Switching.** Five RB presses (pad `0x0800`) cycled three managers (8, 4 and 5 rows) in a fixed order and back.
  Three of the five switches fetched the three tab names and the class name again; none fetched `System_Class_Detail`.
  So that label marks an opening and the tab names don't.
- **Tab names.** By eye, the third manager was Synthesis; the first was Archetype (it had the opening's rows). That
  fits the setup's kinds 0, 2, 1 if a kind's label is `MainMenu_Skill_06` plus the kind: Archetype, Inherited,
  Synthesis. The second tab being Inherited is `[NEEDS VERIFICATION]` by ear.
- **No owner.** The view's tab index (`+0x1738`) can't be read: the tabbed getter that hands out its managers is
  byte-identical at `0xd976f0`, `0xd9e030` and `0xe4df10` (Ghidra `disasm`, 2026-12-07), so no signature matches it
  once, and the screen-class hook never sees the owner.

## The Archetype Tree's list

- The tree's frame hook ran about every 5 ms (200 frames a second): 30 frames took about 150 ms.
- Every step of #1735 logged `missed <id> after 30 frames`, with the node it left still under the cursor, and the
  game's focus of the target (its class name fetch, flags 10) came 100 to 200 ms after the miss, once the list stopped
  moving. The move holds off the snap ([cursor note](archetype-tree-cursor-jump-static.md)), so moving every frame kept
  the cursor from landing.
- A studied node fetched `System_Academy_24`, a node with requirements `System_Academy_02` and the archetypes it needs;
  one node (a base archetype) fetched neither. What that third case means is `[NEEDS VERIFICATION]`.

## Steps

In the session folder's `message-log.txt` and `speech-timing.txt`:

1. `grep -n "System_Class_Detail\|label=System_Guide_94"` gives the openings' times; `grep "pad0 buttons=0x0800"`
   the RB presses; neither press time has the label.
2. Between 323 700 and 386 100 ms, keep the `cursor mgr=` and `MainMenu_Skill` lines: each manager's count and order.
3. Between 194 000 and 231 000 ms, the `resolve` lines with flags 10, 9 and 7 against the `archetype tree:` lines in
   `report-log.txt` and the queued lines in `speech-timing.txt`.
