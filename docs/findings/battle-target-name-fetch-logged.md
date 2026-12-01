# The battle fetches the target's enemy name by serial, with flags 8, on every target move

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on
  [`battle-target-cursor-index-static.md`](battle-target-cursor-index-static.md)
- **Functions:** none

For #253. Each time the battle target moves, the game fetches the newly targeted enemy's name from
`EnemyName.msg` by serial (`GetMessageBySerial`) with flags 8, in the move's own millisecond, before the move's cue 13.
A skill that covers every enemy fetches all their names in one millisecond. So the target is read as a name, not an
index: the mod says it (`battleTargetSpeech`, testing). Confidence: medium, for moves among three enemies with distinct
names (14 logged fetches over 27 moves in one session; a second session only lines fetches up with cues). The enemies'
order on screen is inferred from the same fetches. `[NEEDS VERIFICATION]` by ear: that order, which of two
same-named enemies is targeted, ally targets, whether the name fetched as the command menu comes back is the current
target, and whether anything else in a battle fetches enemy names with flags 8.

## Evidence

- **Session 2026-12-01b** (Debug, PR #1248's probes): three enemies, labels `EnemyName_lancer_Skeleton06` (serial
  159), `EnemyName_sword_Skeleton06` (151) and `EnemyName_arrow_Skeleton06` (167). 27 target moves from 95514 to
  110733 ms, each a pad press (`0x0020` one way, `0x0080` the other) and a cue 13 in the same millisecond. Taking the
  order 159, 151, 167 with `0x0020` stepping right, every one of the 14 logged name fetches is the enemy the press
  led to. The other 13 moves logged none because the log's repeat gate drops a serial fetched with the same flags
  less than 2000 ms before (`NameListening.QuietMilliseconds`); each falls inside that window. The mod's observers get
  every fetch: only the log line is gated.
- **Fetched on a move, not every frame.** The last move before F8 mark 1 (102946 ms) fetched 159 at 101110 ms. No
  press came until 104541 ms, and 159 wasn't logged again until 104553 ms, after that press; a per-frame fetch would
  have been logged from 103110 ms.
- **Session 2026-12-01c** (Debug, main `91885fd6`): 67 logged flags 8 enemy-name fetches, each within 30 ms of a UI
  cue: a cue 13 (a move), a cue 90 (seen as the command menu came back, as at a turn's start), or a confirm or cancel
  press reopening the command menu or the target. That cue 90 marks the turn's start is `[NEEDS VERIFICATION]`. At 1363933 and
  1366077 ms, after choosing a skill (`SkillName_ENEMY_SLAM_02`), one press fetched all three names in one
  millisecond.
- **Ruled out.** `via=TargetMove`'s changing words are a clock, not a target: the package's `+0x2cc` (and its copy
  `+0x2d0`) read as a float rises by the wall time between moves (12.205 at 95515 ms, 13.107 at 96417, 13.976 at
  97286), and `+0x2c8` reads 0.0055 to 0.0073, a frame's time step. No enemy record word changed on a move.
  `via=UnitAffinity` logged `enemy=1` on every move whichever enemy was targeted: its probe logs one call per 20 ms
  (`UnitAffinityListener.GapMilliseconds`), so it shows the first of the move's calls, not the target.
  `[NEEDS VERIFICATION]`: whether the move calls the affinity reader once per enemy.

## Steps

1. Debug build of main `91885fd6` (2026-12-01b ran PR #1248's build), game build above, `report-log` on.
2. Start a battle with three enemies of different names; move the target left and right; press F8.
3. In `message-log.txt`, list `label=EnemyName` lines with `flags=8`, `cue id=13` lines and `input pad0` lines in the
   window, and match each fetch's serial to the press before it.
