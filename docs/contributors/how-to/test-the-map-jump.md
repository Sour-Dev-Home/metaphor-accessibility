# Test the map jump

The map jump (#2055, [ADR 0036](../../adr/0036-a-dev-jump-needs-one-call-that-runs-protected-code.md)) takes a test
save straight to one of a few maps. It exists only in dev mode, behind its own setting. Every arrival makes the game
overwrite its autosave, so you copy the save folder by hand first and put it back afterwards. The mod never touches
that folder.

It has not run in the game yet: everything below about what the game does is `[NEEDS VERIFICATION]`.

## Before: keep your saves safe

1. **Quit the game** and wait until Steam no longer shows it as running or syncing. Steam uploads changed saves after
   the game exits ([source](../../raw-sources/steam-cloud-sync-2026-12-16.md)).
2. **Turn Steam Cloud off for this game:** in the Steam library, the game's Properties, General, turn off keeping saves
   in the Steam Cloud. The game does use Steam Cloud. Left on, Steam would upload the test autosave when you quit.
3. **Copy the save folder** to a place outside the game, Steam and this repository. It is `%APPDATA%\SEGA\METAPHOR`;
   copy the whole folder. That every save is in there is `[NEEDS VERIFICATION]`, so check that the newest file's time
   matches your last save.
4. **Check the copy:** it has as many files as the original, and the same size.

## Test

1. Start a session as [run a game session](run-a-game-session.md) says, with your screen reader on, and load a save in
   the state the place expects. Start with a save in the capital.
2. In free roam open the mod's settings (`F2`), find **Map jump** under Exploring, Map cursor, and turn it on. It shows
   only with **Show advanced settings** on, and a session never turns it on for you. Then quit and start the session
   again: the mod looks for the game's function only as it starts, and only with the setting on.
3. Press minus, or `RB` with View, to choose a place. Each press says the next one, the story state it expects and what
   may go wrong.
4. Press equals, or `RB` with Menu. It says the place and `The autosave will be overwritten. Press again to
   confirm.` Nothing else has happened yet.
5. Press the same again, between 1 and 10 seconds after the first. It says `Jumping to`, then `Arrived at`. With no
   second press it says `Map jump cancelled.`
6. Listen for a fade or a stuck screen, and walk a few steps. **Don't save over a slot you want to keep.**
7. Stop at the first crash or message from the game's protection, and write it on #2055: the jump is then removed, not
   worked around.

| Place | Map, position | Expects | If the save doesn't match |
|---|---|---|---|
| Sunlumeo Street | 1, 3 | Objective row 2 or later, with the capital reached | Another row's scene may start |
| Sunshade Row | 2, 1 | The same | The same |
| Grand Cathedral | 3, 3 | The same | The same |
| Mine rest area | 499, 0 | Objective row 7, inside the mine, dungeon flag `0x3c12` | The rest menu may not open. Its first row saves |
| Mine | 143, 0; 144, 0; 145, 0 | The same | The way on may be shut, or a scene may start |
| Timed run | 146, 0 | Objective row 7, dungeon flag `0x3c14` | The run starts at once, and the map saves by itself too |

The story jump ([`F5` and `F6`](deploy-a-dev-build.md#jump-a-test-save-to-a-story-step)) sets the row first. It doesn't
promise the dungeon flags.

## After: put your saves back

1. Turn **Map jump** off in `F2`, then quit the game. Wait until Steam no longer shows it as running.
2. Move the save folder somewhere else rather than deleting it, and copy yours back in its place.
3. Start the game with Steam Cloud still off and check that your newest save and the autosave are the ones you had.
   Quit.
4. Turn Steam Cloud on again. If Steam shows a conflict window at the next launch, choose the files on this computer.
   Whether it shows one after a folder is put back is `[NEEDS VERIFICATION]`.
5. Keep the copy until you have played and saved once more.

## Read the log

Each step writes one `field` line in `message-log.txt`, always with these fields in this order:

```text
map jump: request=3 target=mine-144 map=144 position=0 result=arrived reason=none
```

`request` counts the warnings and refusals since the game started, and stays the same through one jump. `target` is a
fixed name.

| `result` | Meaning | `reason` |
|---|---|---|
| `armed` | Warned, waiting for the second press | `none` |
| `ignored` | The second press came within a second; the warning still stands | `too-soon` |
| `cancelled` | No jump was asked for | `not-confirmed`, `target-changed`, `setting-off` |
| `refused` | Not made | `not-free-roam`, `input-locked`, `input-lock-unread`, `map-unread`, `already-there`, `jump-pending`, `not-allowed`, `setting-off`, `map-changed`, `guard-unread`, `no-function` |
| `requested` | Confirmed, handed to the field's frame | `none` |
| `calling` | The last checks passed; the call comes next | `none` |
| `called` | The call came back | `id-` and the number the game gave |
| `arrived` | Free roam on the target map | `none` |
| `elsewhere` | Free roam on another map | `map-` and its id |
| `failed` | The field's frame didn't take it in 3 seconds; taken back | `no-field-frame` |
| `timeout` | No free roam there in 60 seconds | `no-arrival`, `no-free-roam` |

If the log ends at `calling`, the game stopped inside the call. If it ends at `requested`, the call was never made.
