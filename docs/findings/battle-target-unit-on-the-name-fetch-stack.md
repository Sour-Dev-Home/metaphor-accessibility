# The target's name fetch carries no unit; the enemy record on its stack is the candidate target

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`battle-target-name-fetch-logged.md`](battle-target-name-fetch-logged.md),
  [`battle-target-cursor-index-static.md`](battle-target-cursor-index-static.md) and
  [`battle-banner-enemy-name-serials-static.md`](battle-banner-enemy-name-serials-static.md)
- **Functions:**
  - GetMessageBySerial | 0x9e3d30 | .ecode | Messages and Text | hooked | Fetches a message by a pointer to its serial; the hook now also searches its own stack for enemy records. | src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/NameLookupListeners.cs
  - EnemyNameSerialStub | 0xa01b10 | .ecode | Battle | known only | Jump stub into `.text1` (`0xa8b0f70`): an enemy id's name serial, from a pointer to the id. | finding
  - EnemyNameMessage | 0xefc490 | .ecode | Battle | known only | Takes a pointer to an enemy id and a second pointer, gets the id's name serial and fetches that message. | finding

For #253. Every enemy-name fetch the analysed code makes is handed an enemy **id** (one per kind) copied to the
stack, not the unit, so the fetch can't tell two same-named enemies apart, and the code that moves the battle target is
in `.text1`, which isn't read. Which unit is targeted is not pinned statically. The mod's candidate: the battle enemy
record nearest on the stack of the thread making the target's name fetch, which the game's caller may hold in a saved
register or a local. That it is the target is `[NEEDS VERIFICATION]` by ear.

## Evidence

- **The name helper.** Of `GetMessageBySerial`'s (`0x9e3d30`) 213 analysed call sites, two sit in functions that also
  call an enemy-name serial stub: `0xefc490`, which calls `0xa01b10` (a jump to `0xa8b0f70`, `.text1`, the banner
  note's enemy-name serial function) with its first argument, stores the serial on its stack and fetches it; and
  `0xefc640`, the party side (through `0xa01760`). `0xa6a5c0` calls `0xefc490` with a pointer to an id it computed
  (checked below `0x310`), so the first argument is a pointer to an enemy id, not a unit.
- **Its callers copy the id.** `0xefc490` is reached through the jump `0xa69c60`, called from `0xb079a0` (twice),
  `0xb8b190`, `0xb8e4a0`, `0xc82dc0`, `0xc83a00` and `0xaffe00` (the Analyse layout's update, the cursor note). In each,
  the first argument is the address of a stack local holding the id (for example `0xb8e4a0` stores `[rdx]` at
  `[rsp+0x48]` and passes `rsp+0x48`). None has an RTTI class, and `0xefc490` also has a data reference from `.xcode`
  (`0x14cacfc4`), not followed. Same-named enemies share an id, so none of these tells them apart.
- **No unit in the fetch.** `GetMessageBySerial` gets a pointer to the serial and the second pointer; the serial is
  per kind (the name-fetch note). The target package words and enemy record words the 2026-12-01b probe watched didn't
  step with the cursor (the name-fetch note). So the stack is the one place left to look without reading `.text1`.
- **The candidate.** On each flags 8 fetch of an `EnemyName.msg` serial, the hook copies up to 16 KiB of its own
  thread's stack above its frame and lists each aligned word pointing at or into a listed enemy record (the party
  unit's `0x16A8` bytes; enemies' length `[NEEDS VERIFICATION]`), nearest first. The nearest is handed on as the
  target, and its index in the battle's enemy list is the place said ("Spear Foe, 3 of 3"). Whether a record is on
  that stack at all, and whether the nearest is the target rather than a stale local, is `[NEEDS VERIFICATION]`: a
  Debug build logs every record found (`units=index@stack offset+into record`) and the calling code on each such
  fetch's `resolve via=GetMessageBySerial` line, and its repeat gate keys on the nearest unit too, so moves between
  same-named enemies each get a line.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`,
[query-the-ghidra-project.md](../contributors/how-to/query-the-ghidra-project.md)), build above, 2026-12-03, 7 runs:

1. `callers 0x9e3d30`; `callers 0xa8b0f70`, `callers 0xa8ac0f0`; `callers 0xa01b10`, `callers 0xa01760`; intersect the
   calling functions with `GetMessageBySerial`'s: `0xefc490` and `0xefc640`.
2. `disasm 0xefc490`, `decompile 0xefc490`, `callers 0xefc490`, `decompile 0xefc640`, `callers 0xefc640`,
   `rtti 0xefc490`.
3. `callers 0xa69c60`, `rtti 0xa69c60`, `decompile 0xa6a5c0`, `rtti 0xa6a5c0`, `callers 0xa6a5c0`.
4. `rtti` and `callers` of `0xb079a0`, `0xb8b190`, `0xb8e4a0`, `0xc82dc0`, `0xc83a00`; `disasm` of those and
   `0xaffe00`, reading the argument set-up before each call to `0xa69c60`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.

Logged 2026-12-03 (#1448; Debug build of `main` `c793b913`, build above, the maintainer's message log at 1232484,
1235109 and 1237646 ms): Slam Shatter on three differently named enemies fetched all three names in one millisecond per
move. Each burst's first fetch had its own enemy nearest (`+0x848`). Each later fetch had the burst's first enemy
nearest (`+0x210`), and its own enemy further on (`+0x848` or `+0x870`, then `+0x8b8`), as the names' places showed.
So the nearest record is the target only for a burst's first name; the mod no longer gives a later name a place
already said in its burst.

To check by ear: a Debug build with `report-log` on, a battle with two enemies of one name, the target moved between
them; each move's `resolve via=GetMessageBySerial ... label=EnemyName_...` line should show `units=` whose first index
follows the cursor.
