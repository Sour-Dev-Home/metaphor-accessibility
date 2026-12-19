---
status: accepted
---

# Dev-mode recordings, taken at the composition boundary, in three privacy tiers

Decided by the maintainer on 2026-12-09 ([#1872](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1872),
Oracle 4); this records the format and tiers the decisions there need. With dev mode on
([ADR 0034](0034-one-build-with-a-hidden-dev-mode.md)), the mod keeps what crossed into and out of it over the last
three minutes, and F8 saves it beside the report log, so an agent can replay a bug without the game.

## What is recorded, and where

At the boundary between the hook layer and the composed mod ([ADR 0026](0026-a-plain-composition-project-wires-the-features.md)),
so no feature changes:

- **Reads:** every game read the composition is handed (`GameReads`), each through a decorator in
  `RecordedReads` that asks an `IReadBoundary` for the value: recording, it reads the game and writes the value down;
  replaying, it answers from the recording. Each interface member, defaults included, is forwarded, which a test
  checks. A read is written only when its value changes. The input frame's game state reads go the same way, and so
  does the speech backend's state (`GameReads.Speech`: speaking, cuts, whether its end is estimated), which the speech
  policy holds and drops by (#1872).
- **Timers:** each firing of a timer the mod runs on `GameReads.Timers` (the speech policy's poll, the holds, the
  features' waits), as an event `Timer.<type that made it>` before its callback (`RecordedTimers`).
- **Hook events:** the message events and the cursor's inputs, heard by an observer joined first, so an event's
  entry comes before the reads its handling makes.
- **Input:** each pad, stick, keyboard and window-message read the input frame takes, before any control does.
- **Outputs:** each announcement that reaches the speech backend, and each cue played (a held tone when it changes).
- **Header and settings:** the mod's commit, the game build's SHA-256, whether testing features are on, the mod's
  clock (`GameReads.Clock`) as the recording starts, and the settings file's text at each load and reload. The clock
  is also a read (`Clock`, #1872): it steps about every 16 ms, so it is written at most about 64 times a second, and a
  check due every so many milliseconds runs on the frames it says, which the entries' own times can't find.
- **Port calls:** each call the hook layer makes straight into a module (the battle observers, name entry, the
  layouts, the menus' and field's hooks) goes through `ModPorts`, which the composition hands over decorated by
  `RecordedPorts`: an event `Port.<port>.<method>` with its arguments, before the module hears it. The hooks' questions
  about the mod's own state (`Any`, `Wants`) aren't recorded. A name entry frame's text is recorded as a stand-in of
  its length. The travel map's and the Archetype tree's lists are handed live views of game memory: the call is
  written without the view, and each read the list makes of it is written as a game read (`RecordedViews`). A save
  slot row is recorded as what the rows read from it, its file and place, never the record's bytes. A call whose
  arguments can't be written is written as unrecordable, so a replay stops on it. `RecordedPortsTests` fails a port
  member that is none of these, `HookPortsRuleTests` a port the hooks take past `ModPorts`, and `RecordedValuesTests`
  a value type a recording would write as `{}` or couldn't read back.
- **Drawn text** (#1916): with the opt-in text pane hook in too (`opt-in-ui-text-panes.txt`), each pane's text as the
  read `Screen.Text`, keyed by the pane's address (`DrawnText`), read where the pane's font element keeps it
  ([finding](../findings/ui-text-pane-text-static.md), #1975; recordings made before then hold pointer bytes). It is
  looked at when the pane's draw state changes and every 250 ms between, and written when it changes, so a window's kept
  state holds each pane's last text. A pane not drawn for 500 ms is written as null, found on a sweep at the next draw
  of any pane, so up to a second late. No feature reads it; the screen-against-speech diff below does.

No screenshots and no audio.

## The buffer

`RollingRecorder` keeps the last three minutes, the window capped at about 64 MB in memory and the kept state below
at about 32 MB, oldest first. Entries leaving the
window drop, except that the header, settings, message files and reads fold into a kept state by key, so a replay of
the window starts from what the mod knew. A key that doesn't fit is dropped, never left stale. `opt-in-recording.txt`
in the mod's folder keeps the whole run instead, with four times the cap. Only `DevModeLogs.Recorder` makes one
(`DevModeLogsRuleTests`); with dev mode off it hands back a recorder that keeps nothing and no seam goes in.

## The file

`recording-mark-<n>.mrec` beside the report log: gzip-compressed JSON lines. The first line is
`{"format":"metaphor-recording","version":1}`; each after it is one entry,
`{"ms":<since start>,"k":<kind>,"n":<name>,"a":<arguments, a JSON array>,"v":<value>}`. Values are
System.Text.Json by their declared type, fields included. The copy is taken on the mark's thread and written on the
thread pool; the report log notes the file, its entry count, size and time. A save that fails is also said (#1975).

## Replay and the determinism check

`tools/Metaphor.Replay` composes every feature module over reads answered from the recording (`ReplayBoundary`), with
the optional reads the recorded run had (the `reads` header), applies the settings entries, and raises each event, port
call and input in order; a delegate a port call hands in is the mod's output to the game, and the replay's does nothing,
and a view it hands in is answered from the reads after it. The mod's clock is the recorded clock reads; a recording
without them reads the clock header's value plus the raised entry's time since. No timer fires on its own: a timer entry
fires the armed timer its type made, the one due first (`ReplayTimers`); a type with no entry in the recording, as one
given a timer since, fires when due and counts as unmatched (#2101). The line the start-up says as the mod loads
isn't the composed mod's, so the check doesn't expect it. The reads an entry's handling made were written after it, so
they are taken before it is raised, but split where the live run spoke: a value that changed after a line is not seen
before it. A timer fires on a thread of its own, so its reads can be written after an input the game's thread raised
meanwhile; the ones within 1 ms of the firing are taken as the timer's too (#1991). A read with no recorded value throws
and is kept, since a feature may catch the throw. The replay counts it by name, goes on, and never invents a value
(#1983); it stops only on an entry it can't raise at all (a view or event that couldn't be written, a missing `reads`
header). An event written without some of its state can't be read back, such as a level-up's points in recordings made
before #2008: it is counted and named the same way, and not raised; so is a port
call or input whose arguments can't be read back, or a port call recorded with fewer arguments than it now takes (#2100).

A member added to a recorded type after the recording was made is unknown there (#2100): #2061's door state made every
`Field.ReadOptIn` of older recordings a missing read, since that read's arguments hold the whole view. The replay finds
a read by the members its recorded asks have (`RecordedAsks`), and gives the mod the type's own value for an unread
member (`LackedMembers`): null, or the default its constructor declares. A lacked member with neither makes the value
one the recording lacks. Each filled member is named (`newer than the recording, taken as unread: FieldUnit.Door in
Field.Read`), and the determinism check with any is not proven; `--baseline` still passes on the same lines, and names
them. So a member added to a recorded type is nullable or has its unread
value as the default; `RecordedValuesTests` fails one that isn't, against the list of those there already. An ask whose
computed member (`FieldUnit.Spoken`) comes out otherwise on the newer build is still a missing read.

A read added after the recording was made is unknown there too (#2309): #2303's `BattleParty.Tactic` made every Auto
Battle start of older recordings throw, and the line was lost with the tactic. When the recording's `mod` header names
another build than the replay's, a read named nowhere in it (the reads that leave the window are kept, so the live run
never made it) whose type is a nullable value is given null, the value the mod's own reads give when unreadable, and
named as a filled member is (`the read BattleParty.Tactic, never made in the recording`); a read of another type is
still a missing read. So a new read is a nullable value where it can be. A recording of the replay's own build, or one
with no `mod` header, is held to every read as before: there a read the live run never made is drift, so it throws and
is counted, and the determinism check is not proven either way. Any other commit counts as another build, so on one a
nullable read that drift reached, and the older build had, is named this way too, never hidden; and `--baseline` passes
on the same lines with a read filled, as with a member, and names it.

A replay also needs what the live run read outside the recording (#1991): the mod's data files (this build's own, or
`--mod-folder`'s, copied to a folder of the replay's own) and the game's archive (beside `METAPHOR_GAME_EXE`, or
`--archive`). The archive's tables load between entries, never beside them. Without either, or with an archive beside
another game build than the recording's, the tool says so and never exits 0. Save slot headers are recorded
(`SaveSlots.Read`: day, time of day, play time and level), since later saves overwrite the files. The name's stand-in,
`<name>`, has the shape of a message tag, so the replay runs on a plain word instead and prints the stand-in. Whether a
screen's cursor is still being called is recorded as an answer (`Cursors.Called`), since the calls come every frame and
repeats aren't written; for an older recording the replay works it out from the inputs and counts each as unmatched. The
wait after a press runs on the recording's time. Bytes are written as base64 broken every 32 characters, so the scrubber
doesn't take a zero-filled record for a memory dump.

The determinism check lines up what the replay said with the recording's spoken entries and lists every line only one of
them has, with its entry; a line that interrupted in one and queued in the other counts. An exception a feature throws,
file errors aside, is reported: the mod's events guard each observer, so nothing else shows it. Exit 0 means the same
lines, no unmatched read, no exception, no stop and nothing missing; anything else exits 1, `diff --replay` included. A
replay with any unmatched read prints `determinism: not proven` even when every line matched, and one `unmatched read:`
line per different read (the first 10, then the rest by name). It runs on the saved file in the tool, not inside the game: a check in the game
would run a second copy of every feature in the game's process.

A recording from the mod's start (a first event within 30 s) should pass on its own build; a difference is a recorder
bug. An F8 file made later starts mid-run: what the features had said and seen before the window isn't in it, so some
lines differ on any build. A window is therefore checked against another replay, not only the live run:

1. On the code before the fix, `Metaphor.Replay <file> --save-baseline` writes what that build says beside the recording
   (`.baseline.mrec`, game text, refused by the checks) and lists where it differs from the live run. Use the build that
   made the recording to tell the window's missing history from a later code change.
2. On the branch, `Metaphor.Replay <file> --baseline` lists only what the two builds say differently or on another
   entry, and the unmatched reads and exceptions there are more of, and exits 0 only when that is nothing.

Both replays lack the same history, so a line that changes comes from the code. What this doesn't prove: anything on the
lines the first step listed, which the live run said otherwise; what the mod would do on an unmatched read, which threw
to the feature; whether a new line is right, only that it is new; and cues, which aren't compared, so a change to a tone
or a sound shows nothing. A branch that says more or fewer lines in one entry can see a value that changed within that
entry a line early or late.

The causes found on three F8 files of 2026-12-15 (main 9476d690, build 548ddc95; tool runs on the local files, never
committed), all fixed above but the last two: no archive or data, the name's stand-in, the press wait on the real clock,
reads seen before the line they followed, a timer's reads given to another entry, save headers read from today's files,
and the load line with its opt-ins. The last two stay: history from before the window (a speaker named once a scene,
level and rank baselines, the "damage" word said three times, hints given once), and a check's phase restarting with the
window, which is why `Field.ReadOptIn` was asked at a tick where the live run had made only a `Field.Read`.

## The screen against the speech

`Metaphor.Replay diff <file>` (#1916, #2028) splits a recording into focuses, each a menu cursor's screen class and index or
a view's `.Focused` read (the Archetype Tree's node), and reports, with an entry time, the numbers and names drawn on a
focus that the mod never said. A focus ends at the next one or when every pane drawn on it is gone; text drawn when no
focus is open (an area map, an objective box) and cursor events with no screen class are listed on their own. What was
said counts from 2 s before the focus, as the mod speaks as a screen opens. Each distinct text is listed once at its
first time (`--all` for every one), and a pane that draws very many texts (a dialogue box, a button prompt row) is one
count. A cursor event written damaged is skipped and counted, as the replay does. The numbers the mod said that no pane
showed are checked only with `--numbers`: the game's HP, MAG, level and damage digits don't reach the recorded panes. A
drawn number with words, such as a requirement ("rank 20") or a cost, counts as said only in one clause with its
words, and the mod's own list positions ("3 of 9") don't count as said. Its rules are in `ScreenDiff`. With `--replay`
it diffs the same recording again against what the mod as built now says on it, so a fix can be checked offline: it lists
what the build now says that the recording left unspoken and the reverse, and names the reads the recording lacks (an
old recording lacks the reads a newer build asks for, so its speech from them is not in the diff). Each value is printed as the first 8 hex
digits of its SHA-256, so its output can go in an issue; `--text` prints the values, scrubbed, for the maintainer's
machine only. The hashes are labels, not secrets: they tell findings apart, but anyone who owns the game can recover a
short value by hashing the candidates.

## Privacy tiers

1. **Players (dev mode off):** nothing is recorded or written, and no file is asked about. Tests pin it, as for the
   message log.
2. **Raw recordings (dev mode):** game text included, so they stay in the maintainer's local sessions folder and are
   never committed. Every string, keys of objects included, is passed through the report log's `LogScrubber` on save,
   which learns the player's typed names as the mod reads them. A typed-name read is recorded as `LogScrubber.Name`
   in the field's encoding, a private announcement by its length, the keys and pad read while a name is typed not at
   all, and a window message by its code only. A text the game shows with the name in it (a backlog row, a unit's
   name) before the mod has read the name is saved as the game shows it, which is why raw recordings never leave
   the maintainer's machine. The checks refuse `*.mrec` and any `recording-mark-*` name, and the size cap applies.
3. **Fixtures (committed):** cut from a raw recording to numbers, ids and positions, with no game text
   (`Metaphor.Replay cut <file> <fixture.jsonl>`, into `tests/fixtures/recordings`). A string survives only as an id:
   a label with an underscore (`MES_npc_000`), a hex hash (after `0x`, or exactly 16, 32, 40 or 64 hex digits, so a
   name such as `Ace1` or `Cafe2024` is not one), or a path with a folder and an extension, and never under a text
   key such as `Speaker` or `Name`, where a typed name could look like an id. An object key survives as a label with
   an upper-case prefix (`MES_d`, not `Will_1`), a hash, a path or the name of a mod type's member, but never under a
   text key, where a map can be keyed by names; a spoken line survives
   as its word count, the settings not at all. Entry names are the mod's own constants and stay. A fixture is plain
   JSON lines, and a test fails any fixture that cutting again would change. The replay tool's `--said` lines and its
   summary pass the report log's scrubber before they are printed; a test runs the tool on a recording that carries
   the user name and checks the console.

## The budget

`Metaphor.Replay bench` runs the recorder over three minutes of a synthetic load (60 reads a frame, 6 of them
changing, 4 inputs; the load is an assumption until a dev run's report line gives real counts) at 60 frames a second.
On the maintainer's PC (2026-12-09, Release): about 30 µs a frame on average and 50 µs at the 99th percentile, with
five frames in three minutes over 1 ms (12 to 16 ms, three during a garbage collection). The window held 108,054
entries, 7.4 M characters (about 15 MB), and saved to 398 KB in about 300 ms on the thread pool. The spikes and the
real frame cost need the game.

## Considered options

- **Recording raw memory reads in `ModuleMemoryReader`.** Complete, but a replay would need the hook layer and
  pointers that only mean anything in the game's process.
- **A generic proxy (`DispatchProxy`) for the read interfaces.** Less code, but reflection on every read, and a new
  member would be recorded by accident, not by a decorator that fails to compile without it.
- **Serialising on save, holding live objects.** Cheaper per read, but the buffer would keep the game's objects alive
  and see them change after the fact.

## Consequences

Each new read interface or member needs its decorator line, or the coverage test fails. A raw recording is as
sensitive as the message log. Every feature, the speech policy and the holds read time from the mod's clock
(`FeatureContext.Time` and `Clock`, a `ClockTime` over `GameReads.Clock` and `Timers`), never the system's;
`ModClockRuleTests` fails a feature that calls the system clock (#1872). What is still timed outside it diverges, and
the determinism check reports it rather than assuming none does: the speech timing log, and a timer's firing between two entries' reads (a timer thread's reads are taken before the
entry they follow, as any entry's are).
