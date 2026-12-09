# The second name prompt opens with an empty box; an earlier prompt's name could fill its confirmation

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`name-entry-static.md`](name-entry-static.md) and
  [`game-names-static-2026-11-20.md`](../raw-sources/game-names-static-2026-11-20.md)
- **Functions:** none

For #1789. The field the mod reads at name entry, the keyboard's text array, was empty when the protagonist's prompt
opened, so the game's stock name is not in it. The mod's name for the confirmation's `<V 0>`
(`NameEntrySpeech.LastName`) kept the last name the mod read with no time limit, so a later prompt the mod did not read
would get the first prompt's name. It now expires 60 s after the screen's last update. Where the name the player heard
came from is `[NEEDS VERIFICATION]` by ear (below).

## Evidence

**The box opens empty.** In the 2026-12-08 run 2 (Debug build `b8daf254`; the name entry, yes/no and name-reading code
is the same in the release run's `639d0876`), the message log shows `name-entry player=1 chars=0` at 76298 ms (the
player's prompt) and `name-entry player=0 chars=0` at 915113 ms (the protagonist's prompt, titled `System_NameEntry_01`,
resolved at 913756 ms), then `chars=1` to `chars=4` as the player typed. The mod reads the prompt's box each frame; it
held no default.

**The screen's own array is the result, not a default.** Ghidra's `offset 0x458` lists the name entry's uses of its
`+0x458` array: the constructor (`0x4fd290`) sets its vtable and count 10, and `fclNameEntry::vf2` state 6 (also
`0x4fee60`) has the keyboard fill it (keyboard vtable `+0x70`) and hands it to the object at `+0x488`; `0x4fea00` and
`0x4ffe60` read it. No analysed code writes a default into it before typing. The new-game reset fills `G+0x2472c`
from message serial `0x2442` (the raw source above); that this is the stock name is `[NEEDS VERIFICATION]`.

**The confirmation's name.** The yes/no dialog fills `<V 0>` in a `System_NameEntry_*` question from
`NameEntrySpeech.LastName` (`YesNoDialogFocus.Text`). Before this fix that kept the last text read until the next
visit. In the release run (report log, Release build `639d0876`), the second prompt's first confirmation was spoken as
a private line (cut at 403589 ms), and a question is private only when `<V 0>` was filled. With the box read empty and
nothing typed, `LastName` is null and nothing is filled; so either the player typed, or that prompt's frames never
reached the mod and the first prompt's name (from about 52 s) filled it.

**Why a prompt might go unread.** The screen's keyboard is a `NameEntryKeyboard_GameUI` when its flag is clear (the
protagonist's prompt) and `0x7bbc30` returns 1 (it returns the global `0x27a8c74`) ([static note](name-entry-static.md)).
The hook reads the array only when its vtable is the `+0x458` array's. Whether the GameUI keyboard's array passes that
check, and what sets `0x27a8c74`, are `[NEEDS VERIFICATION]`.

**Another candidate.** The report log's cut `"<name>"` at 334871 ms (and 904363 ms in run 2) falls between the two
`CommonTalkChoice` menus before the prompt, where `"Haughty Captain"` was cut as a speaker name at 900822 ms in run 2:
a speaker line, not the name entry screen. A protagonist line's speaker is read from `G+0x2472c`
(`GameNames.Character`), the field the reset fills from serial `0x2442`. The log scrubber replaces every typed name it
has read, the stock one included, so the log can't say which name was spoken. If it was the first prompt's name,
`G+0x2472c` is not the protagonist's field before naming, `[NEEDS VERIFICATION]`.

## By-ear check

On a new game with a Debug build, through the Haughty Captain's questions to the protagonist's prompt:

1. Is the speaker of the line after "I want to fight for change." (or "I need the money.") said as the stock name or
   as the name typed at the first prompt?
2. Does the message log show `name-entry player=0` records at the protagonist's prompt, with the pad as with the
   keyboard?
3. Pressing Enter with the box empty: what name does the game's confirmation show, and what does the mod say for it?

## Steps

Run 2: `grep -n "name-entry" message-log.txt` in `MetaphorSessions/2026-12-08/run2`, and the records from 900000 to
915500 ms without `request`, `register`, `selected` and `input` lines. Release run: `grep -n "private\|<name>"
report-log.txt` in `MetaphorSessions/2026-12-08/release-run1`. Ghidra 12.2 headless through `scripts/dev/ghidra.ps1
batch`: `offset 0x458`, `offset 0x460`, `decompile` of `0x4ff5d0`, `0x4fee60`, `0x4fea00`, `0x4ff900`, `0xe8e510`,
`0x7bbc30`.
