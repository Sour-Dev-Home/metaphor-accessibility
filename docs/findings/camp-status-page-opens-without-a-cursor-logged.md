# The camp Status page has no cursor record: Y on Party opens it, and RB and LB step through the Party rows

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** [`camp-status-page-message-log-2026-11-29.md`](../raw-sources/camp-status-page-message-log-2026-11-29.md);
  builds on [`camp-skill-party-status-tactics-screens-static.md`](camp-skill-party-status-tactics-screens-static.md) and
  [`level-up-point-distribution-choice-static.md`](level-up-point-distribution-choice-static.md)
- **Functions:** none

For #218 and #156. The Status page logs no cursor record while open, so the mod's Status screen
(`StatusMenuChoice`, which the static note pairs with the page) never fired: that is why the page was silent by ear on
2026-11-29. The page opens on Y (`0x1000`) with the Party list's focused row, and each RB (`0x0800`) or LB (`0x0400`)
moves to the next or previous Party row; the mod's `StatusPage` follows that by the pad (testing setting
`statusPage`).

## Evidence

- **No cursor record.** From the Y press at 5636378 ms to mark 19, no cursor record of any class was logged, and no
  record named `StatusMenuChoice` appears anywhere in the session. Whether `StatusMenuChoice`'s handler runs at all, or
  is the page, is `[NEEDS VERIFICATION]`.
- **Opening.** Y on the Party list, focused on row 2 (Hulkenberg), fetched the stat names `System_General_01`, `_03`
  and `_05` to `_09` with flags 8, then that row's member's name (`CharaName_PC03_Hulkenberg`) with flags 9.
- **Switching.** Four RB presses each fetched the next Party row's name in the list's order (Heismay, Junah, Eupha,
  Basilio), each with cue 4. An LB then a RB fetched nothing but still played cue 4, so the page fetches a name only
  the first time; the mod can't take the character from the fetches. That LB went back one row is read from the
  fetch order and the cue, `[NEEDS VERIFICATION]` by ear.
- **Not seen.** A wrap past the last or first row, Gallica's row, the press that closes the page, and the keyboard's
  way in. The mod wraps at the Party list's count; `[NEEDS VERIFICATION]` by ear.
- **Values.** The page shows ATK, DEF and St to Lk. The mod says the level (unit `+0x20`, the logged note above), HP
  and MP (`+0xc`, `+0x10`), and St to Lk from the bytes at unit `+0x2a` that `UnitStat` (`0x3e6630`) reads
  ([level-up note](level-up-point-distribution-choice-static.md), static only). Read statically since, the page's
  numbers are those bytes plus equipment, and ATK and DEF are computed in `.text1`
  ([stats note](status-page-stats-with-equipment-static.md)); by ear still `[NEEDS VERIFICATION]`.

## Steps

1. Run a Debug build of `main` with the message log on; open the camp menu, Party, focus a member and press Y; press
   RB a few times, then LB; press F8 to mark.
2. In `message-log.txt`, take the lines between the Y press and the mark: `input pad0 buttons=`, `cursor`, `resolve`
   with `label=CharaName_` or `label=System_General_`, and `cue id=`.
3. Check for `screen=StatusMenuChoice` with `grep -c` over the whole log.
