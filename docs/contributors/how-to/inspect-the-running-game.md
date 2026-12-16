# Inspect the running game

The mod in dev mode can answer read-only questions about the game's memory while you play: read bytes at an
address or pointer path, name an object's class, and watch addresses for changes. An agent asks through
[`scripts/dev/session.ps1 inspect`](../../../scripts/dev/session.ps1), so a finding can be checked at once instead of after
the next capture. No debugger is attached ([ground rule 5](../../../AGENTS.md#ground-rules)).

The inspector ([`LiveInspector.cs`](../../../src/Metaphor.Hooks/LiveInspector.cs), #291) is in every build but opens
its pipe only in dev mode and with its opt-in file (`InspectorSwitch`), which an architecture rule checks
([ADR 0034](../../adr/0034-one-build-with-a-hidden-dev-mode.md)). It listens on the local named pipe
`\\.\pipe\metaphor-accessibility-inspector`, which only the user running the game can open and which refuses network
clients. Every read goes through `ModuleMemoryReader`; no command writes memory, calls game code or hooks anything.
Reloaded-II's log and `report-log.txt` record only that it listens and when a client connects or leaves, never what
was read.

## Turn it on

1. Start a session with its opt-in, which adds `opt-in-inspector.txt` to the deployed mod's folder for that
   session ([run](deploy-a-dev-build.md#run)):

   ```powershell
   pwsh scripts/dev/session.ps1 run -Seconds 3600 -OptIn inspector
   ```

   Without dev mode (`dev-mode.txt`, which every session deploy writes) the mod ignores the file.
2. Reloaded-II's log says `live inspector: listening on \\.\pipe\metaphor-accessibility-inspector`, and
   `pwsh scripts/dev/session.ps1 status` says `inspector: listening`.

It stops with the game, and the session removes the opt-in file when it ends.

## Ask it

In a second terminal while the game runs:

```powershell
pwsh scripts/dev/session.ps1 inspect 'base' 'read base+0x1000 16' 'follow base+0x2a8f0 0x8 0x10'
```

Each argument is one request, sent in order on one connection; each prints one line, `ok ...` or `err ...`, and a last
line sums up, `ok: ...` or `failed: ...`. It exits 0 when every answer is `ok`, 1 when one is `err`, and 2 when there is
no inspector to reach (not running, not opted in, no dev mode, or another client connected: it serves one at a
time).

## Commands

`<addr>` is `0x` and hex digits, or `base+0x` and hex digits for an address in the game's exe. `<offset>` is `0x` and
hex digits, with an optional leading `-`. `<count>` is decimal or `0x` hex. An unknown command is refused with
`err unknown command; try help`, bad arguments with `err usage: ...`, a line with bytes outside printable ASCII with
`err not printable ASCII`, and a line over 512 bytes with `err line too long`, which also ends the connection. A
response never spans lines: a control character in it, such as one in a class name read from memory, comes back as
`?`.

| Request | Answer |
|---|---|
| `help` | the commands |
| `base` | `ok <exe base> <exe size>` |
| `read <addr> <count>` | `ok <hex bytes>`, up to 4096 bytes; `err unreadable` when any byte can't be read, or lies on a page that isn't committed, readable and free of a guard (the mod checks with `VirtualQuery` first, so a guard page is left as it was) |
| `follow <addr> <offset>...` | `ok <addr>`: for each offset, reads the pointer at the current address and adds the offset, so `follow A 0x8 0x10` is `[[A]+0x8]+0x10`; up to 16 offsets; `err unreadable at step <n> (<addr>)` |
| `rtti <addr>` | `ok <class>`: the class of the object at `<addr>` from its vtable's run-time type information, as [`RttiName`](../../../src/Metaphor.Core/RttiName.cs) reads it; `err no class` |
| `watch <addr> <count>` | `ok <id>`: remembers up to 256 bytes at `<addr>`; up to 64 watches |
| `watches` | `ok <id>=<addr>+<count> ...` |
| `changes` | `ok <id>=<hex bytes or unreadable> ...`: each watch whose bytes changed since it was set or last reported |
| `unwatch <id>` | `ok`, or `err no watch <id>` |
| `tasks` | `ok <n> tasks: "<name>" "<name>" x<count> ...`: the names of the tasks the game is running, in order, and remembers them |
| `taskchanges` | `ok +"<name>" ... -"<name>" ...`: the tasks that started and ended since the last `tasks` or `taskchanges`; a bare `ok` when none did |

Watches stay in the mod until the game exits, so `watch` in one run of the script and `changes` in a later one report
what changed in between. The last task list stays the same way.

## Find a screen by its tasks

The engine runs its work, screens included, as named tasks
([finding](../../findings/engine-task-list-static.md), #2058). What starts as a screen opens can name one the mod
doesn't recognise yet, above all one without a cursor class:

1. Just before the screen opens: `inspect tasks`.
2. With it open: `inspect taskchanges`. The `+` names started since.
3. With it closed: `inspect taskchanges`. The ones that were the screen's come back with `-`.

Some tasks come and go on their own, so do it twice and keep the names both runs share. To search the exe for a name
afterwards, see [query the Ghidra project](query-the-ghidra-project.md).

Both commands answer `err` rather than guess: when the loader didn't locate the list on this game build, when a pointer
is bad or the list loops, or when the list kept changing while it was read (ask again). A name is cut at 64 characters,
with `?` for anything outside printable ASCII, and a long reply ends by counting the names it left out.

## Log story flags, quests and chests instead

To see what a stretch of play changes without asking, run with `-OptIn playthrough-probes` (#1598): the trail then
logs every story flag that changed at each scene start and map change, each quest's state change, chests opened or
left unopened, each BGM cue or playback change, and the follower map's candidate absence bytes when the Followers
list opens and whenever a follower's bytes change (#196) ([its lines](fit-objective-markers.md#4-read-the-trail-of-where-you-went)). Like the inspector it only
reads, through `ModuleMemoryReader`, and runs only in dev mode. Both opt-ins can run together.

## What it doesn't do

- It doesn't log or keep what it reads; what you print is yours to keep out of commits, like any capture
  ([ground rule 4](../../../AGENTS.md#ground-rules)). Game text read with `read` is game content.
- It doesn't stop the game or wait for a frame: two reads see memory at two moments.
- A client that connects and sends nothing holds the pipe until it closes. Only your own user can connect.
