# Pad X on battle's skill list does nothing the log shows; on the command wheel it is Wield Arms (#1761)

- **Source:** the maintainer's by-ear session of 2026-12-08, run 2 (Debug build of main `b8daf254`, pad in use,
  default bindings, chapter 1): its local `message-log.txt` (`input`, `cursor`, `ui-anim` and game `cue` records),
  read with `awk` on 2026-12-09. The log stays local; only times, record kinds, masks, manager addresses and class
  names are kept here, no game text.
- **Saved:** 2026-12-09.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Steps

1. Listed every `input pad0` record whose `buttons` has `0x8000` (X) and whose `handed` is `0x8000` (the mod gave the
   press to the game): 111 in the run.
2. For each, listed the `cursor`, `ui-anim` and game `cue` records in the next 400 ms (600 ms for cues), and the last
   `cursor` record's screen before it.

## Finding

**On `BTL_SkillSelect@ope@ui@app`.** Y (`0x1000`, action 77 Skill) at 1603309 ms opened it: the command wheel's
`ui-anim` records and game cues at once, then the list's cursor (manager `0x41963567f0`) at 1603337 ms. X was then
pressed and handed to the game six times while that list was up: 1606407, 1611723, 1611987, 1612214, 1614677 and
1614993 ms (two more, at 1614438 with LT and 1614463 ms, were not handed on). After none of them is there a `ui-anim` record or a game cue, and the list's
cursor goes on being called on the same manager and screen (1611243 ms, then each direction from 1612140 ms, and
1676176 ms), so the list did not close. It closed only after 1679771 ms (`SkillListLayout` animation, then the wheel's).

**On the command wheel.** X at 2077925 ms and 2222213 ms was followed within 1 ms and 183 ms by the
`Command@attack@panel@command@layout@ui@app` animation (the wheel's attack panel) and by 5 and 7 game cues: Wield Arms,
action 78 (F, pad X) in [`action-default-keys-by-log-2026-12-01c.md`](action-default-keys-by-log-2026-12-01c.md).

So in this run X on the skill list had no effect the log records (no animation, no sound, the list stayed). That a
game action with no animation or cue can't follow X there is `[NEEDS VERIFICATION]` by ear. Keyboard R (the repeat
key, battle's Item, action 82) was never pressed on the skill list in this run, so what it does there is
`[NEEDS VERIFICATION]`.
