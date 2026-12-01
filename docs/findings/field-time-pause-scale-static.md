# The field runs on a six-slot speed scale, `fldTimePause`; a slot set to 0 is the likeliest pause the mod can ask for

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`field-player-frame-hook-static.md`](field-player-frame-hook-static.md),
  [`enemy-stun-break-and-battle-condition-static.md`](enemy-stun-break-and-battle-condition-static.md),
  [`menu-animation-speed-static.md`](menu-animation-speed-static.md)
- **Functions:**
  - fldTimePause | 0x2ee76c8 | .debug | Field | known only | The global holding the field's speed-scale singleton (RTTI `.?AVfldTimePause@fld@app@@`, vtable `0x1801a80`). | finding
  - unnamed, at 0x5e6a50 | 0x5e6a50 | .ecode | Field | known only | Sets one slot's second rate (`+0xc`) and pushes the smallest rate to every field unit. | finding
  - unnamed, at 0x5e6930 | 0x5e6930 | .ecode | Field | known only | Sets one slot's first rate (`+0x8`); `FldSetSceneSpeedRate` calls it for slot 0. | finding
  - unnamed, at 0x5e6590 | 0x5e6590 | .ecode | Field | known only | The smallest second rate over the slots, 0 for a paused slot. | finding
  - unnamed, at 0x5e64c0 | 0x5e64c0 | .ecode | Field | known only | The smallest first rate over the slots, 0 for a paused slot. | finding
  - unnamed, at 0x5e6640 | 0x5e6640 | .ecode | Field | known only | Whether a slot (or any, for −1) has its paused byte set. | finding
  - unnamed, at 0x5e66f0 | 0x5e66f0 | .ecode | Field | known only | Resets every slot to unpaused, rates 1.0, and pushes the result. | finding
  - FldGetDeltaTime | 0x8de6e0 | .ecode | Field | known only | Script function: the frame delta times both smallest rates. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md
  - FldEnemyAllSetAnimPause | 0x8dba10 | .ecode | Field | known only | Script function: pauses or resumes each field enemy's animation player only. | finding; docs/raw-sources/squirrel-script-functions-all-2026-11-16.md

For #955. The field update scales its frame time by a singleton, `fldTimePause`, which holds six 16-byte slots: a
paused byte and two rates each. The field takes the smallest rate over the slots, and a paused slot counts as 0, so
one slot at 0 stops scaled field time. `0x5e6a50` sets a slot's rate from readable `.ecode` and the game itself calls
it (the encounter action among others), so calling it with 0 on the settings menu's open and 1.0 on its close is the
cleanest lead. Whether that stops enemy AI, and which slot is free, is `[NEEDS VERIFICATION]`. The two pause
functions in the script list pause only enemy animations and footprints.

## Evidence

### The singleton

The array is `fw::StaticArray<fldTimePause::Param, 6>` (RTTI `.?AV?$StaticArray@UParam@fldTimePause@fld@app@@$05@fw@@`,
`$05` being 6), reached through the singleton's member at `+0x10` with its count at `+0x18`. Each 16-byte slot:

| Offset | Meaning | From |
|---|---|---|
| `+0x0` | `int` id, compared with the query's argument | `0x5e64c0`, `0x5e6590`, `0x5e6640` |
| `+0x4` | paused byte: when set, the slot counts as rate 0 | the `vpcmpeqd` on it before each minimum |
| `+0x8` | first rate (`float`, at most 1.0) | written by `0x5e6930` |
| `+0xc` | second rate (`float`, at most 1.0) | written by `0x5e6a50` |

The cap both setters check is the float at `0x17c3210`, which reads 1.0 in the exe file; the resets write `0x3f800000`
(1.0). Singleton `+0x8` keeps the last smallest first rate and `+0xc` the last smallest second rate.

### Who reads the rates

- **The field frame.** `fldScene_Idle::vf3` (`0x5f0310`, the free-roam frame hook of
  [`field-player-frame-hook-static.md`](field-player-frame-hook-static.md)) multiplies the frame time by `0x5e6570()`
  (a clock object's scale, `0x107f2f0(0)` then `0x1091ef0`) and by `0x5e6590(-1)`, then passes the product to the
  field's subsystems (`0x576410`, `0x6961d0`, `0x576890`, `0x5f4460`); others get the unscaled time. Which subsystem
  moves enemies is `[NEEDS VERIFICATION]`.
- **Slot 5 is special.** `vf3` asks `0x5e6640(5)` early and, when slot 5 is paused, takes a separate branch. Both
  setters skip their propagation for slot 5.
- **`FldGetDeltaTime`** (`0x8de6e0`) returns `0x5e64c0(-1)` × `FrameDelta` × `0x5e6590(-1)`; `FrameDelta` is
  `0x1070ef0` ([menu animation note](menu-animation-speed-static.md)).

### Who writes them

- **`0x5e6a50(slot, rate, force)`** writes `+0xc`. When the slot isn't 5, it recomputes the smallest second rate and,
  if it changed or `force` is set, pushes it through `0x972a30` and `0x5fc080` to the first unit of `fldWorld`'s unit
  manager (`[[0x2ee7510]+0x20]`) and to the units in its lists at `+0x18`, `+0x58` and `+0x98` (`plVar8[0x13..0x14]`
  in the full decompile). Readable callers (`callers
  0x5e6a50`): `0x5f4460` and `0x5f45a0`, `0x5f4310`, `0x6d9ab0`, `0x6d9bc0`, `0x6da220`, `0x613070`, and
  `fldCharaAct_Encount::vf3` (`0x615e60`), which suggests the encounter slows the field `[NEEDS VERIFICATION]`.
- **`0x5e6ca0(rate, force)`** pushes a rate to the same three lists without touching a slot.
- **`0x5e6930(slot, rate, force)`** writes `+0x8`, then for slots other than 5 recomputes the minimum and calls a stub
  into `.text1` (`0x6c56050`). Its one readable caller is `FldSetSceneSpeedRate` (`0x8e9640`), which passes slot 0 and force 0 (`disasm 0x8e9640`: `XOR ECX`, `XOR R8D`,
  `JMP 0x5e6930`).
- **`0x5e66f0`** and the singleton's teardown `0x5e60d0` reset every slot: unpaused, both rates 1.0. They push the
  smallest first rate to the clock object (`0x1091ee0`) and tell the field background (`0x578050`) whether it is 0.
- **The paused byte's writer** is in `.text1`, reached through the stub `0x5e6830(slot, paused)`; readable code only
  clears it ([`field-pause-byte-setter-and-free-slot-static.md`](field-pause-byte-setter-and-free-slot-static.md)).
- **The camp menu.** `fldScene_Camp::vf1` (`0x5f11a0`, enter) is a jump into `.text1`, and `vf2` (`0x5f1210`, exit)
  jumps to the stub `0x5e3fd0` (into `.text1` at `0x6bf2ff0`) with `(0, 1.0)`. A live read found the camp sets the paused
  byte on slots 0 and 5, not a rate ([follow-up](field-pause-byte-setter-and-free-slot-static.md)).

### The two script pauses, and why not

- **`FldEnemyAllSetAnimPause`** (`0x8dba10`) walks the field enemy list (`[[0x2ee7510]+0x20]+0x18` to `+0x20`, the list
  of [`enemy-stun-break-and-battle-condition-static.md`](enemy-stun-break-and-battle-condition-static.md)) and calls
  `0x972720` on each enemy `+0x10`. That pauses its animation player (`0x108df80`) or resumes it through a thunk into
  `.text1` (target RVA `0x117ff490`). By its name and body it touches animation only, and resuming goes through `.text1`.
- **`FldFootPrintSetIsPause`** (`0x8de280`) writes a byte at `+0x80` of the object at `0x2ee76f8`: footprints only.

### Feasibility

| Route | `.text1`? | Verdict |
|---|---|---|
| Call `0x5e6a50(free slot, 0.0, 1)` on open, `(slot, 1.0, 1)` on close | No, as far as decoded | Best lead; a call through the hook loader's build check, no patch |
| Call `0x5e6930(0, 0.0, 0)` as `FldSetSceneSpeedRate` does | Calls a `.text1` stub after writing | Works by calling, not hooking, but runs protected code |
| `FldEnemyAllSetAnimPause` | Resume path | Animations only; rejected |
| Open the game's camp menu | Unknown | No pinned hook; rejected for now |

## In-game checks

1. With the inspector, read `[base+0x2ee76c8]` and its six slots in the field, then with the camp menu open: which
   slot's paused byte or rate changes settles what the camp does and which slots the game uses.
2. In a dev build, call `0x5e6a50` with an unused slot and 0.0 near a patrolling enemy: does it stop moving, does its
   sight cone stop, does the player stop? Then 1.0: does everything resume? By ear, with NVDA on.
3. Whether `0x5e6a50`'s propagation fights a later encounter or event that sets the same slot.

## Steps

1. Game exe SHA-256 checked against the build above (PowerShell `Get-FileHash`); the shared Ghidra project used is
   the only one in `out/ghidra/`, the folder named after that hash.
2. Shared Ghidra 12.2 project (`scripts/dev/ghidra.ps1`, JDK 25.0.5): `decompile` of `0x5e60d0`, `0x5e64c0`,
   `0x5e6570`, `0x5e6590`, `0x5e6640`, `0x5e66f0`, `0x5e6930`, `0x5e6a50`, `0x5e6ca0`, `0x5e6480`, `0x8e9640`,
   `0x8de6e0`, `0x8dba10`, `0x8de280`, `0x972720`, `0x5f0310`, `0x5f11a0`, `0x5f1210`, `0x5f1220`; `callers` of
   `0x5e60d0`, `0x5e6590`, `0x5e6640`, `0x5e6930`, `0x5e6a50`, `0x5e6480`; `global` of `0x2ee76c8` and `0x1801a80`;
   `vtable` of `0x1801a80`, `0x1801f38`, `0x1801ca0`.
3. `FldSetSceneSpeedRate`'s address from the script list: `0x8e9649`, `0x5e6930`'s caller, falls in the function
   registered at `0x8e9640`.
4. The float at `0x17c3210` read from the exe file (file offset = RVA − `0x17c0000` + `0x17bee00`).
