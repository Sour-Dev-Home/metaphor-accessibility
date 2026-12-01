# Camp Party rows past the first, from the by-ear session of 2026-11-30 (#1101)

- **Source:** the maintainer's by-ear session of 2026-11-30 (evening), Debug build of `main` at `53c3c73b`. Its
  `message-log.txt` and `transcript.txt` (one millisecond clock) were re-read offline with grep and awk; the game wasn't
  run for this note. The logs hold game text, so they stay local; only labels, units, slots, indexes, times and the
  spoken lines #1101 already quotes are kept.
- **Saved:** 2026-11-30.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Who sat in the party slots

- The session's one Order > Party formation read, 3886012 ms: `via=BattleFormation slot=0 unit=1`, `slot=1 unit=5`,
  `slot=2 unit=8`, `slot=3 unit=3`. Later hit records agree (`slot=1 unit=5` at 3977385, `slot=3 unit=3` at 4378421,
  `slot=2 unit=8 hpLeft=457 hpMax=546` at 4391510). No later formation line.
- No `formation-row` line: that probe is Order > Party's (in battle), and the session never opened Order > Party.

## Camp Party list (`StatusCharaSelChoice`)

- Opening, 4752056 to 4752067 ms: `MainMenu_Party_18`, then the same seven names as 2026-11-29 with `flags=9`
  (`CharaName_PC02_Stroll` serial 2, `_PC03_Hulkenberg` 4, `_PC04_Haizame` 7, `_PC05_Junus` 8, `_PC06_Eupha` 11,
  `_PC08_Basilio` 16, `_PC11_Gallica` 21), then the settled record `index=0 count=8`.
- Settled rows and what was said:
  - index 0 (4752067): "Party, Hikari, 550 HP, 392 MP, back row, 1 of 8" (unit 1, slot 0).
  - index 1 (4760452, again 4831890): "Strohl, 2 of 8" (label `PC02`, in no slot).
  - index 7 (4833799): "Gallica, 8 of 8" (label `PC11`, in no slot).
  - index 6 (4833922): "Basilio, 457 of 546 HP, 303 MP, front row, 7 of 8" (label `PC08`, unit 8, slot 2; the HP
    matches the 4391510 hit).
- So every row in a slot said its details and every row in none said only its name; rows 2 to 5 weren't visited.
