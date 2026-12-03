# Battle messages audit: stat changes and faint are spoken; the skill list's refusal, move and item banners are silent

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (its message log and speech transcript); no new capture
- **Sources:** none, see Steps; builds on
  [`battle-situation-banner-text-static.md`](battle-situation-banner-text-static.md),
  [`battle-not-enough-mp-path-static.md`](battle-not-enough-mp-path-static.md),
  [`battle-move-banner-text-reference-static.md`](battle-move-banner-text-reference-static.md) and
  [`battle-condition-bits-on-hits-logged.md`](battle-condition-bits-on-hits-logged.md)
- **Functions:** none

Audit for #954 from existing evidence only (no by-ear battle session). Of 11 message kinds in scope, 3 are spoken,
3 are silent and 5 are unknown (no log shows the game showing them). Labels only; no game text.

## Evidence

Spoken means the mod's code path says it and a transcript or log line shows it said. Unknown means the code path
would say it if shown, but no log in the four session folders kept (2026-11-29 to 2026-12-01) shows the game showing it.

| # | Message | Label family (file) | Today | Evidence |
|---|---|---|---|---|
| 1 | Not enough MP in the skill list | `FUSOKU_MP` (id 74, `jyokyo_help_Message.msg`) | silent | The refusal plays the buzzer, no message call (`battle-not-enough-mp-path-static.md`); open issue #692 |
| 2 | Not enough HP in the skill list | `FUSOKU_HP` (73) | unknown | Same refusal path assumed; never exercised `[NEEDS VERIFICATION]` |
| 3 | Not enough SP, turn icons, money, class | `NOT_SP` (15), `NOT_SP_SELF` (249), `FUSOKU_PRESSTURN_ICON` (203), `FUSOKU_MONEY` (204), `FUSOKU_CLASS` (205) | unknown | `BattleBanners` (`src/Metaphor.Features.Battle/BattleBanners.cs`) says any kind-2 id; none logged |
| 4 | Boss and special warnings | `BOSS_*` (152-158, 185, 193, 194, 197, 199, 213, 229, 231, 253), `MAGIC_Omen` (148), `MAKKA_BARAMAKI_YOKOKU` (208), `MONSTER_LOUIS_*` | unknown | Same code path; none of these ids appears in the logs' `BattleMessageShow` lines |
| 5 | Stat up, down and reset | `*UP*`, `*DOWN*`, `RESET_*` (36-69, 85-122) | spoken | Ids 53 and 119 `said=yes` (`session-2026-12-01`, `session-2026-11-30b`); earlier audit heard 48, 51, 59, 71 |
| 6 | Faint and revive | `KIZETSU` (215), `KIZETSU_KAIFUKU` (214, 246) | spoken | Ids 214 and 215 `said=yes` in `session-2026-12-01`; id 195 (barrier group) also said |
| 7 | Condition starting or ending | `BAD`, `BAD_FUKUSU`, `BAD_RECOVER` (0-3) | unknown | Not logged; hits say a new condition by the game's name for its bit (`NewConditions.cs`, [`battle-condition-ids-and-names-static.md`](battle-condition-ids-and-names-static.md)) |
| 8 | Barriers | 125-134, 167-169, 244-245 | unknown | Not logged |
| 9 | Move banner (the skill used) | kind 0, id is the `Skill.TBL` row | silent | 22 ids across `session-2026-11-29` to `-12-01` and earlier, all `said=no`; spoken by `battleMoveNames` only when that testing setting is on (`MoveNames.cs`); whether it was on is unknown |
| 10 | Item banner | kind 1, kind and id (`0x3bd020`) | silent | Built (#1272, testing `battleItemBanners`): the name the item list said for that ID when the row was focused; that the IDs match is `[NEEDS VERIFICATION]` by ear |
| 11 | Enemy stunned at the start | `battleStartStun` | spoken | `BattleStartStun.cs` (testing setting) |

Banner ids shown in the latest sessions, by kind: kind 2 ids 53, 113, 119, 195, 214, 215, 219 (all `said=yes`); kind 0
ids 3, 16, 54, 177, 188, 225, 349, 553, 779, 780 (all `said=no`).

## Steps

1. `grep -a "BattleMessageShow kind"` over each `message-log.txt` in `session-2026-11-29`, `session-2026-11-29b`,
   `session-2026-11-30b` and `session-2026-12-01` under the mod's sessions folder, counted by kind, id and `said`.
2. Label families from the issue's static audit comment (2026-11-24) and the linked findings; code paths from
   `src/Metaphor.Features.Battle/`.
3. Not done: a by-ear battle session. Rows 2, 3, 4, 7 and 8 need one.
