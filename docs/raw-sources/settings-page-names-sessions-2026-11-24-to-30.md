# Settings pages: the Sound, Graphics and Display row labels in fetch order, from three sessions (#1087)

- **Source:** the mod's `message-log.txt` from the maintainer's by-ear sessions `2026-11-24 14.37.01` (Debug mod build
  `2fdf9f63`), `session-2026-11-29` (`cd3a2886`) and `session-2026-11-30b` (`53c3c73b`), each build as the session's
  `report-log.txt` names it. Re-read with `grep -E "cursor .*Config|resolve via=.*label=System_(subject|Option|tips|mid|select)"`
  and awk, keeping each record's time, screen, count, index and command, or the resolved label. The logs hold game
  text, so they stay local; only labels, classes, counts, indices and times are kept, with the English row names
  added for reading (the game's own words for its rows).
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018), from each
  session's `report-log.txt`.

## Fetch order

Each page resolves its row labels, each followed by its help line, in one burst just before its first `cursor`
record; the same burst repeats on some moves. These pages don't scroll, so no walk gives one row per move
([`settings-ok-and-rows-by-ear-2026-11-21.md`](settings-ok-and-rows-by-ear-2026-11-21.md)). O_ is `System_Option_`, S_
is `System_subject_name_PC_`.

| Page, rows | Session, time (ms) | Row labels in fetch order |
|---|---|---|
| Sound (`$0HH`), 6 | 11-24, 141686 (and 143837, 145977) | S_29 BGM Volume, S_30 Sound Effects Volume, S_31 Voice Volume, O_93 Voice Selection, S_28 Master Volume, S_32 Audio Output |
| Graphics (`$0HI`), 6 | 11-29, 1951279 | O_26 Screen Brightness, S_35 Graphics Quality, S_36 Rendering Scale, S_63 Ambient Occlusion, S_60 Texture Quality, S_40 Anti-Aliasing |
| Display (`$0HJ`), 4 | 11-30b, 635292 (and 899511, 902850) | S_42 Resolution, S_43 Screen Mode, S_44 Monitor, S_45 V-Sync |

- Sound's burst also resolves S_67 ("Settings") between Master Volume and Audio Output, with no help line: not a row.
- Graphics at 7 rows (V-Sync off) adds S_39 (Frame Rate Limit) between S_60 and S_40, per PR #648's comment
  (`SettingsPageRows`' remarks before #1087); no 7-row Graphics page is in these three sessions.
- The 2026-11-29 Graphics cursor at 1951286 opened `ConfigBrightnessChoice@ope@ui@app` (count 1) at 1953238, after
  resolving `System_Option_85` (the screen's instructions).
- Voice Selection's two words are `System_Other_01` (Japanese) and `System_Other_02` (English) in
  `System_Message.msg`, the same order as the language list `System_Option_98`; read from session 11-30b's message
  dump.

## Agreement with the pinned settings

From [`settings-values-sessions-2026-11-22-to-29.md`](settings-values-sessions-2026-11-22-to-29.md): Sound rows 0–2 move
settings 0, 1, 2 (sliders), row 3 setting 23 (0 or 1), row 4 setting 35 (slider); Graphics row 0 setting 21 (the
Brightness screen); Display row 3 setting 47 (0 or 1). Under the fetch order these are the three console volumes,
Voice Selection (two languages), Master Volume (a PC-only label with a PC setting, 27 and up), Screen Brightness and
V-Sync (on or off). On the title's System page the fetch order of rows 0–6 matched the up walk's.
