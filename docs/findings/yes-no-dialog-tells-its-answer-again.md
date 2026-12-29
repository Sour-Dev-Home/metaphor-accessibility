# A yes/no dialog's cursor tells the same answer again just after it opens

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps
- **Functions:** none

After New Game's name entry and difficulty list, the cursor hook tells the yes/no dialog's focused answer two or more
times with no key pressed. The mod said the answer again and cut its own question off (#2520).

## Evidence

The maintainer's session of 2026-12-29, mod at `40583eaa`. Every line is on screen class `YesNoChoiceSample@ope@ui@app`,
the same manager, `cmd=0x1`, index 1, count 2:

| Dialog | Told at (ms) | Gap (ms) |
|---|---|---|
| Name entry | 47395, 47665, 47944, 47959 | 270, 279, 15 |
| Difficulty | 59773, 59777 | 4 |

In `speech-timing.txt` the difficulty question starts at 59772 ms and "No, 2 of 2" cuts it at 59776 ms.

- A gap of 250 ms or more is `CursorEvents.QuietMilliseconds`: the screen counts as shown again and is entered afresh.
- The 4 and 15 ms gaps are too short for that, so a field the log leaves out must have changed. That it is the row's
  own number (`CursorInput.RowId`) is a guess. [NEEDS VERIFICATION]

## Steps

1. Start a new game with the mod in dev mode, confirm a name, then pick a difficulty.
2. In `report-log.txt`, find the `cursor` lines on the class above; in `speech-timing.txt`, the lines cut at those times.
