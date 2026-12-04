# An in-engine scene's timeline steps once a frame through one `.ecode` function, which the mod could skip to hold the first box

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on [`event-start-and-voice-end-signals.md`](event-start-and-voice-end-signals.md),
  [`event-and-scene-data-static.md`](event-and-scene-data-static.md),
  [`message-voice-play-path-static.md`](message-voice-play-path-static.md),
  [`movie-hold-and-pause-static.md`](movie-hold-and-pause-static.md) and
  [`msg-window-show-line-2026-11-20.md`](../raw-sources/msg-window-show-line-2026-11-20.md)
- **Functions:**
  - EvtTimelineStep | 0x43b6d0 | .ecode | Dialogue | known only | An event timeline's per-frame step: ticks the clock, then updates its animation object; returns 1 when the timeline has ended. | finding
  - EvtTimelineTick | 0x43a710 | .ecode | Dialogue | known only | Advances the timeline's frame unless a command blocks it, writes the frame to the context's `+0xd0` and runs the commands. | finding
  - EvtMsgCommandStart | 0x40ecf0 | .ecode | Dialogue | known only | The `Msg_` command's start: if the message is free, builds the line's label and requests it (kind 0, through `0x9ec320`), or a choice. | finding
  - EvtMsgCommandUpdate | 0x4102b0 | .ecode | Dialogue | known only | The `Msg_` command's per-frame update: returns 0 until its last frame has passed and its line has finished, then 1. | finding
  - unnamed, at 0x9ea030 | 0x9ea030 | .ecode | Dialogue | known only | Whether a message handle is free for a new line (nothing pending, no close running, line done). | finding

For #1424 (ADR 0031: a scene summary before an in-engine event, never over a voiced line). An EVT scene's lines are not
started by a script wait the mod could stretch: the event's timeline starts each `Msg_` command at its frame, and the
command requests the line itself. The timeline moves when its per-frame step `0x43b6d0` runs (its one analysed
caller; three data references at `0x250bf54`, `0x250bf68`, `0x250bf78` may be others `[NEEDS VERIFICATION]`), so the best hold is to
skip that step for a few seconds before the first `Msg_` starts: nothing in the scene runs, the line isn't requested and
its voice isn't played. All `.ecode` with real prologues; none of it has been tried in the game `[NEEDS VERIFICATION]`.

## Candidates, ranked

| # | Point | What a hold does | Shared with | What could break |
|---|---|---|---|---|
| 1 | `EvtTimelineStep` `0x43b6d0` (`.ecode`) | Skip the call, report the same frame and "not ended": the scene's clock, its commands (lines, camera, `ECS` sound cues) and its animation object all stop | EVT timelines `[NEEDS VERIFICATION]`; whether battle or field events use it too is `[NEEDS VERIFICATION]` | Things outside the timeline keep going: music already playing, a fade already started. Sighted viewers see a frozen frame. The Skip? input while held is `[NEEDS VERIFICATION]` |
| 2 | `EvtMsgCommandStart` `0x40ecf0` (`.ecode`) | Not calling it holds the first line only, with the rest of the scene moving | EVT `Msg_` commands only | Whether the timeline calls a start again after a skipped one isn't readable: the dispatch (`0x43b5a0`) goes through a jump into protected code. If it calls once, the line is likely lost: the update (`0x4102b0`) waits for the command's last frame, then finds a free message and ends `[NEEDS VERIFICATION]` |
| 3 | `0x9ea030`, "message free" (`.ecode`) | Answering no makes `0x40ecf0` skip the request | `0x4102b0`, `0x9ed360`, `0x9f9cf0` and the date-progress UI (`0xf4e450`, `0xf4e660`, `0xf4e7e0`) too | `0x40ecf0` treats a busy message as an error (it logs `MESSAGE -> Multiple request at t…` and returns 0), so the line is likely dropped, not delayed |
| 4 | `EvtMsgCommandUpdate` `0x4102b0` (`.ecode`) | Answering 0 holds the timeline after a line ends | EVT `Msg_` commands only | Too late for line 1: the start has already shown it and played its voice. It fits holding between lines later |
| 5 | `MsgWindowShowLine` `0x9ed360` (`.ecode`, hooked in Release as an observer) | The window's own deferral stores the request at `W+0x90` with `W+0x1f8` set | Every message: field talk, menus, tutorials, battle | What replays the deferred request is in protected code: `0x9ef6c0` (after a close animation) and `0x9efb00` call the `.ecode` jump `0x9eb5e0` into `0xa6ddb30` when `W+0x1f8` is set; that this replays `W+0x90` is `[NEEDS VERIFICATION]`. Faking a deferral means writing the window's state or calling game code |

The `DialogueWindowHooks` hooks (`MsgOpen`, `MsgClose` bodies) are in `.text1` and stay out
([ADR 0010](../adr/0010-text1-hooks-stay-opt-in.md)). So do `SeqCallEvent` and `SeqExistEvent`, `.ecode` stubs into it.

## Evidence

- **The `Msg_` handlers.** The `.debug` table entry for `Msg_` (`event-and-scene-data-static.md`), read as bytes at rva
  `0x279f558`, is followed by `0x40ecf0`, `0x4102b0`, 0, `0x410530`, `0x40de90`, `0x40e010`; the last three are jumps
  into protected code. That the first is the start and the second the update is our reading from their bodies.
- **The start requests the line.** `0x40ecf0` reads the message handle, asks `0x9ea030` whether it is free, and if so
  builds a label from the command's data (through a protected call) and calls `0x9ec320` with kind 0 (a choice goes
  through `0x9ee5e0`). It skips the request when `0x4325f0` says so (bit 17 of a flag word at the context's `+0x28`,
  meaning `[NEEDS VERIFICATION]`, perhaps a skipped scene). `0x9ec320` is `MsgRequestByName`'s inner function, which ends in `0x9ed360`. That fits the logs:
  EVT lines reach `MsgWindowShowLine` as kind 0 with a hash and no `MsgRequestByName` call (#1424 by-ear, 2026-12-03).
  The voice then starts when the line shows (`0x9fa010` from the message manager, `message-voice-play-path-static.md`),
  so holding before the request holds the voice too.
- **The update waits on the line.** `0x4102b0` keeps a state: in state 0 it waits until the context's frame (`+0xd0`)
  reaches the command's end, calls a protected function and moves to 1; in 1 it returns 1 once `0x9ea030` says the
  message is free, else 0. It also returns at once when `0x433550` or `0x4325f0` says so (flag bits, meaning
  `[NEEDS VERIFICATION]`). For a choice it also stores the picked id (`MESSAGE -> Select massage %d`).
- **The clock stops for a waiting command.** `0x43a710` counts the commands whose flags have bits 1 and 2 set and stores
  that at the timeline's `+0x30`; it advances the frame (`+0x20`, copied to the context's `+0xd0`) only while that count
  is 0, which is how "the timeline waits at each `Msg_`" happens. It runs the commands through `0x43b5a0`. Each call adds
  one frame's time, so skipped calls leave no backlog to catch up `[NEEDS VERIFICATION]`. It returns 1 when the frame is
  past the end and nothing blocks.
- **The step.** `0x43b6d0` calls `0x43a710` (or, after a seek at the context's `+0xd8`, a one-off re-tick) and then
  `0x4560d0` and `0x454e30` on its second field, an animation object `[NEEDS VERIFICATION]`. It writes the frame to its
  first argument and returns the tick's "ended". Its one analysed caller is `0x47acf0`, which is reached only through
  data, so what runs the step (and for which sequences) is `[NEEDS VERIFICATION]`.
- **The window's deferral.** `0x9ed360` sets `W+0x1f8` when the window must change type or close first, and then copies
  the request to `W+0x90` (`0x9e19c0`, its only caller) instead of showing it. `0x9ef6c0`, the window's update, calls
  the jump `0x9eb5e0` (into protected `0xa6ddb30`) with `W+0x1f8` set when its close animation ends (state 5 to 6), and
  `0x9efb00`, which it runs while a line is active, calls it too. That this replays `W+0x90` is our inference
  `[NEEDS VERIFICATION]`.

## The probe

Built as `EventStartHoldHook` (`src/Metaphor.Hooks/EventHoldProbe.cs`), with two changes from the plan below: it doesn't
read the sequence type (it holds the first step after the compile of a timeline at frame 0 or before, and an arm with
no step in 20 s lapses), and the next scene's compile or the Skip? menu's request ends a hold early. That request comes
from the movie Skip? component and landed after the menu's close by ear (`MoviePauseRequests`), so whether it reaches
an in-engine scene's Skip? in time is `[NEEDS VERIFICATION]`. The hold writes the frame and returns 0 as the step's seek
path ends: `--bytes` at `0x43b740` shows `8B 43 20 89 06 33 C0` (frame to `[rsi]`, the first argument, then 0) at
`0x43b795`, `B8 02 00 00 00` (2) at `0x43b7f1` on the null-timeline branch, and `49 8B F8` at `0x43b6df` saves a third
argument, `r8` (Steps, 6). The plan as proposed:

`EventStartHold`, DevOnly, opt-in `opt-in-event-hold.txt` (`pwsh scripts/dev/session.ps1 run -OptIn event-hold`), the
shape of `MovieIsReadyHold`:

1. Arm when `CompileMsgFile` logs `EN/message/event/<scene>.msg`.
2. Hook `0x43b6d0`. On the first call after arming where the sequence type `[[base+0x2ee8980]+0x48]+0x4` is 6, start a
   5 s hold (when the type turns 6 relative to the first box is `[NEEDS VERIFICATION]`,
   `event-start-and-voice-end-signals.md`; if it is late, arm on the compile alone and gate on frame 0): write the timeline's frame (`[rdx+0x20]`) to `[rcx]` and return 0 without calling the original. Log
   `event hold-start scene=… frame=…`, then `event hold-release` and disarm.
3. Always log the first call per timeline object (`event step rdx=… type=…`), so the session shows which sequences use
   the step.

The signature has to be checked on disk and in memory first, as for the movie probes.

### By-ear steps (Debug, testing on)

1. Get NVDA on, deploy the probe, and load a save before Gallica's carriage scene (`e01_004_001`) or `e01_007_001`.
2. When the scene appears, listen: about 5 s of no line, then the first line with its voice from the start. Press F8 at
   the first line.
3. Listen for: the voice cut or started early; music or ambient sound stopping; a lip-sync mismatch on line 1; the second
   line coming too soon.
4. Press Skip? once during a second hold (reload) and note what happens.
5. Talk to a field NPC and start a battle: the log should show no `hold-start` there.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project from `pwsh scripts/dev/ghidra.ps1 build` on the build above,
2026-12-04, one `pwsh scripts/dev/ghidra.ps1 batch` file per step:

1. `decompile` `0x9ed360`, `0x9e19c0`; `callers` of `0x9e19c0`, `0x9ec100`, `0x9ed120`, `0x9ecd60`, `0x9ed360`;
   `offset 0x1f8` (all code); `global 0x2f04960`; `decompile 0x9ef6c0`; `callers` of `0x9ef6c0`, `0x9efb00`,
   `0x9eed40`, `0x9eecf0`, `0x9eefd0`, `0x9ef0a0`, `0x9fa010`, `0xa02840`; `disasm 0x9ec100`; `callees 0x9efb00`;
   `offset 0x564` (all code).
2. `global` of `0x279f558` and `0x279f560` (none found), then `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" 0x279f550 64` for the
   `Msg_` table entry.
3. `decompile` `0x40ecf0`, `0x4102b0`, `0x410530`, `0x40de90`, `0x40e010`, `0x9ea030`, `0x4325f0`; `callers` of
   `0x40ecf0`, `0x4102b0`, `0x9ea030`.
4. `offset 0xd0` (all code), keeping the writers in `0x400000`-`0x450000`; `decompile` `0x43a710`, `0x43b6d0`, `0x43b5a0`,
   `0x43a640`, `0x432a60`, `0x433550`; `callers` of `0x43a710`, `0x43b6d0`, `0x47acf0`; `rtti` of `0x43b6d0`, `0x47acf0`
   (none).
5. `disasm` of `0x43b6d0`, `0x43a710`, `0x40ecf0`, `0x4102b0`: each starts with register saves, not `E9`, and lies in
   `.ecode` (`0x1000`-`0x17c0000`).
6. For the probe (2026-12-04, same build): `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes
   "$METAPHOR_GAME_EXE" 0x43b6c0 48` (`CC` padding, then `48 89 5C 24 18` at `0x43b6d0`) and `… 0x43b740 0xd0` for the
   function's end; `-- --probes "$METAPHOR_GAME_EXE" tools/Metaphor.SignatureCheck/event-timeline-probes.json`: one match,
   rva `0x43b6d0`.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
