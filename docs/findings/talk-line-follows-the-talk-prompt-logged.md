# A person's talk asks for a line named after their talk script while the talk prompt is on them

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the mod's own dev-mode logs of by-ear sessions (the hooks and reads they come from are cited below)
- **Sources:** [`field-npc-talk-prompt-flag-static.md`](field-npc-talk-prompt-flag-static.md),
  [`world-model-objects-static.md`](world-model-objects-static.md),
  [`screen-routes-audit-static.md`](screen-routes-audit-static.md), and Steps
- **Functions:** none

For #1969. When the player talks to someone, the scripts ask for a line by label soon after the mod logs the talk
prompt (`npc+0x3748`) coming onto them, and the label names that person's talk script. So the
prompt and the label together say who was talked to.

## Evidence

- **Three talks, 2026-12-15** (main 9476d690, map 140, `f_0151_002`). `reach prompted` then `MsgRequestByName`:

  | Person | Prompt logged (ms) | First line (ms) | Label |
  | --- | --- | --- | --- |
  | `npc-0-1` | 64659 | 65101 | `MES_dng_npc_D02_02_Mooselk_001` |
  | `npc-0-0` | 79000 | 79483 | `MES_dng_npc_D02_02_Stroll_001` |
  | `npc-0-8` | 91251 | 91714 | `MES_dng_npc_D02_02_Merchant_01` |

  For the first, the button went down at 65080, 21 ms before the line, and free roam read 0 at 65121.
  The gap from the prompt is how long the player stood there: 1454 to 2117 ms in three talks of other sessions. The mod
  doesn't log when the prompt goes.
- **The label families.** Over every saved session with both log lines, the first line soon after a prompt on a kind 0
  person was `MES_npc_…` (town) or `MES_dng_npc_…` (dungeon), as the `.npctbl` script names are (`dng_npc_D01_01_npc01`,
  world-model note); on a kind 5 person (a follower) `f11_FieldTalk_FirstTime_000`, `MES_f02_FLT_normal_…` or
  `MES_f14_FLT_0001_001_KING_001`. Lines of walked-into places, doors and scenes were named otherwise (`MES_h_dng_…`,
  `MEScol_…`, `MES_MapOpen_…`, `MES_D02_01_e06_001`). Talk by kinds 1 and 6 wasn't logged `[NEEDS VERIFICATION]`.
- **A shopkeeper.** `npc-0-8`'s talk asked for its last line at 95337 and `ItemShopMenuChoice@ope@ui@app` had the cursor
  at 96420. The shop opens from person and field scripts (`FclShopStart`, screen routes audit); nothing read marks a
  shopkeeper before it opens ([units note](field-units-names-exits-static.md), section 5).

A scene can leave the map id unread and come back to the same map: `e03_013_001` the same day read `map=?` at 785210,
then 141 again at 787471. So an unread map is no change of area.

That the map id changes, or the load screen or title menu shows, on every load into the same map is
`[NEEDS VERIFICATION]`: a retry after a game over may do neither.

## Steps

1. Play in dev mode with `field.peopleReach` on, and talk to people.
2. In `message-log.txt`, pair each `field reach prompted ... id=` line with the next `request via=MsgRequestByName` one.
3. In `report-log.txt`, look for `screen=ItemShopMenuChoice@ope@ui@app` after a shopkeeper's lines.
