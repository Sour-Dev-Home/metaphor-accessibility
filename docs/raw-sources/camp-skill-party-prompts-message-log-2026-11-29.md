# Camp Skill and Party screens' prompts, from the by-ear session of 2026-11-29 (#907)

- **Source:** the maintainer's by-ear session of 2026-11-29, Debug build of `main` at `cd3a2886`. Its `message-log.txt`
  (one millisecond clock with the report log) was re-read offline with grep and awk on 2026-12-01; the game wasn't run
  for this note. The log holds game text, so it stays local; only labels, serials, flags, indexes, counts, times and
  the two prompts' English text are kept.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Skill character list (`SkillCharaSelChoice`)

- Both times the Skill screen opened, the game fetched `MainMenu_Skill_01` ("Whose skill?", serial 1454, `flags=8`)
  just before the character list's first settled cursor record, with no other screen's cursor record between:
  - 5343284 ms fetch, then seven member names (`flags=9`) and the skill list's names and descriptions, then the
    settled record at 5343302 (`cmd=0x1 index=0 count=8 screen=SkillCharaSelChoice@ope@ui@app`).
  - 5518112 ms fetch, then the settled record at 5518129 (`index=0 count=8`, same screen).

## Party list (`StatusCharaSelChoice`)

- 5527350 ms: `MainMenu_Party_18` ("Who shall join you in battle?", serial 1450, `flags=7`), then the members' names
  and the list's settled record, as in [camp-party-tactics-message-log-2026-11-29.md](camp-party-tactics-message-log-2026-11-29.md).

## Steps

1. `grep -n "MainMenu_Skill_01\|MainMenu_Party_18" message-log.txt`.
2. `awk -F' ms' '$1>=<fetch> && $1<=<fetch+300>' message-log.txt | grep cursor` for the next cursor record.
