# Chapter 1's story order is readable from the scripts: a June calendar sets most step flags, field triggers set the rest, and each trigger's flag guards name what it waits for

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md);
  [`modding-tools-survey-2026-11-13.md`](../raw-sources/modding-tools-survey-2026-11-13.md) (scripts are Squirrel
  `.cnut`; Atlus Script Tools, the BF flowscript tool, doesn't list Metaphor); builds on
  [`field-script-hit-exits-name-their-destination-static.md`](field-script-hit-exits-name-their-destination-static.md),
  [`field-script-exits-open-by-story-flags-static.md`](field-script-exits-open-by-story-flags-static.md),
  [`story-flags-and-quests-for-the-trail-static.md`](story-flags-and-quests-for-the-trail-static.md) and
  [`objective-guidance-gaps-chapter-1-static.md`](objective-guidance-gaps-chapter-1-static.md)
- **Functions:** none

Item 3 of #1619. Metaphor has no Atlus BF flow scripts: its story logic is compiled Squirrel. In it, a story flag is
tested with `BitGet(n)` and set with `BitOn(n)` / `BitOff(n)`, `n` an integer constant, and a scene starts with a call
whose argument is its id, such as `SeqCallEvent("e01_004_001")`. `tools/Metaphor.StoryFlags` reads every script, splits
each function into blocks by the `if`s that guard them, and writes for each block the flags it needs on and off, the
ones it sets and clears, and the scenes it plays. For chapter 1 (the objective rows' flags `0x1166` to `0x1193`) that is
**229 nodes and 88 edges**, and 45 of the 46 step flags have a setter. Against the 2026-12-04 run (game start to the
fort), 27 of 29 observed items are in the graph and no pair contradicts its edges.

## Evidence

**Where the order lives.** 1,995 scripts under `COMMON/field`, `COMMON/event` and `COMMON/scheduler` all read whole.

- **The calendar.** `COMMON/scheduler/script/schedule_01_06.cnut` holds a function per day and time slot,
  `day_<dd>_<slot>`, slots in file order `yoake`, `asa`, `gozen`, `hiru`, `yugata`, `yoru`, `shinya`. Its slots set most
  of chapter 1's step flags unconditionally and play scenes: `day_02_asa` sets `0x1165` and `0x1166`, `day_02_hiru` plays
  `e01_002_001` and `e01_004_001`, `day_03_asa` sets `0x116c`, on to `day_27_yugata`, which sets `0x1193` and plays
  `e07_009_001`. Reading `01_06` as the sixth month and `dd` as its day is `[NEEDS VERIFICATION]` against the in-game
  date; only the order matters here. `schedule_01_01` to `_05` are all 964,725 bytes and give no node in the chapter 1
  graph.
- **Field triggers.** Collision functions (`script/collision/f_*.cnut`), doors (`door_*`), field entry (`fini_*`
  `init`, `post_fadein_init`) and people (`npc/*`) set the rest. `f_0150_004`'s `c001` plays `e01_005_001` to
  `e02_001_001m` and sets `0x1167` and `0x1168`; `f_0001_001`'s `Col_e02_002_001` needs `0x1168` on and `0x1929` off,
  sets `0x1929` and `0x1169`, and plays `e02_002_001`; `f_0001_003`'s `Col_e02_002_002m` needs `0x1168` and sets
  `0x116a`. A collision function also gets its `.hittbl` row's flags: `+0x30` needed on, `+0x32` needed off, when every
  row naming it agrees ([exits note](field-script-exits-open-by-story-flags-static.md)); whether the engine itself
  checks them is still `[NEEDS VERIFICATION]` there.
- **Dungeons** hang off their own flags (`0x29xx`, `0x2axx`, `0x2bxx`, `0x3cxx`): `fini_0150_001` sets `0x3c0c`,
  `fini_0150_004` `0x3c0d`, `fini_0150_002` `0x3c0e`, and `door_0150_002`'s `door_0001` sets `0x3c0f` and plays
  `e03_004_001`. These are the "dungeon flags" the objective key logs.

**Reading the bytecode.** The call pattern is opcode 8 (`PREPCALLK`, the name), 2 (`LOADINT`, the flag), 6 (`CALL`,
or 5, `TAILCALL`, for `return f(...)`). Most `BitGet` results are compared with `LOADINT` and `EQ` (`== 1` / `== 0`);
others are used bare (`JZ`), negated (`NOT`), in `&&` / `||`, or stored, and a stored one guards nothing. A flag passed
in a variable can't be read statically: the tool counts 81,218 such calls (each script's copy of a shared helper
counted), mostly in those helpers. Guards are found from the jumps: a test guards a block when its condition's register
is the one the `JZ` skipping the block tests. Past the block, the condition counts reversed only when it was a single
test (reversing `A && B` needs no one flag) and the block ends in a `JMP` past it (an else) or a `RETURN` (an early
return), not inside a larger block already left. An `||` condition is left out as "any of". The opcode meanings are
Squirrel 3's ([raw source](../raw-sources/squirrel-3-opcodes-2026-12-05.md)).

**Chapter 1's spine**, in the graph's order (block, slot, flags it sets in the range):

| Block | Slot | Needs | Sets |
|---|---|---|---|
| `schedule_01_06:day_02_asa` | 06-02 asa | | `0x1165`, `0x1166` |
| `collision/f_0150_004:c001` | | off `0x2928` | `0x1167`, `0x1168` |
| `collision/f_0001_001:Col_e02_002_001` | | `0x1168`, off `0x1929` | `0x1169` |
| `collision/f_0001_003:Col_e02_002_002m` | | `0x1168`, off `0x116a` | `0x116a` |
| `collision/f_0011_007:Col_e02_003_001` | | `0x116a`, off `0x116b` | `0x116b` |
| `schedule_01_06:day_03_asa` to `day_06_asa` | 06-03 to 06-06 | | `0x116c` to `0x1170` |
| `collision/f_0151_003:w_2`, `door/door_0151_006:door_0001` | | dungeon flags | `0x1171`, `0x1172` |
| `schedule_01_06:day_06_shinya`, `day_10_yugata` | | | `0x1173`, `0x1174` |
| `collision/f_0001_002:Col_e04_001_003m`, `door/door_0001_002:KING02_INN01` | | `0x1174` | `0x1175`, `0x1176` |
| `schedule_01_06:day_11_yoake` | 06-11 yoake | | `0x1177` |
| `collision/f_0001_002:Col_e04_007_003m`, `collision/f_0001_003:Col_e04_008_001` | | `0x1177` | `0x1178`, `0x1179` |
| `door/door_0153_004:door_0004` | | | `0x117a` to `0x117c` |
| `schedule_01_06:day_11_yoru`, `day_12_yoake` | | | `0x117d`, `0x117e` |
| `fini_0153_009`, `door_0153_009`, `door_0153_013`, `collision/f_0153_014` | | dungeon flags | `0x117f` to `0x1183` |
| `common_D4_clear_yoru` (shared) | | none read | `0x1182` to `0x1185` |
| `schedule_01_06:day_22_gozen` to `day_24_hiru` | 06-22 to 06-24 | | `0x1186`, `0x1188`, `0x1189`, `0x118c` |
| `collision/f_0001_003:Col_e05_002_001m` | | `0x1186` | `0x1187` |
| `npc/npc_BARRACK:talk01` block 1 | | `0x1174` | `0x118a` |
| `Col_Shower` (shared), `collision/f_0030_001:Col_e07_004_003m` | | `0x118b` (`Col_e07_004_003m`) | `0x118d` to `0x118f` |
| `schedule_01_06:day_25_hiru` to `day_27_yugata` | 06-25 to 06-27 | | `0x1190` to `0x1193` |

`0x118b` (row 25) has no constant `BitOn` in any script; `day_24_asa` sets it through `ElectionRank_Set_flag`
([town steps](objective-town-steps-chapter-1-static.md)).

**Against the play.** The 2026-12-04 run 2's logs (local, not committed) give scene starts in order (the event `.msg`
compiled at each scene) and the objective and dungeon flags the mod read. Of 29 items, 27 are in the graph; the two
missing are the opening `e01_001_001` and `e00_002_001`, which no field, event or scheduler script starts (the title
scripts in `COMMON/game/title/script` weren't read). Of the 42 pairs the graph's edges order, all 42 agree with the play.
In the node list's order, 236 of 245 pairs agree; the 9 that don't are a test field's `script_skip_sample`
(`f_1101_003`) and `day_05_yoru` (sets `0x116e`), which the list puts after the fort door's `e03_004_001` though the
play saw `0x116e` first. Ties between unlinked nodes go by scene id, and scene ids don't always follow time between the
calendar and a field.

**Limits.** A block's guards are a reading of the jumps, not an execution, and lean to leaving a guard out: a block
whose condition is stored first, joined by `||`, or a reversed `&&` gets no flag from it, so its node may run earlier in
the order than it can in play (`common_D4_clear_yoru` and `Col_Shower` read no needs). A block that needs or sets a flag past `0x1193` up to `0x12ff` is left out as later
story; that the story's step flags end by `0x12ff` is `[NEEDS VERIFICATION]` (the field scripts' gates test step flags
up to `0x1208`). Kept too: blocks playing a scene of a chapter the range's blocks play (`e01` to `e07`) up to the last
one (`e07_009_001`), blocks that set a flag a kept block needs, and blocks on a kept block's field that set a flag and
need none. Talk options, battle results and quest state that gate a trigger aren't flags and aren't in
the graph.

## For #1593's guesser

1. **Next target on a field:** on the player's field, the blocks of its `f_*`, `door_*` and `fini_*` scripts whose
   needed flags are all on and needed-off flags all off in the live table (`G+0x22c5c`, the probes' read) and that set a
   flag or play a scene are the open story triggers. The first in the graph's order is the target: a collision block's
   volume from its `.hittbl` row and `.hit` file, a door block's door, a `fini_*` block the field itself (guide to the
   exit toward it).
2. **Gate for proposed waypoints:** the proposal tool can gate a waypoint `after` the flag its block needs, from the
   graph, instead of the last flag that changed before the visit.
3. **Look-ahead:** when the current objective has no marker, the next block in order on another field names the map to
   head for. A calendar slot needs no target: time passes by itself or at rest.

Next step: ship the chapter's nodes (ids, flags, fields) as data under `data/objectives/` and read them in the guesser;
then a by-ear check that the trigger it picks is the one the story takes.

## Steps

.NET SDK 9.0, 2026-12-05; game found at the Steam install, `METAPHOR_GAME_EXE` set to it.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk .cnut` lists 2,191 scripts; 1,995
   are under `COMMON/field/`, `COMMON/event/` and `COMMON/scheduler/`. `... -- list base.cpk .hittbl` lists 254 tables.
2. `... -- extract base.cpk --out extracted/1619 <paths>` for those scripts and tables (in batches of 150 paths).
3. `dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- extracted/1619/COMMON --out out/story-flags`
   prints the counts and writes `story-graph.json` and `story-graph.md` (ids and flags only). `--from` and `--to` pick
   another flag range; the defaults are chapter 1's.
4. The check: a text file of `scene <id>` and `flag 0x<n>` lines in the order a session saw them (here the event `.msg`
   `compile` lines and the `field` lines' `flag=` and `dungeonFlags=` values of the run's `message-log.txt`, kept
   outside the repository), passed as `--check <file>`. A flag first read later than an item says nothing about order,
   so pairs ending in a flag are skipped.
