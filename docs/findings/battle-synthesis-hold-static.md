# A Synthesis plays through its own per-frame task, which the mod could skip to hold it before its camera starts

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`event-first-box-hold-static.md`](event-first-box-hold-static.md),
  [`movie-hold-and-pause-static.md`](movie-hold-and-pause-static.md) and
  [`battle-synthesis-list-static.md`](battle-synthesis-list-static.md)
- **Functions:**
  - SyntheseTaskUpdate | 0x365ea0 | .ecode | Battle | known only | The `[SyntheseSequence] Main Task`'s per-frame callback: runs the sequence's update, returns 0 while it runs and -1 when it has ended. | finding
  - SyntheseSequenceUpdate | 0x360a20 | .ecode | Battle | known only | The Synthesis sequence's update: a state machine (state at `+0x48`, 0 to 6) that builds and starts its camera animations; clears the running byte `+0x50` at the end. | finding
  - SyntheseSequenceStart | 0x362bc0 | .ecode | Battle | known only | Sets up a `btl::SyntheseSequence` for an action and starts its main task through `0x363aa0`. | finding
  - SyntheseMainTaskCreate | 0x363aa0 | .ecode | Battle | known only | Creates the task named `[SyntheseSequence] Main Task` with `0x365ea0` as its update and sets the sequence running. | finding
  - unnamed, at 0x1bbe70 | 0x1bbe70 | .ecode | Battle | known only | A battle action's coroutine: loads the skill's sound bank and effects, and calls `0x362bc0` at two places. | finding
  - unnamed, at 0x360610 | 0x360610 | .ecode | Battle | known only | The Synthesis sequence's current frame (`+0x10` of the object at `+0x5200`), or -1 with none. | finding
  - unnamed, at 0x360630 | 0x360630 | .ecode | Battle | known only | The Synthesis sequence's length from its camera, capped by `+0x4fb0`, or -1 with none. | finding
  - BattleTimeScale | 0x2023f0 | .ecode | Battle | known only | The battle's time scale for this frame: steps a scale tween and returns 0 while the Camp status is open; the battle update multiplies the frame time by it. | finding
  - BattleCutscenePlayerUpdate | 0x2bc090 | .ecode | Battle | known only | `btl::event::CutscenePlayer` slot 4: steps the battle's BCD cutscene (its camera commands and its clock) by the scaled frame time. | finding

For #1547, after Arcana v0.10.0's Theurgy hold (CREDITS.md). A Synthesis in battle runs as its own task, created, by
its name, by the Synthesis path `[NEEDS VERIFICATION]`: the action coroutine `0x1bbe70` calls `SyntheseSequenceStart` `0x362bc0`, which starts a task
named `[SyntheseSequence] Main Task` whose per-frame callback is `0x365ea0`. Skipping that callback (returning 0, "still
running") before its first call holds the sequence at state 0, before its camera animation is built. An ordinary skill
never creates this task as far as the code shows, so the point tells Synthesis apart by itself `[NEEDS VERIFICATION]`.
All `.ecode` with real prologues; none of it has been tried in the game `[NEEDS VERIFICATION]`.

**Update after the by-ear try (2026-12-04):** the hold at `0x365ea0` singled out Synthesis but froze only the units; the
camera kept cutting and the cutscene clock ran on, so release jumped to the damage. Both are driven by the battle
update `0x21e1c0` with a scaled frame time, not by the sequence task: see
[Camera and clock](#camera-and-clock-after-the-by-ear-try). The new best hold is the battle's time scale `0x2023f0`,
paired with the task hold.

## Candidates, ranked

| # | Point | What a hold does | Shared with | What could break |
|---|---|---|---|---|
| 1 | `SyntheseTaskUpdate` `0x365ea0` (`.ecode`, `40 53 48 83 EC 20 48 8B 59 48`, `CC` padding before it) | Return 0 without calling the original: the sequence stays in state 0, no camera starts, its frame stays 0 | Only the Synthesis main task: its one code reference is the task create `0x363aa0` (plus a data reference at `0x14c1a1c8` in `.xcode`, perhaps an unwind entry, `[NEEDS VERIFICATION]`) | Sound cued by the action, not the sequence, would still play (below). The first call site's action may not wait on the sequence. A sighted viewer sees the last frame before the cut-in |
| 2 | `SyntheseSequenceUpdate` `0x360a20` (`.ecode`, `48 8B C4 48 89 58 10`) | Skip the call: same effect, one level down; the task then reads `+0x50` still 1 and returns 0 | Only `0x365ea0` calls it (plus a data reference at `0x14c1a138` in `.xcode`, `[NEEDS VERIFICATION]` what reads it) | As 1; a bigger function, so more room for a later patch to move the entry |
| 3 | `SyntheseSequenceStart` `0x362bc0` or `0x363aa0` (`.ecode`) | Observe only: the moment a Synthesis starts, with the sequence object | Synthesis only | Not a hold point: the action calls it once and then, at the second call site, waits on `0x360610` and `0x360630`, which return -1 with no sequence, so a delayed start likely lets the action run on `[NEEDS VERIFICATION]` |
| 4 | Rejected: `btl::CameraAnimation`'s builder `0x29ecd0`, the action coroutine `0x1bbe70` | | The camera builder is also called by the battle cutscene's `CutsceneCmd_Cam_upshot` (`0x2cb4b0`) and `0x29c510`; the coroutine runs every action | Holding either holds ordinary skills and battle events too. The task create itself (rva `0x114c0120`, reached through a thunk) is `.text1`, by the section table, and wasn't opened |

Nothing here is in `.text1` or an `.ecode` stub into it; the task system that calls `0x365ea0` is protected, which a hook
on the callback's own entry doesn't touch.

## Camera and clock (after the by-ear try)

By ear on 2026-12-04 (Debug at `d490f5c0`, this build; the result is on #1547): skills 149 and 7 started a sequence and
were held, skills 29 and 349 weren't; during the hold the units stood still but the camera cut on and the cutscene ran
to its end, so release went straight to the damage. Statically, the camera and that clock are not the sequence's:

| # | Point | What a hold does | Shared with | What still runs |
|---|---|---|---|---|
| 1 | `BattleTimeScale` `0x2023f0` (`.ecode`, `40 53 48 83 EC 40`, `CC` padding before it), paired with the task hold `0x365ea0` | Return 0.0 without calling the original: the battle's frame time becomes 0 for the cutscene player, the actions and the scene speed, as the game itself does while the Camp status is open; the task hold keeps the sequence at state 0. Release both on the same frame | Its one caller is `0x21e1c0`, so every battle frame: the hold must arm only from `hold-start` to release | The camera controller (`+0xe0`) and two objects at `+0x358` and `+0x3d8` take the raw frame time; music and any cue already playing; the battle UI and input |
| 2 | `BattleCutscenePlayerUpdate` `0x2bc090` (`.ecode`, `48 89 74 24 10 57`, `CC` padding before it), paired with `0x365ea0` | Return 0 without calling the original: the BCD cutscene's camera commands and its clock stop; the sequence stays held | Every battle cutscene the player runs (phases, bosses, all-out attacks) `[NEEDS VERIFICATION]`; reached only through its vtable | As 1, plus the actions' own update and the scene speed, so effects and any motion outside the sequence go on |
| 3 | `BattlePackageUpdate` `0x21e1c0` (`.ecode`, `48 8B C4 48 89 58 10`; already hooked as `BattlePackageUpdateHook`) | Skip the whole battle frame | Everything in battle: phases, actions, camera, turn order | Too broad: it would also stop what the mod reads from it each frame |

The finding's rank 2, `SyntheseSequenceUpdate` `0x360a20`, is dropped: it advances only the sequence's own frame
(adds the time it is given to a float at `+0x14` and counts whole frames into `+0x10`) and builds the sequence's own camera animations, so a hold there behaves as the
tried one. The event timeline step `0x43b6d0` is the field EVT path; nothing in the battle path calls it (its one
analysed caller, `0x47acf0`, is reached only through data), so it isn't a candidate here.

- **The battle frame.** `0x21e1c0` calls `0x2023f0` on the package's `+0x100` and multiplies the frame time by the
  result; it passes that scale to `0x3208a0`, which stores it at `+0x240` of the package's `+0x20` object (`0x1091ee0`),
  a scene speed by our reading `[NEEDS VERIFICATION]`; it keeps a scaled clock at `+0x2cc` and a raw one at `+0x2d0`.
  It then steps the cutscene player at `+0x7e8` through slot 4 with the scaled time times `+0x7f0`, each running
  action through slot `0xb0` with the scaled time, and the camera controller at `+0xe0` through slot 1 with the raw
  time.
- **The scale.** `0x2023f0` steps a tween (`+0x8` on, `+0xc` elapsed, `+0x10` length, from `+0x18` to `+0x1c`, value
  `+0x14`) and returns `+0x14`, or 0 when `0xfd8750` reports the Camp status open (`CampStatusIsOpenBody`) or when an
  object from `0x39fa560` (outside `.ecode`, not read) says so. So 0 is a value the game already gives the battle: a
  hold returning it reuses the game's own pause rather than making a new state. That nothing divides by it is
  `[NEEDS VERIFICATION]`.
- **The cutscene.** `0x199370` hands out the package's `+0x7e8` as `SmartPointer<btl::event::CutscenePlayer>`. Its slot 4
  (`0x2bc090`) steps the playing cutscene through `0x2bb850` (a jump into `btl::event::Cutscene` slot 4, `0x2bb7c0`)
  and `0x2c2220`, with the time it is given; `0x2bb550` reads that cutscene's clock. The action coroutine `0x1bbe70`
  loads `COMMON/battle/event/BCD/archetype/%04d/bes_arch%04d_%04d.BCD` (and a `_%03d` variant) through `0x2bb220` and
  waits on its end. Camera commands such as `btl::event::CutsceneCmd_Cam_upshot` (slot 5, `0x2cb4b0`) build
  `btl::CameraAnimation`s (`0x29ecd0`). That a Synthesis's cuts come from this BCD cutscene, not from the camera
  controller, is our reading `[NEEDS VERIFICATION]`; rank 1 covers both the cutscene and the actions either way.
- **Why release jumped.** After the first call site the action sets `0x2000000` and goes on without waiting on the
  sequence, and its later waits are on the cutscene's end. So the cutscene, running on during the hold, ended, and the
  damage followed; the held sequence then started late. Which of the two call sites a Synthesis takes is
  `[NEEDS VERIFICATION]`: at the second the action waits on the sequence's frames, which the task hold freezes.
- **What still runs under rank 1.** The camera controller, on raw time: a mode's own drift or shake could go on
  `[NEEDS VERIFICATION]`. Music is the sound engine's, not the battle's time `[NEEDS VERIFICATION]`. Cues are fired by
  cutscene commands and the sequence (`0x92e3e0` with `0x19d`, `0x19e`), so new ones wait; one already started plays
  out. The action coroutine still steps each frame, but its waits are on the frozen cutscene and sequence.

### The revised probe (built in #1547, not yet tried)

`SynthesisHold`'s detection and release are unchanged. A second hook, `SynthesisScaleHoldHook` on `0x2023f0` under the
same opt-in file, returns 0.0 without calling the original while a hold is active (from `hold-start` to
`hold-release`) and calls it otherwise; a timeout seen by either hook releases both. Its first 68 bytes, with the
constant's displacement wildcarded, match once on disk (`tools/Metaphor.SignatureCheck --probes` with
`battle-synthesis-probes.json`; `--bytes` at `0x2023f0` reads `40 53 48 83 EC 40 C5 F8 29 74 24 30 33 DB 83 79`). The log
says `synthesis scale-hold start seq=…` at the first held scale call and `synthesis scale-hold release seq=… calls=<n>`
after `hold-release`, so it shows the scale was held as long as the task.

### By-ear steps for the revised probe (Debug, testing on)

1. Get NVDA on, deploy with `-OptIn synthesis-hold`, and load a save with a Synthesis learned and a fight nearby.
2. Use a Synthesis. Listen: no cut-in sound and no camera cut should come. Press F8 at once.
3. Wait about 5 s, then press A: the Synthesis should play whole, camera cuts and sound included, then the damage.
4. Use an ordinary skill: nothing held, no `hold-start` or `scale-hold` in the log.
5. Use a Synthesis and let it time out. Note whether the music stopped, and whether anything (the camera drifting, a
   cue) moved during either hold.

## Evidence

- **The task.** The string `[SyntheseSequence] Main Task` (rva `0x17e3c60`, `.udata`) has one reference, in
  `0x363aa0`, which passes it to the task create (rva `0x114c0120`) with `0x365ea0` as the update callback, `0x365480` as a
  second callback (it clears the sequence's task pointer), and the sequence as user data. It stores the task at the
  sequence's `+0x8`, its frame `+0x10` as 0 and the running byte `+0x50` as 1, and skips all of it if a task is already
  there. A `[SyntheseSEquence] Load Task` (`0x17e3d38`, in `0x365100`) and `SyntheseFormationDataLoadAsync`
  (`0x17e3ff0`, in `0x36b730`) load its data earlier.
- **The callback.** `0x365ea0` reads the sequence from the task's `+0x48`, calls `0x360a20` on it, and returns 0 while
  `+0x50` is set, -1 once it is clear. That -1 ends the task is our reading of the task system's contract
  `[NEEDS VERIFICATION]`.
- **The states.** `0x360a20` returns at once if `+0x50` is clear. Its switch on `+0x48` runs states 0 to 6; state 0
  builds a 0x88-byte `btl::CameraAnimation` (`0x29ecd0`) from the action's camera data, starts it (`0x29f080`,
  `0x29f180`) and moves to state 1. Two later calls (`0x362703`, `0x362963`) build more camera animations. So holding
  before the first call holds the cut-in's first camera.
- **Only a Synthesis starts it.** `0x362bc0`'s two callers are both in `0x1bbe70` (`0x1c11a3`, `0x1c1e5a`; a data reference at `0x14c1a144` in `.xcode` is unread), each right
  after fetching the action's `SmartPointer<btl::SyntheseSequence>` (`0x19bf90`, the action's `+0x3a0`). Whether an
  ordinary skill's action ever reaches those branches is `[NEEDS VERIFICATION]`; the probe logs it.
- **The action waits on it.** After the second call site, the action loops through its yield (`0x167c10`) while the
  sequence's length (`0x360630`) minus its frame (`0x360610`) is more than a frame count from the battle's rate; both
  read the sequence at the `btl::SyntheseSequence`'s `+0x5200`. So a held sequence holds that action too. After the
  first call site the action sets bit `0x2000000` of its flags and goes on; whether it waits later is
  `[NEEDS VERIFICATION]`.
- **Sound.** The action loads `COMMON/sound/skillse/%04d.acb` and the share effect `ef_bt_share_kingchain.EPL` itself.
  Whether the Synthesis's cries and effects are cued from the sequence's camera (held) or from the action (perhaps not)
  isn't readable statically `[NEEDS VERIFICATION]`; that is the main by-ear question.
- **What keeps running.** The battle package's per-frame update (`0x21e1c0`, hooked as `BattlePackageUpdateHook`) doesn't
  go through this task, so it goes on, and so do music and the UI `[NEEDS VERIFICATION]`. The turn order doesn't move on its own: a turn ends when its
  action's coroutine ends, which (at the second call site) waits on the sequence `[NEEDS VERIFICATION]`. No wall-clock
  battle timer was found in this path; the action's wait counts the sequence's frames.

## The probe (built in #1547, tried 2026-12-04: holds the units only)

`SynthesisHold`, DevOnly, opt-in `opt-in-synthesis-hold.txt` (`pwsh scripts/dev/session.ps1 run -OptIn synthesis-hold`),
the shape of `EventStartHold`; the file's content is the longest hold in seconds (default 5, at most 60). As built, it
holds a new run at state 0 in battle whatever banner came before, logs `synthesis arm skill=<id>` per move banner and
`synthesis seq` per new sequence, held or not, and releases on a fresh press only (the confirm that chose the move
doesn't count). Proposed:

1. Hook `0x365ea0`, signature checked on disk and in memory first. Armed while a battle is on (`BattleScene`).
2. On the first call for a sequence (`rbx = [rcx+0x48]`) whose state `[rbx+0x48]` is 0, start a hold: return 0 without
   calling the original. Log `synthesis hold-start seq=… skill=<last move banner id>`.
3. Release on the pad's A or Enter (an `IInputControls` that swallows that one press) or on the timeout; from then on
   call the original for that sequence. Log `synthesis hold-release by=a|timeout frames=<held calls>` (built as
   `reason=press key=a|enter`, `reason=timeout` or `reason=battle-end`, with `after=<ms> calls=<held calls>`).
4. Log every move banner (`BattleBanners`, `ActionStarted`) beside it, so the log shows whether the banner, and so the
   skill's description, comes before the hold, and that an ordinary skill reaches no `hold-start`.

### By-ear steps (Debug, testing on)

1. Get NVDA on, deploy the probe with the opt-in, and load a save with a Synthesis learned and a fight nearby.
2. Use a Synthesis. Listen: the cut-in should not start, and no Synthesis cry or sound should play. Press F8 at once.
3. Wait about 5 s, then press A: the Synthesis should play whole from its first moment, sound included. Note any sound
   that played early, any cut, or the damage lines coming before the animation.
4. In the same fight use an ordinary skill and an attack: nothing held, no `hold-start` in the log.
5. Use a Synthesis again and don't press A: it should play after the timeout. Note whether the music or anything else
   stopped during either hold.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above,
2026-12-04, one `pwsh scripts/dev/ghidra.ps1 batch` file per step:

1. The strings `[SyntheseSequence] Main Task`, `[SyntheseSEquence] Load Task`, `SyntheseFormationDataLoadAsync` and
   `ACTION_SYNTHESIS` found by a byte search of the exe, their file offsets turned into rvas with the section table
   (`.udata` at rva `0x17c0000`, file `0x17bee00`); `global` of `0x17e3c60`, `0x17e3d38`, `0x17e3ff0`, `0x181e188`.
2. `decompile` `0x363aa0`, `0x365ea0`, `0x365480`, `0x362bc0`, `0x360a20`, `0x1bbe70`, `0x360610`, `0x360630`,
   `0x19bf90`, `0x167c10`; `callers` of `0x363aa0`, `0x365100`, `0x36b730`, `0x362bc0`, `0x365ea0`, `0x360a20`,
   `0x1bbe70`, `0x360610`, `0x360630`, `0x29ecd0`; `disasm 0x365ea0`.
3. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" 0x365e90 48` (`CC`
   padding, then `40 53 48 83 EC 20` at `0x365ea0`), and `… 16` at `0x360a20`, `0x363aa0`, `0x362bc0`: each starts with
   register saves, not `E9`, and lies in `.ecode` (`0x1000`-`0x17c0000`).

For the camera and clock, the same tools on the same build, 2026-12-04:

4. `decompile` `0x1bbe70` (the call sites, the BCD load and its waits), `0x360a20`, `0x360610`, `0x360630`, `0x362bc0`,
   `0x365ea0`, `0x21e1c0`, `0x2023f0`, `0x3208a0`, `0x1091ee0`, `0xfd8750`, `0x199370`, `0x199100`, `0x2bc090`,
   `0x2bb850`, `0x2bb550`, `0x2bb7c0`, `0x2bbfb0`, `0x29f080`, `0x29f180`; `vtable` of `btl::event::CutscenePlayer`,
   `btl::event::Cutscene`, `btl::CameraController`.
5. `callers` of `0x43b6d0`, `0x47acf0`, `0x29ecd0`, `0x29f080`, `0x29f180`, `0x2bb220`, `0x2bbfb0`, `0x2bc810`,
   `0x2023f0`, `0x2bc090`, `0x21e1c0`.
6. `Metaphor.SignatureCheck --bytes` (Release) on the exe at `0x2023e0`, `0x2bc080`, `0x21e1b0` (32 bytes each): `CC`
   padding or a `C3`, then a register-save prologue at `0x2023f0`, `0x2bc090`, `0x21e1c0`, all in `.ecode`; and at
   `0x2bb840`: `0x2bb850` opens with a compare and a jump into `0x2bb7c0`'s body, so it isn't a hook point.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
