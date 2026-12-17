# The battle scene read out of battle for about 200 ms as a boss fight's intro resumed

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps
- **Functions:** none

For #2145, from by-ear session 2026-12-17, second sitting (main 416221a8), the mine boss fight. The scene read in
battle from 914250 ms, then the game paused (no input reads from 915015 to 917335 ms, both intro movies paused). As it
resumed, the scene read out of battle at 917336 ms and in battle again at 917548 ms. The turn line asked the scene once
a second, so it saw the battle leave at 917336 and come back at 918334, and said the battle's first turn a second time
(speech-timing sets `turn-4` at 914649 and `turn-5` at 918333, same icons). No repeat-key line was said in the fight.

## Evidence

- `message-log.txt`: `request via=BattleScene ... battle=True` from 914250 ms, `battle=False` at 917336 and 917337,
  `battle=True` from 917548; `movie pause id=22 on=1` at 915015 and `on=0` at 917335.
- `BattleTurnIcons icons side=0 full=3 half=0` at 914651 and again at 918334, with no other icon read between.
- `speech-timing.txt`: the two "Your turn" lines are `kind=BattleEvent` turn lines; no line of kind `Key` (the repeat)
  in the fight.

Whether other fights read out of battle the same way, and for how long, is `[NEEDS VERIFICATION]`: one sample.

## Steps

1. Dev-mode session log of 2026-12-17 14.59.17 (kept outside the repository).
2. `grep "via=BattleScene" message-log.txt`, bucketed by 250 ms, from 914000 to 919000 ms.
3. `grep "BattleTurnIcons\|movie pause" message-log.txt` in the same span; `speech-timing.txt` from 914000 to 935000.
