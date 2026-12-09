# The game's default keyboard bindings, read aloud in Key Configuration (issues #1503, #1507)

- **Source:** by-ear session of 2026-12-04 (the second of the day), Debug mod build of main `7260c6f0`. The maintainer
  listened to the game's Key Configuration screen, Keyboard tab, with a screen reader; the triage summary is the
  2026-12-04 comment on issue #1503, copied here on 2026-12-09. Positions are as spoken ("n of m"); not every row was
  visited. The comment's source was the transcript of the first run of that session folder (the second run has no
  key-table lines).
- **Saved:** 2026-12-09.
- **Game build:** Steam build 18330018 (`548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504`).
- **Method:** listening to the game's own bindings screen (a by-ear session, no tool beyond the mod's speech log).

## Results

Row labels are the screen's names for the commands (UI labels, not dialogue).

- **Common (23 rows):** 1 Move Character Forward `W`, 2 Backwards `S`, 3 Left `A`, 4 Right `D`; 5 Rotate Camera Up `I`,
  6 Down `K`, 7 Left `J`, 8 Right `L`; 9-12 Move Cursor Up/Down/Left/Right (spoken Num 8/2/4/6, see #1538); 13 Switch
  Page List 1 Left `1`, 14 List 1 Right `3`, 15 List 2 Left `Q`, 16 List 2 Right `E`; 17 Confirm `Space`; 18 Cancel/Back
  `C`; 20 Travellers' Voices `N`; 21 Switch Details/Archetypes `F`; 22 System Commands `H`; 23 Log `B`.
- **Event (3 rows):** 1 Auto Advance `X`, 2 Skip/Fast-Forward `F`, 3 Memorandum `Ctrl`.
- **Field (14 rows):** 1 Access/Interact `E`, 2 Blade-ride `V`, 3 Dash `Shift`, 4 Fae Sight `G`, 8 Map `M`,
  10 Reset Camera `0`.
- **Dungeon (14 rows):** 1 Access/Interact `E`, 2 Dodge `Ctrl`, 3 Dash `Shift`, 4 Fae Sight `G`, 5 Attack `Space`,
  6 Engage Squad Battle `V`, 8 Map `M`, 9 Lock On `R`, 10 Reset Camera `0`.
- **Battle (12 rows):** 1 Use Synthesis `Q`, 2 Raise Defences `H`, 3 Wield Arms `F`, 4 Use Skill `E`,
  5 Tactics/Escape `Tab`, 6 Yield Turn `N`, 7 Analyse `T`, 8 Assist `5`, 10 Auto-Battle `3`, 11 Use Item `R`.

Mod keys that clash with these defaults: N, J, K, L, I, G, V, C, F, H, B, Ctrl. In the field, Ctrl also brings up the
game's date/mission panel, which the status lines then read. L's first press leaks to the game (#1539). Arrow key names
are #1538.

The camera recentre key outside battle is `0` (Field row 10 and Dungeon row 10, "Reset Camera"). Whether the spoken "0"
is the top-row `0` or the numpad `0` was not distinguished [NEEDS VERIFICATION].
