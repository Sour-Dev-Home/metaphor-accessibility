# A won battle's results text resolves by serial about a second before "Victory"

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`battle-results-rewards-static.md`](battle-results-rewards-static.md)
- **Functions:** none

For #921. In a won battle, the game fetches `System_Message.msg`'s `Shop_Other_13` ("Purification Result"),
`Shop_Other_15` and `System_QUEST_GET` by serial (`GetMessageBySerial`) about a second before the victory animation
plays, then the level-up text (`System_LVUP_GUIDE`) about 42 s later. Confidence: medium that these are the results
screen's labels (one battle); whether the screen draws them or only preloads them is `[NEEDS VERIFICATION]`.

## Evidence

From the maintainer's by-ear session of 2026-11-24 (mod build 2fdf9f63, Debug), F8 mark 19, as quoted in #921:

- `4088034 resolve ... label=Shop_Other_13 "Purification Result"`, then `Shop_Other_15` and, at `4088995`,
  `System_QUEST_GET` (text "You have reportable quests", [chapter 1 audit](chapter1-silent-text-audit-logged.md));
  the PR #974 review saw the first two in one millisecond with flags 6.
- "Victory" (`BattleEndLine`) at `4089045`; `System_LVUP_GUIDE` at `4131691`; the purse rose at `4132175`.
- None of them was spoken.

## Steps

1. Run a Debug build with the message log on and win a battle.
2. In `message-log.txt`, take the `resolve via=GetMessageBySerial` lines between the battle's start wipe and the
   purse's `request via=BattleRewards` line, and the `BattleEndLine` victory line's time.
3. By ear, with `battleResultsText` on: whether each line said after "Victory" is on the results screen.
