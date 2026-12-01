# The field's paused byte is set only from `.text1`, so the mod pauses with slot 4's rate through `0x5e6a50`

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`field-time-pause-scale-static.md`](field-time-pause-scale-static.md),
  [`enemy-stun-break-and-battle-condition-static.md`](enemy-stun-break-and-battle-condition-static.md),
  [`ui-component-open-points-static.md`](ui-component-open-points-static.md)
- **Functions:**
  - unnamed, at 0x5e6830 | 0x5e6830 | .ecode | Field | known only | Jump stub into `.text1` (`0x6c546f0`); called as `(slot, paused)`, it is the only paused-byte setter a readable caller reaches. | finding
  - unnamed, at 0xfdaf10 | 0xfdaf10 | .ecode | Field | known only | Freezes the world for a UI component: clock scale 0.0, then `0x5e6830(5, 1)`. | finding
  - unnamed, at 0x6961d0 | 0x6961d0 | .ecode | Field | known only | Updates `fldWorld+0x20`'s units, the field enemy list among them, with the scaled frame time. | finding
  - unnamed, at 0x5f4460 | 0x5f4460 | .ecode | Field | known only | A timed rate effect that owns slot 1's second rate; idle while any slot is paused. | finding
  - unnamed, at 0x5e6a50 | 0x5e6a50 | .ecode | Field | known only | Sets one slot's second rate (`+0xc`) and pushes the smallest rate to every field unit. | finding; docs/findings/field-time-pause-scale-static.md

For #955, following [`field-time-pause-scale-static.md`](field-time-pause-scale-static.md). No readable code sets a
slot's paused byte (`+0x4`) to 1: the one readable route is the jump stub `0x5e6830` into `.text1`, off-limits. A
paused byte on slot 5 skips the whole field frame; a paused byte or a 0.0 second rate on any other slot zeroes the
scaled frame time, which is what the enemy update (`0x6961d0`) receives. No readable code writes slot 4. So the mod's
call is `0x5e6a50(4, 0.0, 1)` when F2 opens and `0x5e6a50(4, 1.0, 1)` when it closes. Whether enemy AI stops on zero
time, as opposed to only stopping moving, needs a live check.

## Evidence

### Who sets the paused byte

- **Readable writes only clear it.** `offset 0x4` over the fldTimePause functions finds two writes, both
  `MOV byte ptr [RDI + 0x4],0x0`: the reset `0x5e66f0` (at `0x5e6740`) and the teardown `0x5e60d0` (at `0x5e6130`).
  `0x5e6a50` and `0x5e60d0`/`0x5e66f0` only read it (`MOVSX`); `0x5e6930` and `0x5e6ca0` don't touch it.
- **The slot getter is reached only from protected code.** `0x5e6480(index)` returns slot `index`'s address. Its one
  reference is `0x14c39128`, in `.xcode`. The `.xcode` words there run in threes (start, end, unwind) over the
  fldTimePause functions (`0x5e60d0`, `0x5e6480`, `0x5e64c0` … `0x5e6ca0`): an exception table, not a call. The reset
  `0x5e66f0` likewise has only `.xcode` and `.udata` table references, so whatever resets every slot runs in `.text1`.
- **The setter's stub.** The gaps in that table hold 5-byte `JMP`s into `.text1` with unreadable bytes after them:
  `0x5e62d0` (the vtable's `vf0`) to `0x6c50920`, `0x5e6830` to `0x6c546f0`, `0x5e69c0` to `0x6c56050` (`0x5e6930`'s
  call), `0x5e6e20` to `0x6c56b10`. `0x5e6830`'s one readable caller, `0xfdaf10`, calls it with `ECX = 5`, `DL = 1`:
  `(slot 5, paused)`. Its body is in `.text1`, so the brief's rule stops there: no call into it.
- **Who calls `0xfdaf10`.** It reads the UI component registry at `0x2ca3248`
  ([`ui-component-open-points-static.md`](ui-component-open-points-static.md)), saves the clock scale
  (`0x107f2f0(0)` then `0x1091ef0`), sets it to 0.0 (`0x1091ee0`), then pauses slot 5. 21 readable call sites
  (`callers 0xfdaf10`); the named callers are facility menus, `fclBountyCounterMenu::vf10`/`vf11` (`0x510e40`,
  `0x5114a0`) and `fclCookingMenu::vf10`/`vf11` (`0x513a70`, `0x514190`). So it is a "facility menu open" freeze, and
  whether the camp uses it at all is `[NEEDS VERIFICATION]`.
- **The camp itself.** `fldScene_Camp::vf1` (`0x5f11a0`, enter) is one `JMP` into `.text1` (`0x6d6f0c0`); `vf2`
  (`0x5f1210`, exit) loads 1.0 and `ECX = 0`, then jumps to `0x5e3fd0`, itself a stub into `.text1` (`0x6bf2ff0`). So
  both paused bytes the live read saw (slots 0 and 5) are set from `.text1`. The camp's slot 0 setter isn't readable.

### A paused byte against a 0.0 rate

- **In the minima, the same.** `0x5e6590` reads `+0x4` and `+0xc` per slot, `VPCMPEQD` the byte against 0 and
  `VBLENDVPS` picks 0.0 or the rate before `VMINSS`: a paused slot counts as rate 0. `0x5e64c0` does the same with
  `+0x8`. So a byte zeroes both minima; a second rate of 0.0 zeroes only `0x5e6590`'s, the one the field frame uses.
- **The field frame.** `fldScene_Idle::vf3` (`0x5f0310`) loads `RSI = [0x2ee7510]` (fldWorld), asks `0x5e6640(5)`
  and, when slot 5 is paused, calls only `0x5b4b40`/`0x5b4be0` and returns: every field subsystem is skipped. Otherwise,
  at `0x5f0855`, it multiplies the frame time by `0x5e6570()` and `0x5e6590(-1)` and passes the product to
  `0x576410` (`world+0x30`), `0x6961d0` (`world+0x20`), `0x576890` (`world+0x38`) and `0x5f4460` (`world+0x18`).
  About twenty other updates, from `0x5ed050` to `0x6d3e40`, take the unscaled time.
- **The subsystem that moves enemies.** `0x6961d0(world+0x20, time)` walks several unit lists and calls each unit's
  `vf+0x18`, then its `vf+0x20`, with that time. One list is `param_1[3]..[4]`, `+0x18` to `+0x20`: the field enemy
  list of [`enemy-stun-break-and-battle-condition-static.md`](enemy-stun-break-and-battle-condition-static.md). So
  enemies update with the scaled time, which a 0.0 rate on any slot makes 0. They are still called each frame, though;
  whether their AI (sight, chasing) does anything on zero time is `[NEEDS VERIFICATION]`. Slot 5's byte avoids the
  question by not calling them at all.
- **The push.** `0x5e6a50` also sends the smallest second rate (paused bytes counted) to every unit
  ([finding](field-time-pause-scale-static.md#who-writes-them)). A byte set from `.text1` pushes it only if its
  `.text1` body does `[NEEDS VERIFICATION]`.

### Which slots the game uses

Readable call sites of `0x5e6a50`, with `ECX` at each:

| Slot | Callers | What |
|---|---|---|
| 0 | `0x613070` (twice) | a rate from `0x17c5e5c`, then 1.0; also `FldSetSceneSpeedRate` via `0x5e6930`; the camp's paused byte |
| 1 | `0x5f4460`, `0x5f45a0`, `0x5f4310` | a timed rate effect at `world+0x18`: `0x5f4460` sets it each frame while active; the other two reset its state and slot 1 (likely its start and stop `[NEEDS VERIFICATION]`) |
| 2 | `0x6d9ab0`, `0x6d9bc0`, `0x6da220` | unnamed |
| 3 | `fldCharaAct_Encount::vf3` (`0x615e60`) | a rate from `0x17c5e58`, force 0 |
| 4 | none | no readable writer |
| 5 | none (setters skip slot 5's push) | `0xfdaf10`'s paused byte; the camp's paused byte |

`0x5e6a50`'s other references, `0x2548424` and `0x254847c` in `.udata`, sit among the unwind records the `.xcode`
table points to (`0x254840c`–`0x2548478`), not in a pointer table. `0x5e6930` is called only for slot 0. Slot 4 is the free one in readable code; `.text1` writing it is
`[NEEDS VERIFICATION]`, though the live read saw it unpaused at 1.0 in free roam and with the camp open.

### `0x5e6a50`'s guards

It returns without writing when the singleton is null, when the slot is −1, or when the rate is above 1.0
(`0x17c3210`). It skips the push for slot 5, and when `[0x2ee7510]` or its `+0x20` is null. So a call outside the field
is harmless as far as decoded.

## Recommendation

On F2 open in the field, call `0x5e6a50(4, 0.0f, 1)`; on F2 close, `0x5e6a50(4, 1.0f, 1)`. Through the hook loader's
build check, as a call, not a patch. Restoring 1.0 is safe alongside other slots: the setter pushes the minimum, so an
encounter's slot 3 or the camp's paused bytes still win.

Risks:

- **A reset under the menu.** `0x5e66f0` sets every slot back to 1.0 and is called only from `.text1`. If an event,
  cutscene or scene change calls it while F2 is open, enemies resume under the menu. Read slot 4's `+0xc` each frame
  while F2 is open and call again if it isn't 0.0.
- **A close never sent.** If the menu closes by any path that skips the close call (a battle starting, a scene change,
  the mod unloading), slot 4 stays at 0.0 and the field stays frozen. The close must run on every exit, and the
  field-entry path should restore 1.0 if slot 4 isn't.
- **Not what the camp does.** A 0.0 rate still runs every subsystem with zero or unscaled time; the camp skips them.
  Unscaled subsystems (`0x5ed050` at `world+0x28`, the managers at globals `0x2ee7770`–`0x2ee7790`, whatever they
  are `[NEEDS VERIFICATION]`) keep going, and
  `0x5e6ca0` (called from `.text1`) can push a rate to units without touching a slot.
- **Script time.** `FldGetDeltaTime` returns 0 too, so field scripts timed by it wait while F2 is open.

## In-game checks

1. Near a patrolling enemy, open F2 with the call above: does the enemy stop moving, and does its sight still detect
   the player (walk into its cone with F2 open, if the menu lets the player move)? Close F2: does it resume?
2. With the inspector, read slot 4 after a cutscene and after a battle, to see whether the game ever writes it.

## Steps

1. Game exe SHA-256 checked against the build above; the shared Ghidra 12.2 project (`scripts/dev/ghidra.ps1`,
   JDK 25.0.5) in `out/ghidra/`.
2. `global 0x2ee76c8`; `callers` of `0x5e6480`, `0x5e66f0`, `0x5e6640`, `0x5e6590`, `0x5e64c0`, `0x5e6ca0`,
   `0x5e6830`, `0x5e6e20`, `0x5e69c0`, `0x5e3fd0`, `0xfdaf10`, `0x5e6a50`; `offset 0x4` in `0x5e60d0`, `0x5e66f0`,
   `0x5e6930`, `0x5e6a50`, `0x5e6ca0`; `disasm` of `0x5e6590`, `0x5e6a50`, `0x5f0310`, `0x5f11a0`, `0x5f1210`,
   `0x5e3fd0`, `0x5e6830`, `0x5e69c0`, `0xfdaf10`, `0x5f4460` and every `0x5e6a50` caller; `decompile` of `0x5e6480`,
   `0x5e6640`, `0x6961d0`; `vtable 0x1801a80`.
3. Section table read from the exe's PE header (PowerShell): `.ecode` from `0x1000`, `.text1` from `0x36c5000`,
   `.xcode` from `0x14c08000`. The `.xcode` table at `0x14c390f8`–`0x14c39248` and the stub gaps
   (`0x5e62c0`–`0x5e6480`, `0x5e6826`–`0x5e6930`, `0x5e69bd`–`0x5e6a50`, `0x5e6dd0`–`0x5e6e40`) read as raw bytes
   from the file (`.ecode` file offset = RVA − `0x1000` + `0x600`; `.xcode` = RVA − `0x14c08000` + `0x142b0a00`).
4. "The live read" is the inspector read posted on
   [#955](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/955) on 2026-12-01 (Debug build, this game
   build): `pwsh scripts/dev/session.ps1 inspect` on `[base+0x2ee76c8]`'s six slots from `+0x20`, in free roam and with
   the camp menu open. Free roam: all unpaused at 1.0/1.0. Camp: slots 0 and 5 paused, rates still 1.0.
