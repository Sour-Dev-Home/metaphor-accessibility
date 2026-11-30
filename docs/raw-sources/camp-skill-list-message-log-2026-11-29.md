# Skill and Synthesis lists' name and description fetches, from the by-ear session of 2026-11-29 (#1104)

- **Source:** the maintainer's by-ear session of 2026-11-29, Debug build of `main` at `cd3a2886`. Its `message-log.txt`,
  `report-log.txt` and `transcript.txt` (one millisecond clock) were re-read offline with grep and awk; the game wasn't
  run for this note. The logs hold game text, so they stay local; only labels, serials, flags, counts, times and the
  English skill names the transcript spoke are kept.
- **Saved:** 2026-11-29.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Camp Skill list (`SkillSelectChoice`)

- At 5359935 to 5359936 ms, just before the list's first settled cursor record (5359942, `index=0 count=8`), the list
  fetched eight pairs through `GetMessageBySerial`, each a `SkillName_*` with `flags=9` followed by its `SkillText_*`
  with `flags=7`: 6924/8010 (`ATK_KAI_05`), 7679/8731 (`Auto_94`), 6921/8007 (`ATK_KAI_02`), 7680/8732 (`Auto_95`),
  7602/8654 (`Auto_17`), 7090/8178 (`ENEMY_SLAM_02`), 7470/8523 (`SUP_POWER_CHARGE`), 7089/8177 (`ENEMY_SLAM_01`).
- The `SkillText_*` serials sit in `Skill_Message_2.msg`'s range and the names in `Skill_Message_1.msg`'s; a name and
  its description are not at the same position in their files (6924 → 8010, 7470 → 8523).
- The transcript spoke each row's name and position (5359942 "Crushing Fist, 1 of 8", 5360497 "High Voltage, 2 of 8");
  no cost or description was spoken, and no `SkillCost` request was logged between 5359000 and 5370000 ms.

## Battle Skill list (`BTL_SkillSelect`)

- At 5182530 ms the list fetched the same pairs in the same order (`ClassName_05_02` with `flags=8`, then 6924/8010,
  6921/8007, 7679/8731, 7680/8732, ...). The transcript said "Skills, Crushing Fist, 20 percent HP, 1 of 8" (5182539).

## Battle Synthesis list (`BTL_SyentesisSkillList`)

- At 4943531 to 4943532 ms, after `ClassName_02_03` (`flags=8`), four pairs: 6756/7842 (`FireMagic_07`), 6769/7855
  (`IceMagic_07`), 6782/7868 (`ThunderMagic_07`), 7490/8543 (`SUP_MAGIC_RESET`). The same four pairs were fetched again
  at 4947395 and 4949744 ms as the cursor moved.
- Each row's cost came from `request via=SkillCost` records (4944890: `serial=6756 type=2 value=14 icons=1`), spoken as
  "Synthesis, Gabouat, 2 turn icons, 14 MP, 1 of 4" (4944890).
- No line of `report-log.txt` or `transcript.txt` mentions details, so whether the details key was pressed on these
  lists isn't known from this session.
