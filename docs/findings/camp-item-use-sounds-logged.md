# The camp Item screen refuses a use with UI sound 3 alone, and a use plays sounds 1 then 30

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`skip-menu-open-ui-sound.md`](skip-menu-open-ui-sound.md) and
  [`battle-skill-select-decide-and-ui-sound-static.md`](battle-skill-select-decide-and-ui-sound-static.md)
- **Functions:**
  - UiSoundPlay | 0x92e3e0 | .ecode | Menus | hooked | Plays a UI sound by its id; the item screens' refusal is id 3. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/CriAudioListeners.cs

For #158. On the camp Item screen, a press of A that the game refuses plays UI sound 3 through `UiSoundPlay` and
nothing else: no cursor record, no message fetch. On the target list (`ItemCharaSelChoice`) a use plays sound 1, then
sound 30 about 5 ms later, also with no cursor record. So the existing UI-sound feed (`GameCues`) tells a refusal from
a use, and the mod can say the reason itself.

## Evidence

From the Debug message logs of three by-ear sessions (mod Debug builds of the time, game build above). Each `cue` line
names the stack `0x92e475>0x1493f30`, `UiSoundPlay`'s call into the cue play, so these came through the hooked
function. Pad `0x4000` is A (`DialogueAdvanceHold.A`), `0x2000` is B.

- **Refusal on the target list.** 2026-11-24 14.37.01: the target list's cursor settled on row 3 (3061147 ms); three
  A presses (3061850, 3062290, 3062765 ms) each logged `cue id=3` 1 ms later and nothing else; B (3063071 ms) logged
  `cue id=2` and the item list's cursor. The item was a revive item and the target a member who wasn't knocked out
  (the transcript names both). 2026-11-22 16.44.23 (in `2026-11-22-c`): the same, one A at 557061 ms and `cue id=3`
  at 557062 ms on the target list.
- **A use on the target list.** 2026-11-22 22.50.00: three A presses (1942650, 1944164, 1944815 ms) each logged
  `cue id=1` then `cue id=30` 5 ms later, and no cursor record until the next move (1946525 ms). 2026-11-24
  14.37.01 shows the same pair at 4948234 and 4950344 ms.
- **Refusal on the item list.** 2026-11-22 22.50.00: with the item list (`ItemMenuChoice`) settled on row 0
  (1793655 ms), eight A presses from 1803899 ms each logged `cue id=3`.
- **Not yet checked** `[NEEDS VERIFICATION]` by ear: that a heal on a member at full HP plays sound 3 too (the logged
  refusals were a revive and a list row); that sound 30 is every item's use sound and not only a heal's; and that the
  member's HP has changed by the time sound 1 or 30 plays. Sound 3 also plays outside the item screens (the Party
  list's warning, `WarningBoxFocus`), so it means a refusal only with an item screen focused.

## Steps

1. Logs: `<sessions folder>/2026-11-22 22.50.00/message-log.txt`, `2026-11-22-c/2026-11-22 16.44.23/message-log.txt`,
   `2026-11-24 14.37.01/message-log.txt` (local, not committed).
2. For each `cue id=3` line whose stack holds `0x92e475`, find the last `screen=` class before it:
   `awk '/screen=/ {match($0,/screen=[^ ]+/); s=substr($0,RSTART+7,RLENGTH-7)} /cue id=3 .*0x92e475/ {print $1, s}'`.
3. For each A (`buttons=0x4000`) with `ItemCharaSelChoice` as the last screen, print the next cue and cursor lines.
