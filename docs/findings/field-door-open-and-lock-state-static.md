# A door is shut while its model plays motion 0, and the game keeps "found locked" per door in the save

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archive (CPK) offline with `tools/Metaphor.CpkExtract`, output kept out of the repository
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md),
  [`squirrel-3-opcodes-2026-12-05.md`](../raw-sources/squirrel-3-opcodes-2026-12-05.md),
  [`field-interaction-prompt-static.md`](field-interaction-prompt-static.md),
  [`field-door-positions-static.md`](field-door-positions-static.md)
- **Functions:**
  - fldGmcDoor::vf3 | 0x699d50 | .ecode | Field | known only | The door's update: notes whether its motion isn't 0, then gives or takes the action prompt. | finding
  - fldGmcDoor canPrompt | 0x6987d0 | .ecode | Field | known only | Whether a door may take the prompt: never while its motion isn't 0. | finding
  - fldGmcDoor lock state | 0x698e00 | .ecode | Field | known only | The saved lock state of a door, what FldDoorGetLockState returns. | finding
  - saved door lock bits | 0x70feb0 | .ecode | Field | known only | Looks a door up in a saved map's doors and returns its two bits. | finding

For #2056. The game holds two separate answers for a door. **Whether it still has to be opened** is the motion its model
plays: 0 at rest, anything else opening or opened. **Whether it was found locked** is a two-bit number kept with the save
for each door: 1 locked, 2 unlocked, 0 neither. Both can be read without a hook or a call. Nothing here has been seen in
memory yet: the mod reads the state with each door, and says it behind the setting `field.shutDoors`
(testing until it passed by ear on 2026-12-17, #2154).

## Evidence

### 1. The prompt is offered only at motion 0

`fldGmcDoor::vf3` (`0x699d50`) runs on each update of a door that is set up (`+0xa50`). It asks `0x96e750(door+0x10, 0)`
for the motion on the model's first track and keeps "isn't 0" in the byte `+0x28c0`. `0x6987d0`, which decides whether the
door may take the action prompt, starts with that byte and says no while it is set. Then come the player's state, the reach
test (`vf44`) and clear lines of sight. When everything holds, `0x699970` hands the prompt over and `+0x28cc` becomes 1;
a confirm (`0x63b9a0`) acts on the door whose `+0x28cc` is set.

So a door at any other motion can't be opened, and one at motion 0 is one the game still offers to open. **"Shut" in this
note and in the mod means that.** That motion 0 looks shut on screen for every door model is `[NEEDS VERIFICATION]`.

The motion's chain, each step from the code that takes it:

| Step | Read | From |
|---|---|---|
| Model, and whether it has loaded | pointer `door+0x28`, byte `door+0xa0` | `0x96e750` |
| Motion player | pointer `model+0x70` | `0x1079a40` |
| In use | bit number `u8 +0x66` of the `u16 +0x64` | `0x108dc10` |
| Motion | `int +0x20` | `0x108dc10` |

With no model, no player or an unused track the answer is **-1**, which the byte `+0x28c0` can't tell from "opened". The mod
therefore reads the motion and not the byte, and takes -1 as unknown. This is Unseen Desire's warning about Persona 5 Royal
(no motion doesn't mean shut), and it holds here by the game's own code.

### 2. The scripts' action numbers agree

Every field script opens a door with `FldDoorSetAction(door, action)` (`0x8db060`). Over the archive's scripts:

| Action | Who asks for it |
|---|---|
| 1, 2 | The shared open functions: `DNG_G_DoorGetOpenDoorActionID` returns 2 when `FldDoorIsPlayerInFront`, else 1 |
| 3, 4 | A field's `setup` and `pre_fadein_init`, some behind a story flag: doors that are already open on arrival |
| 0 | After a scene, or before a map change through the door |

On load `fldGmcDoor::vf7` (`0x69a430`) chooses action 0, 3 or 4 from a state it gets from `.text1`, so an opened door is
put back open. The action is carried out in `.text1` too, so which motion each action plays isn't read: action 0 being
motion 0 is an inference from section 1 (a door that isn't open must be able to take the prompt) `[NEEDS VERIFICATION]`.

### 3. The lock state is what the player has found out

`FldDoorGetLockState` (`0x8dac70`) returns `0x698e00(door)`. The scripts say what its numbers mean:

- `DNG_G_Doorlocked` says the line `MES_dng_global_locked_01` and sets **1**, or with its other argument sets **2**.
- `DNG_G_LockedDoorAccess`, a door locked from one side, says `MES_dng_global_locked_02` and sets 1 when tried from the
  wrong side, and says `MES_dng_global_unlock_01`, sets 2 and opens it from the other.

The game shows 1 as locked itself: `0x699970` gives the prompt type 3 in place of 1 and the door's other label, and
`0x6cf490` (`fldMapIcon.cpp`) marks the door's map icon. But 1 is **memory, not a test**: a locked door never tried is 0, and
a one-way door found locked stays 1 when the player comes round to the side it opens from. So the mod says "marked locked",
never that the door can't be opened, and 0 says nothing.

| Step | Read | From |
|---|---|---|
| Saved maps | `[[0x272e310]+0xac368]+0xa8`, a list | `0x698e00` |
| A list | holder `+0xa0`; begin `+0x10`, end `+0x18`; entries of `0x38`, a pointer at `+0x30` | `0x712570`, `0x70feb0` |
| This map | the entry whose `int [+0xa0]` is the field database's `+0x48`; its doors at `+0x148` | `0x712400`, `0x698e00` |
| This door | the entry whose first `int` is bits 36 to 51 of the door's layout row | `0x698e00` |
| Lock state | two bits at twice the entry's place, in the bytes at `doors+0x110` | `0x70feb0` |

The game adds an entry that is missing; the mod reads a missing one as 0. The layout row is the `u64` at `[door+0x20]`:
`FldDoorGetResScrID` (`0x8dacb0`) reads the door's resource number from that pointer, and `0x8844f0` takes a row as a door's
when its top 6 bits are `0xe`, which the mod checks first. The game looks the row up by the layout index (`+0x2888`)
through a stub into `.text1`; that this is the same row is `[NEEDS VERIFICATION]`.

### 4. Finding doors and joining them to our data

Doors are in the unit manager's list at `+0x158`, as the mod already walks it
([field actors](../raw-sources/field-actors-2026-11-16.md)). A door stands at its `.doortbl` row's position
([positions](field-door-positions-static.md)), so the state joins to our map data by position, or by the link row
(`+0x28c4`).

### 5. The recordings hold no check

None of the saved sessions read a door's memory past its position, link and layout (the chests' captures did), and the
words of the door prompts never pass the mod's text hooks. So motion, lock and prompt are unconfirmed.

## What would settle it

A dev-mode session logs `door state map= id= at= motion= lock= prompt=` for each door as it changes. Expected at a door
that opens: `motion=0 prompt=0`, then `motion=0 prompt=1` in reach, then a motion above 0 once it is open, still above 0 on
coming back after a map change. At a locked door: `lock=0` before trying it, `lock=1` after.

To look by hand, `rtti` a unit of the manager's `+0x158` list, then `read` its `+0x28` pointer, that object's `+0x70`
pointer, and 4 bytes at that one's `+0x20`.

## Steps

Ghidra 12.2 with JDK 25.0.5+8, the shared project of the build above, .NET SDK 9.0, Python 3.12, 2026-12-16.

1. `pwsh scripts/dev/ghidra.ps1 batch` with `vtable app::fld::fldGmcDoor`; `decompile` of `0x699d50`, `0x6987d0`,
   `0x699970`, `0x69a430`, `0x698e00`, `0x8dac70`, `0x8db060`, `0x8dacb0`, `0x8844f0`, `0x712570`, `0x712400`, `0x6cf490`,
   `0x63b9a0`; `disasm` of `0x96e750`, `0x1079a40`, `0x108dc10`, `0x3b0b20`, `0x70feb0`; `offset 0x28c0`, `0x28cc`.
   Ghidra follows some `.ecode` jump stubs into `.text1` by itself (`fldGmcDoor::vf5`); nothing here rests on those
   bodies.
2. `tools/Metaphor.CpkExtract` listed `base.cpk` and extracted its 2,342 `.cnut` and `.doortbl` files.
3. A throwaway Python reader of the `.cnut` layout (as `SquirrelScript` reads it) listed the constant arguments of every
   `FldDoorSetAction`, `FldDoorSetLockState` and `FldDoorSetAnim` call, and printed the instructions of the `DNG_G_`
   functions named above from `script/door/door_0150_002.cnut`.
4. `grep` over the saved session logs for `fldGmcDoor`, `kind=Door` and the prompt labels.

Idea: Unseen Desire, a Persona 5 Royal accessibility mod (github.com/AquaRose7/unseen-desire, GPL-3.0, commit
`a849efc9baa7fd12f665f66d782ebe139b64c199`, `p5r.accessibility/Native/DoorModels.cs` lines 6-10), reads a door as the
game's own prompt does. No code or offset was taken.
