# Settings: the brightness screen's yes/no dialog and its candidate labels (#562)

- **Source:** the mod's `message-log.txt` of run A of 2026-11-21 (17.00, the run of
  `settings-confirm-dialogs-session-2026-11-21.md`), and the `System_Message.msg` dump (`compile id=6`) in the
  2026-11-24 14.37 session's log. Re-read with grep, awk and sed (Git for Windows) on 2026-11-29. The logs hold game
  text, so they stay local; only class names, masks, flags, line numbers and the two labels' text, quoted to name them,
  are kept.
- **Saved:** 2026-11-29.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Steps

1. `grep -n "screen=ConfigBrightnessChoice"` over run A, then awk from each hit to the next page cursor, keeping
   non-zero `input pad0` records and every ` cursor ` record.
2. `grep -n "@System_Option_11[01]"` over the 2026-11-24 log and `sed -n` over the entries.
3. `grep -c` for a `resolve` record of either label over every session log from 2026-11-21 to 2026-11-24.

## What the logs show

| Run A line | Brightness cursor | Press | Dialog | After Yes (A) |
|---|---|---|---|---|
| 328727 | `flags=0x47 count=1` | B (`0x2000`) at 840814 ms | `YesNoChoiceSample` `count=2 flags=0x46`, 17 ms later | the Graphics page (`count=6`) |
| 353455 | `flags=0x47 count=1` | B at 981521 ms | the same, 16 ms later | the Graphics page |

- The dump holds `System_Option_110` "Confirm this brightness? / You can adjust this setting later." and
  `System_Option_111` "Confirm brightness?".
- Neither label appears in a `resolve` or `pane` record of any of those logs, so which the dialog draws is
  `[NEEDS VERIFICATION]` (by ear).

## Not checked

- Whether A on the brightness screen opens a dialog, or a keyboard key does.
