# Brightness level steps and Memorandum page turns, by-ear run 6 (#1087)

- **Source:** the mod's `message-log.txt`, `report-log.txt` and `speech-timing.txt` from the maintainer's by-ear
  session of 2026-12-07 (01.18.55), Debug mod build `1bf98f70`, as `report-log.txt` names it. Read with `grep` and
  `awk` on the `owner-state`, `cursor`, `input` and `press` records. The logs hold game text, so they stay local; only
  times, classes, commands, buttons and hex bytes are kept.
- **Saved:** 2026-12-07.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018), from
  `report-log.txt` ("Ready on game build 548ddc95…").

## The Brightness screen's choice, `+0x3d8` to `+0x3f8`

`owner-state screen=ConfigBrightnessChoice@ope@ui@app at=+0x3d8`, the third dword (`+0x3e0`) as a number, beside the
`cursor` command just before it (`0x16` and `0x17` on this screen):

| ms | command before | `+0x3e0` | `+0x3e4` |
| --- | --- | --- | --- |
| 110319 | 0x1 (opened) | 13 | 13 |
| 112321 | 0x16 | 14 | 13 |
| 112556 to 112961 | 0x16, about every 100 ms | 15, 16, 17, 18, 19 | 13 |
| 113341 | 0x17 | 18 | 13 |
| 113576 to 113781 | 0x17 | 17, 16, 15 | 13 |
| 128537 to 128980 | 0x17 | 14, 13, 12, 11 | 13 |
| 129122 | 0x16 | 12 | 13 |

The other dwords of the span did not change. No speech followed any step: `report-log.txt` has only press stops in
that time ("cut nothing" after the first).

## A Memorandum entry (`GlossaryChoice@ope@ui@app`)

- Opened at 54856 ms (`cursor ... cmd=0x1 ... screen=GlossaryChoice@ope@ui@app count=0`). `speech-timing.txt` queued
  one line of 872 characters (id 51) at 54853 ms and cut it by a press at 55591 ms.
- Presses on it: pad A at 55492 ms, LB at 56762 ms, RB at 57632 ms, and presses with no pad bits at 56090 and 58816 ms
  (keyboard). No `cursor` record for `GlossaryChoice` between 54856 and 84897 ms: the page turns changed none of the
  cursor's logged fields. The build logged no `owner-state` for this class.
