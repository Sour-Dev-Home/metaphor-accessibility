# A skill's `SkillNormal.TBL` byte `+0xC` is 1 for a skill on every target, 0 for one on a single target

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data files from `base.cpk` offline, as
  [`skill-cost-from-skill-tables.md`](skill-cost-from-skill-tables.md) did, lined up with our own Debug message logs
- **Sources:** [`metaphor-010-templates-tables-2026-11-17.md`](../raw-sources/metaphor-010-templates-tables-2026-11-17.md)
  (names `+0xC` "target count")
- **Functions:** none

For #1486. The 010 template names `SkillNormal.TBL`'s `+0xC` byte "target count" without its values. Lined up with the
skills the logs show hitting every enemy or ally, 1 means every target on the side and 0 one target. So a burst of
same-named enemy names on the target screen can be told apart from a cursor move by the chosen skill's record.
`[NEEDS VERIFICATION]`: the values 2 (1 record), 3 (11) and 4 (12), presumably random or repeated hits.

## Evidence

Over the 1,000 records: 647 hold 0, 329 hold 1, 1 holds 2, 11 hold 3, 12 hold 4. Skills from the move banners
(`via=BattleMessageShow kind=0 id=<skill>`) in every Debug message log with battles (2026-11-24 to 2026-12-04, same
build), each with the distinct records its `via=BattleHitResult` lines hit before the next banner:

| Hit | Skill ids | `+0xC` |
|---|---|---|
| 2 or 3 enemies | 191, 202, 225 (Opening Volley), 349 (Slam Shatter) | 1 |
| 4 allies (enemy skills) | 346, 319, 549 | 1 |
| 1 enemy | 3, 16, 54, 97, 177, 188, 203, 553, 779, 780 | 0 |

No skill that hit several targets of one side holds 0, and none that hit one holds 1. Enemy hits on allies with no
banner of their own fall into the banner before them, so only the enemy-side counts of the party's skills are clean.

The target screen's names: on Slam Shatter's confirm (2026-12-04 log) the flags 8 enemy-name fetches
(`via=GetMessageBySerial`) were serials 159, 167 and 151 at 1781554 ms and 151 again at 1781555, four for three
enemies; a cursor move fetches one ([`battle-target-name-fetch-logged.md`](battle-target-name-fetch-logged.md)). That
three same-named enemies fetch their shared serial at least three times is `[NEEDS VERIFICATION]` by ear.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -- extract base.cpk COMMON/battle/table/SkillNormal.TBL --out
   extracted/<dir>`, with `METAPHOR_GAME_EXE` set.
2. Print byte `+0xC` of record `id` (`0x30` bytes each, no header) for each id above, and count the values over all
   records.
3. In each session's `message-log.txt`, take the `via=BattleMessageShow kind=0` and `via=BattleHitResult` lines in
   order, and count the distinct `record=` values per side after each banner.
