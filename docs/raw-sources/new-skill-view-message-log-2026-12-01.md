# The new-skill view's cursors and fetches, from the by-ear session of 2026-12-01 (#219)

- **Source:** the maintainer's by-ear session of 2026-12-01, Debug build of `main` at `7b8e0dda` (startup line of
  `report-log.txt`). Its `message-log.txt` was re-read offline with grep and awk between 1,130,000 and 1,205,000 ms; the
  game wasn't run for this note. The log holds game text, so it stays local; only labels, serials, flags, counts,
  managers, times and the English names the game fetched are kept.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Opening

- 1135834 ms: `tutorial open via=TutorialWindowShow id=201`.
- 1135995 to 1135999 ms: `System_General_05` to `_09` (flags 8), `System_Guide_94` "Synthesis Requirements" and
  `System_Class_Detail` "Study" (flags 8).
- 1136010 ms: `MainMenu_Skill_06` "Archetype" (serial 1455), `MainMenu_Skill_08` "Inherited" (1457),
  `MainMenu_Skill_07` "Synthesis" (1456), all flags 6, in that order.
- 1136010 to 1136011 ms: six pairs, each a `SkillText_*` (flags 7) then its `SkillName_*` (flags 9): Cyclo, Tarukaja,
  Deiama, Wind Dodge, Cyclone, Vitalja. Then `CharaName_PC06_Eupha` (flags 9), `ClassName_01_02` "Magic Seeker"
  (flags 9), `ATCategoryName_01` "Seeker" (flags 7).
- No cursor record between 1136011 and 1201001 ms.

## Cursor

- 1201001 ms: `cursor mgr=0x415b6e71c0 class=0x22045e8 cmd=0x1 index=5 top=5 row=0 flags=0x66 screen=? count=6`.
- 1201238 to 1202784 ms: the same manager, moves `cmd=0x15` (index 4, 3) and `cmd=0x14` (index 4), each followed by a
  settled `cmd=0x1`.
- 1202995 ms: pad `buttons=0x0800`; the three `MainMenu_Skill_*` labels fetched again in the same order, then three
  pairs (text then name): Dei, Tetrabreak, Cyc; then `CharaName_PC06_Eupha`, `ClassName_01_02`, `ATCategoryName_01`.
  1203004 ms: `mgr=0x415b6e6680 cmd=0x1 index=0 screen=? count=3`.
- 1204082 ms: pad `0x0800`; six pairs (text then name), no tab labels: Gacyclo, Fireblade Rider, Horse-Drawn
  Carnage, Adventurer's Curiosity, Heat Riser, Gacyclone. 1204090 ms: `mgr=0x415b6e6a40 cmd=0x1 index=0 screen=?
  count=7`, one more than the names fetched.
- 1204351 ms: pad `0x0400`; nothing fetched; 1204359 ms: `mgr=0x415b6e6680 index=0 count=3`.
- 1204591 ms: pad `0x0400`; nothing fetched; 1204600 ms: `mgr=0x415b6e71c0 index=0 count=6`.
- Every record of the three managers has `class=0x22045e8` and `screen=?`; no other cursor record falls between 1201001
  and 1204942 ms.
