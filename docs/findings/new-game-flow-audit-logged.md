# New-game flow audit: names and prompts are spoken, the difficulty descriptions are silent, DLC notices are unseen

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (its message log and speech transcript); no new capture
- **Sources:** none, see Steps; builds on
  [`difficulty-select-shared-cursor.md`](difficulty-select-shared-cursor.md) and
  [`chapter1-silent-text-audit-logged.md`](chapter1-silent-text-audit-logged.md)
- **Functions:** none

Audit for #953 from `session-2026-11-30b` (a new game from the title screen, 1,218,000 to 1,357,000 ms). Of 13 screens
in scope, 9 are spoken, 1 is silent and 3 are unknown. Labels only; no game text beyond the quoted speech lines.

## Evidence

| # | Screen | Label family | Today | Evidence |
|---|---|---|---|---|
| 1 | Title, "press any button" | none (mod menu) | spoken | transcript 46346 ms |
| 2 | Name entry | title spoken, characters private | spoken | 1218005 ms "Who are you..." then confirm hint 1223835 ms |
| 3 | Name confirm yes/no | `YesNoChoiceSample` | spoken | "Yes, 1 of 2" 1242298 ms |
| 4 | Opening choice | dialogue choice | spoken | "Choice, 2 options" 1254689 ms |
| 5 | Difficulty option name and position | `System_General_17` to `_20_1` | spoken | "Difficulty, Normal, 3 of 5" 1266032 ms (`DifficultyFocus.cs`) |
| 6 | Difficulty option description | `System_mode_03` (and `_04`, per `chapter1-silent-text-audit-logged.md` row 15) | silent | `resolve ... label=System_mode_03` at 1266027 ms, 5 ms before the name was said; no transcript line carries it; `DifficultyFocus.cs` has no description path |
| 7 | Difficulty title | `System_mode_11` | spoken | resolved 1265964 ms; the mod says its own "Difficulty" |
| 8 | Difficulty confirm yes/no | `YesNoDialogFocus` | spoken | "Starting on Normal difficulty. Are you ready? No, 2 of 2" 1268534 ms |
| 9 | Back out to the list, then move | same list | unknown | Unseen Desire 0.1.9 regression (issue comment); not exercised |
| 10 | DLC or bonus-item notices, while scrolling and on confirm | not seen | unknown | No such resolve or speech in the session; may not appear on this install |
| 11 | First-start game settings or prompts after difficulty | not seen | unknown | 68 s with no speech or message resolve (1269143 to 1337430 ms): opening movie or cutscene; not a settings screen as far as logged |
| 12 | Basic Controls tutorial | tutorial table | spoken | "Basic Controls, 3 pages..." 1348352 ms |
| 13 | Autosaving | `System_Save_11` | spoken | "Autosaving" 1357256 ms |

Only one difficulty (Normal) was focused, so the other four descriptions are unconfirmed beyond the table row.

## Steps

1. `grep -a " resolve"` over `session-2026-11-30b/message-log.txt`, windowed by timestamp to 1,190,000-1,345,000 ms,
   and `grep -a "System_mode\|System_General_1\|System_General_20"` over the whole log.
2. Read `transcript.txt` between 1,100,000 and 1,360,000 ms with `awk` on the timestamp column.
3. Not done: a by-ear run scrolling all five difficulties and looking for DLC notices.
