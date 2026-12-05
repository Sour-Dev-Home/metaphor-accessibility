# The whole story flag table and the quest records are two plain blocks in the game-data block, cheap to copy; the quest-giver marker and the battle start kind have no readable source yet

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`day-advance-watches-static.md`](day-advance-watches-static.md),
  [`calendar-date-time-and-quests-static.md`](calendar-date-time-and-quests-static.md),
  [`field-chest-opened-bit-static.md`](field-chest-opened-bit-static.md),
  [`field-kill-rewards-and-strike-battle-start-logged.md`](field-kill-rewards-and-strike-battle-start-logged.md) and
  [`field-enemy-strikes-and-notice-static.md`](field-enemy-strikes-and-notice-static.md)
- **Functions:**
  - StoryFlagTest | 0x3b0ab0 | .ecode | Field | read | Tests story flag n: bit n & 31 of the int at G+0x22c5c+(n >> 5)×4, with no bound on n. | finding; src/Metaphor.Hooks/GameNameReads.cs
  - QuestRecord | 0x3b1340 | .ecode | Field | known only | Returns quest id's record, G+0x247b4 + id × 0x18. | finding; docs/findings/calendar-date-time-and-quests-static.md
  - FldNpcPlayIcon | 0x8e3c20 | .ecode | Field | known only | Script function: finds the person whose int +0x9f8 is the id and plays an icon on their +0xc50. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md

Static spike for #1598 (events the trail of #1586 doesn't read yet). `G` is the game-data block the mod already reads
through the flag test's global (`GameDataRead`). Ranked by value:

| # | What | Where | Probed |
|---|---|---|---|
| 5 | Every story flag | `G+0x22c5c`, `0x798` bytes (flags 0 to `0x3cbf`) | Yes: a copy at each scene start and map change, the changed bits logged |
| 1 | Quests and their state | `G+0x247b4`, 135 records of `0x18`; state `u16 +0`, progression `u16 +4` | Yes: a copy a second, each change logged |
| 4 | A chest's opened state | Its bit in the treasure bank (`field-chest-opened-bit-static.md`), already read with each chest | Yes: from the field read the mod already makes |
| 2 | Quest givers' marker | No readable source | No |
| 3 | First strike, noticed, Squad Battle | No readable source beyond the start wipe | No |

## Evidence

**Story flags.** The flag test `0x3b0ab0` (bytes `8B C1 99 83 E2 1F 03 C2`) reads the `int` at `G+0x22c5c + (n >> 5) × 4`
and tests bit `n & 31`; it has no bound of its own (decompiled 2026-12-05). The table ends where the counters begin at
`G+0x233f4`, as the new-game reset `0x3b2840` lays the regions out ([day-advance note](day-advance-watches-static.md)):
`0x798` bytes, 15552 flags. Bit `n` of the table read as bytes is byte `n >> 3`, bit `n & 7` (little-endian ints). One
copy is one 1944-byte read, so a snapshot at each scene start and map change costs nothing that matters. That the
whole table is story flags, and nothing else sits in it, is `[NEEDS VERIFICATION]` in memory: the first session's
`story` lines show it.

**Quests.** The records' layout and the five state setters are in the
[calendar note](calendar-date-time-and-quests-static.md#3-quests): 0 none, 1 obtained, 2 accepted, 3 ready to debrief,
4 completed, 5 expired. `0x3b1340` (bytes `48 63 C1 48 8D 0C 40`) is `G+0x247b4 + id × 0x18`; its readable callers
(`0x3c96d0` to `0x3ccfd0`, the quest manager, and the event commands `0x48f880` and `0x48fde0`, which test the event
names `eQUEST_0003` and `eQUEST_0091`) index it by quest id. The Quest menu's list is the records in state 1 to 4 `[NEEDS
VERIFICATION]` against the menu.

**Chests.** The opened bit is read with each chest already (`FieldUnit.Opened`, #1306); the probe uses that read.

**Quest givers.** No readable code draws a marker over a person. `FldNpcPlayIcon` (`0x8e3c20`, bytes
`48 83 EC 48 48 8B 05`) plays an icon on a person for the field scripts, by person id; whether the quest marker comes
through it or from protected code is `[NEEDS VERIFICATION]`. Left out: a hook on it would be a script call's probe with
no known quest meaning. Until then, a `quest` line with state `obtained` or `accepted` right after a `talk` line names
the giver.

**Battle start kind.** The start wipe already tells an ambush from the rest (#1586); 906 and 907 both follow field
strikes ([logged note](field-kill-rewards-and-strike-battle-start-logged.md)). `UUIC_Field_FastBattle` may be the
Squad Battle ([strikes note](field-enemy-strikes-and-notice-static.md)), but no hook sees a UI class open in general,
so telling a first strike, a noticed start or a Squad Battle apart needs a new hook with no known target. Left out.

## Steps

1. With the Ghidra project of this build ([query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md)),
   `pwsh scripts/dev/ghidra.ps1 batch <file>` with `decompile 0x3b0ab0`, `callers 0x3b1340`, `decompile 0x48f880`,
   `decompile 0x48fde0` and `decompile 0x8e3c20`.
2. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes <game exe> <rva> 16` for `0x3b0ab0`,
   `0x3b1340` and `0x8e3c20`: each is in `.ecode`.
3. In memory: a Debug session with `-OptIn playthrough-probes`, then read `trail.txt`'s `story`, `quest`, `chest` and
   `chests` lines ([fit the objective markers](../contributors/how-to/fit-objective-markers.md#4-read-the-trail-of-where-you-went)).
