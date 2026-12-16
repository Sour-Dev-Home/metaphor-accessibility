# The engine keeps its running tasks in named, linked lists at fixed globals, which memory reads alone can walk

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`opengfd-task-system-2026-12-16.md`](../raw-sources/opengfd-task-system-2026-12-16.md) (the layout to
  check); builds on [`battle-synthesis-hold-static.md`](battle-synthesis-hold-static.md)
- **Functions:**
  - TaskFindByName | 0x1070220 | .ecode | Menus | read | Walks the updating list, then the waiting list, for the task with a name; its load at `+0xa` names the updating list. | finding; src/Metaphor.Core/hook-signatures.json
  - TaskExists | 0x10701a0 | .ecode | Menus | known only | Whether a task is still in the list its state names, by its id at `+0xb0`. | finding
  - TaskUpdateAll | 0x1070490 | .ecode | Menus | known only | Runs each frame: starts waiting tasks, calls each updating task's update function, ends the ones that return -1. | finding
  - TaskEnd | 0x1070030 | .ecode | Menus | known only | Puts a task and its children on the ending list and sets state 3. | finding
  - TaskWaitingDetach | 0x1070d90 | .ecode | Menus | known only | Takes a task off the waiting list, clearing its links. | finding
  - NameCompare | 0x10738b0 | .ecode | Menus | known only | Compares a name's characters, through the pointer at its `+0x8`, with a NUL-terminated string. | finding
  - UpdatingTasks | 0x2f12db0 | .debug | Menus | read | The pointer the game starts from to walk the tasks updated each frame. | finding
  - WaitingTasks | 0x2f12da0 | .debug | Menus | read | The pointer the game starts from to walk the tasks waiting to start. | finding

For #2058. OpenGFD's task layout and lists hold on this build: every field the walk needs is used at its offset by
readable `.ecode` code, and the lists start at fixed addresses in `.debug`. So the live inspector can list the running
tasks' names with no hook and no call. Nobody has read the list in the running game yet `[NEEDS VERIFICATION]`.

## Evidence

**The globals.** OpenGFD's pattern for the engine's global matches once in `.ecode`, at `0x110cf5a`, and names
`0x2f0d558`, so the global is at `0x2f0d540`. (A second match in `.text1` names an address inside `.text1` and is
chance.) The task block starts at its `+0x5850`, `0x2f12d90`, in OpenGFD's order. The code reads the list ends OpenGFD
calls tails:

| Address | OpenGFD's field | Who shows it |
|---|---|---|
| `0x2f12da0` | begin tail | `TaskFindByName`, `TaskUpdateAll`, `TaskWaitingDetach` |
| `0x2f12db0` | update tail | `TaskFindByName`, `TaskExists`, `TaskUpdateAll` |
| `0x2f12dd0` | end tail | `TaskExists`, `TaskUpdateAll` |
| `0x2f12e08` | current task | `TaskUpdateAll` sets it before each update call |
| `0x2f12e10` | lock | a spin lock (`0x10c2200`) taken around each link change |

**The task.**

| Offset | Holds | Who shows it |
|---|---|---|
| `+0x0` | state: 1 waiting, 2 updating, 3 ending | `TaskExists` picks the list by it; `TaskUpdateAll`, `TaskEnd` |
| `+0x18` | pointer to the name's characters | `TaskFindByName` passes `task+0x10` to `NameCompare`, which reads its `+0x8` |
| `+0x30` | update function | `TaskUpdateAll` calls it with the task |
| `+0x48` | work pointer | `SynthesisHoldProbe`, seen live on 2026-12-04 (below) |
| `+0x68`, `+0x70` | waiting list: next in the walk, the one before | `TaskFindByName`; `TaskWaitingDetach` |
| `+0x78`, `+0x80` | updating list: next in the walk, the one before | `TaskFindByName`; the detach at the end of `TaskUpdateAll` |
| `+0xb0` | id | `TaskExists` |

- **Links go both ways.** Both detaches write the start pointer when the task has nothing before it (`+0x70` or
  `+0x80` is 0), and otherwise the link of the one before. So the first task's back link is 0 and every other task's
  back link names the task before it, which a reader can check at each step.
- **The updating list holds every task that is updated.** `TaskUpdateAll` calls the update function only for tasks on
  it, and doesn't follow child links. A task drawn or kept without an update is there only if its start puts it there;
  that code (`0x114c0120`) is `.text1` and wasn't opened `[NEEDS VERIFICATION]`.
- **-1 ends a task.** `TaskUpdateAll` calls `TaskEnd` when the update function returns -1 and goes on at 0, which
  settles the contract `battle-synthesis-hold-static.md` left open.
- **The id is never given twice.** OpenGFD counts it up (`global_xrd759.rs:105-108`); the code that gives it here is
  in `.text1` `[NEEDS VERIFICATION]`.

**In memory.** The saved sessions don't hold these lists: a recording keeps what crossed into the mod, not memory (ADR
0035), and no inspector log reads these addresses. The one live sign is the Synthesis probe's log of 2026-12-04, where
the pointer at `task+0x48` was the sequence, in state 0, for two tasks.

## Reading it safely

- **Location.** `TaskFindByName`'s first bytes match once in `.ecode`; the loader finds them behind the build check and
  decodes the load at `+0xa` (`TaskListGlobal`). The waiting list's pointer is 0x10 before it; the same function's
  load at `+0x39` names it. The signature also spans the instructions with `+0x10`, `+0x78` and `+0x68`, so a build
  that moves those fields doesn't match.
- **Threads.** The inspector reads on its own pipe thread while the game's thread changes the lists. Taking the game's
  lock would be a write, so the reader doesn't: it copies each task whole through `ReadProcessMemory`, which fails
  instead of faulting, checks the state and the back link, stops at a task seen before or past 1,024, and accepts a
  list only when two walks in a row agree on every address, id and name. It gives up after 8 walks. The worst case is
  an `err` answer or a wrong name; the game is never touched.

## Steps

1. Read OpenGFD at the commit in the source note; worked out the offsets from its field order.
2. Searched the exe's sections for the global's pattern, and `.ecode` for rip-relative operands into the global's
   `+0x5600` to `+0x5c00`, with a throwaway Python 3 script that reads the file on disk.
3. Ghidra 12.2 with JDK 25.0.5+8, the shared project, 2026-12-16, `pwsh scripts/dev/ghidra.ps1 batch`: `decompile` of
   `0x363aa0`, `0x10701a0`, `0x1070220`, `0x1070490`, `0x1070030`, `0x10709a0`, `0x1070d90`, `0x10738b0`, `0x10c2200`;
   `disasm 0x1070220`; `global` of `0x2f12da0` and `0x2f12db0`; `callers 0x1070490`. The search by id at `0x10702b0` is a
   jump into `.text1`, so nothing here rests on it.
4. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" 0x1070210 152` for the
   signature, then the tool without options: `TaskFindByName: 1 match`.
