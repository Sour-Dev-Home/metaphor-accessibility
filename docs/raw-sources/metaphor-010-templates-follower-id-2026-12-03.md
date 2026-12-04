# Metaphor 010 Editor templates: the follower ID enum (#199)

- **Source:** `DeathChaos25/metaphor-010-templates` at commit `cfccaa2f4e4352d2881884b1c7d61c53661259d3`, read through
  the GitHub REST API (`gh api repos/DeathChaos25/metaphor-010-templates/contents/metaphor_enums.bt?ref=cfccaa2f…`).
  No licence file, so nothing is copied: only names and values.
- **Saved:** 2026-12-03.
- **Game build:** the source names none; whether it matches `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504`
  (Steam build 18330018) is `[NEEDS VERIFICATION]` from this source alone.

`metaphor_enums.bt` declares `enum<short> FollowerID` (line 4256) with these values:

| Value | Name |
|---|---|
| 1 | `Gallica_Follower` |
| 2 | `Strohl_Follower` |
| 3 | `Hulkenberg_Follower` |
| 4 | `Heismay_Follower` |
| 5 | `Junah_Follower` |
| 7 | `Eupha_Follower` |
| 8 | `Basilio_Follower` |
| 9 | `Neuras_Follower` |
| 10 | `Maria_Follower` |
| 11 | `Catherina_Follower` |
| 12 | `Alonzo_Follower` |
| 13 | `Bardon_Follower` |
| 14 | `Brigitta_Follower` |
| 15 | `More_Follower` |
| 22 | `Prince_Follower` |

Values 0, 6 and 16 to 21 aren't named. The same file's `CharacterID` enum is a different numbering (`Eupha = 6`).
