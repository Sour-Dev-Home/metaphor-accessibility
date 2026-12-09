# Settings: the text-language and audio-device lists' cursor records, from four by-ear sessions (#561)

- **Source:** the mod's `message-log.txt` from the maintainer's by-ear sessions `2026-11-21 17.00.32` (PR #648's Debug
  mod build), `2026-11-23 13.52.36` and `session-2026-12-01c`, kept in the maintainer's session folder. Re-read with grep and awk (Git for Windows), keeping each record's time, screen, count, index and command, the
  pad masks, and resolved labels. The logs hold game text, so they stay local; only labels, classes, counts, indices,
  times and line numbers are kept.
- **Saved:** 2026-12-09.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Steps

1. `grep -c "label=System_message_PC_32 "` over every session's log: only `2026-11-21 17.00.32` opened the audio list.
2. `grep -E "cursor .*count=(12|9) "`, dropping the battle and quick-menu screens, grouped by `cmd`, `screen` and `count`.
3. `awk` over the records around each list's first cursor record: `cursor`, `resolve` and non-zero `input pad0`.

## Audio device list

- `2026-11-21 17.00.32`, from the Sound page: A at 849960 ms, `System_message_PC_32` resolved at 850012 ms, then the
  cursor `screen=SingleChoiceBase@ope@ui@app count=9 index=0` at 850021 ms (line 334641). No press until B at 852910
  ms, which went back to the Sound page at index 5. No move was made in the list.

## Text-language list

- `2026-11-21 17.00.32`, from the System page (index 19 of 24): A at 866701 ms, `System_Option_95` resolved at 866745
  ms, then `screen=SingleChoiceBase@ope@ui@app count=12 index=0` at 866757 ms (line 342774). No press until B at 871106
  ms.
- `2026-11-23 13.52.36`: A at 106620 ms, `System_Option_95` at 106675 ms, then `screen=? count=12 index=0` at 106687 ms
  (line 190919, manager class `0x22045e8`). Each pad `0x0040` press (down) gave a `cmd=0x14` record with the index one
  higher: 1 to 11 between 107582 and 116686 ms, then 0 at 116926 ms (it wraps). A at 119911 ms went back to the System
  page with no yes/no.
- `session-2026-12-01c`: `System_Option_95` at 662104 ms, then `screen=? count=12 index=0` at 662115 ms; 13 settle and
  6 move records with `screen=?` and `count=12` in that log.
- The `ui-text-panes` records drawn while the list was open in `2026-11-23 13.52.36` hold no readable text.
