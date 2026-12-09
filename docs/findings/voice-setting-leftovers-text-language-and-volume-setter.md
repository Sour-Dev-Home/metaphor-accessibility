# The text-language address and the voice-volume setter are still unknown, with what was tried

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and listening to the game's CRI audio calls, as
  those community mods do; and reading the game's own files offline
- **Sources:** [`game-session-1-2026-11-20.md`](../raw-sources/game-session-1-2026-11-20.md),
  [`voice-cues-session5-2026-11-17.md`](../raw-sources/voice-cues-session5-2026-11-17.md)
- **Functions:** none

The two RE leftovers of #57, kept here from #103 and #812. Neither blocks anything: #57 works with the voice-language
read in [`voice-language-values.md`](voice-language-values.md).

1. **Text-language address.** Since pinned statically (#1178): `base+0x27a8c74` is the text language, see
   [`text-language-global-static.md`](text-language-global-static.md); its values other than 2 are still
   `[NEEDS VERIFICATION]` in game. Before that: whether it was the text language was unknown. It stayed 2
   while the voice language moved to Japanese. The `system.sav` record that holds the voice language is also
   `[NEEDS VERIFICATION]`: likely one of ids 6 to 8, see
   [`voice-language-persisted-in-system-save.md`](voice-language-persisted-in-system-save.md).
2. **Voice-volume setter.** Not found. The three CRI setters the mod listened on logged nothing while the voice slider
   moved, so #57's "voice muted" rule has no read of it `[NEEDS VERIFICATION]`.

## Evidence

- **`0x27a8c74`.** In session 1 (game session of 2026-11-20) it read 2 while the voice language read 1 (Japanese) and
  `0x27a8c78`/`0x2dff8e4` also read 1 (table in `voice-language-values.md`). That fits a text language that didn't
  change, not proof of one; the text language wasn't switched.
- **`system.sav`.** Twelve records, ids 6, 7 and 8 hold 2 and id 9 holds 1 in a file written with English voice. One
  file can't tell which record is the voice language. The settle step, not yet run: copy `system.sav` before and after
  switching the voice language and compare the records.
- **Volume setter.** In the capture session 5 run (Debug mod from `capture-1` at `219282c`, 35 minutes), no
  `category-volume`, `player-volume` or `player-category` record appeared at start-up, while the slider moved, or when
  set to 0 and back. The game doesn't apply the option through `criAtomExCategory_SetVolumeById`,
  `criAtomExPlayer_SetVolume` or `criAtomExPlayer_SetCategoryById` at the addresses the listeners used, or those
  addresses aren't those functions. Untried: by-name category volume, AISAC controls, a bus volume, the game's own
  mixer.

## Steps

Nothing new was run for this note; it records what the two sources show.

1. To settle point 1: with the game closed, copy `system.sav` (read-only, from the save folder), switch the voice
   language in Settings, quit, copy it again, and compare record by record. For the text language, switch it too and
   watch `base+0x27a8c74` with `session.ps1 inspect`.
2. To settle point 2: listen on the other CRI volume calls named above, or trace the settings page's slider handler,
   then confirm by moving the slider with the listener on.
