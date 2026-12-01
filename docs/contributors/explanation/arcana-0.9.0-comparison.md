# Arcana 0.9.0 compared with ours

Arcana ([ChipsAhoiMcCoy/arcana](https://github.com/ChipsAhoiMcCoy/arcana), tag `v0.9.0`, commit `dc50727`) is the
screen-reader mod for Persona 3 Reload. It is credited in `CREDITS.md`; the licence is zlib per its release page
([source](../../raw-sources/arcana-0.9.0-release-2026-12-01.md), which flags that the licence needs checking at the tag
before any code is copied). This page uses only its release notes: ideas, no code. Persona 3 Reload and Metaphor are
different games, so a feature's wording and trigger need checking by ear on Metaphor
(AGENTS.md rule 1); anything about our own behaviour that I did not read in code or docs is marked
[NEEDS VERIFICATION].

Classes: **have** (built), **partial** (built, something missing), **gap** (not built), **n/a** (P3R-only; the Metaphor
equivalent is named if there is one). Setting names are from `docs/players/reference/settings.md`.

| # | Arcana 0.9.0 item | Class | Ours |
|---|---|---|---|
| 1 | Turn line says whose turn and the target, HP and SP on keys | have | `battleTurnLine`, `battleHpMp` (HP and MP key). An "at each turn" toggle is not there; not needed unless the turn line carries HP. |
| 2 | Stat changes say whose; whole-side skill names the side | partial | `battleBanners` + `battleBannerNames` (#692). Side naming ("Party: Attack up") [NEEDS VERIFICATION]; audits #954, #1273 open. |
| 3 | Ailment wearing off names who and which | gap | `battleConditions` says new conditions only (#164 open). Nothing on expiry. |
| 4 | Enemy getting up from a Down; enemy joining mid-battle | gap | #772 (stun) and #695 (turn icons) open; nothing for reinforcements. |
| 5 | Damage said before the Down or ailment it causes | unknown | `settings.md` documents `battleOutcomes` as spoken after a hit's number, so damage first; confirm by ear [NEEDS VERIFICATION]. Bug class, see below. |
| 6 | All-Out Attack total damage | gap | #695 (All-Out equivalents) open. |
| 7 | Assist says what the navigator suggests | gap | #263 open. |
| 8 | Target line names nullified resistances, walls, a raised critical rate | partial | `battleAffinities` says weak and resists ("weak to Fire, resists Ice"). Nullify, barriers and critical rate [NEEDS VERIFICATION]; #1273 covers barriers. |
| 9 | Victory screen: one line per page with its position, arrows read the rest | partial | `battleResultsText`, `battleRewards`, `battleRewardExp` (testing). #1092 (materials, money) and #1093 (rank-up) open; per-page position and arrow reading not built. |
| 10 | Menu animation speed (also Shuffle Time, victory), default 16x | gap | No player setting in `settings.md` or `src/` (only a layout-animation observer, #809). #958 (spike) is closed; its finding is not linked from the player docs [NEEDS VERIFICATION]. Shuffle Time is P3R-only. |
| 11 | Persona page ends with the game's lore text | partial | Metaphor equivalent is the archetype description. `archetypeTree`; #933 (R3 reads description) open. |
| 12 | Passive skills say "passive", not a cost | partial | `skillMenuCosts`; passive wording [NEEDS VERIFICATION]. #1104 open. |
| 13 | Igor's skill change after fusion, "Check skills" | n/a | No fusion. Nearest: Battle Synthesis (#924 open) and archetype awakening (#625). |
| 14 | Key configuration names every key and button | have | `keyConfigBindings` (#589), `buttonNames`. |
| 15 | Mail "unread", picture texts, "New mail" with the area | n/a | No mail in Metaphor that I know of [NEEDS VERIFICATION]. |
| 16 | Shops name item, count and total before buying | partial | `shopMenu`, `shopDescriptions`. Count and total line [NEEDS VERIFICATION]. |
| 17 | Save list numbers slots as the game does | have | `saveSlots`, `saveSlotDetails` (#622). |
| 18 | Calendar reads only days with plans | partial | `calendar`; days-with-plans filter [NEEDS VERIFICATION]. |
| 19 | Missing persons deadline; quest tabs and request numbers | n/a | Metaphor equivalent is the quest list: `questList`; deadlines and numbers [NEEDS VERIFICATION]. |
| 20 | Sorting said (Fusion Search, compendium, requests) | gap | No sort-order line found. Equivalents: item lists and the Archetype Tree. No issue. |
| 21 | Tutorial pictures described | partial | `tutorials` reads title and pages; pictures not described. |
| 22 | DLC notices and New Game Plus carry-over read | partial | New-game flow audit #953 and #1274 open; `difficultyDescriptions` (#1271 open). |
| 23 | Social Link reversal or recovery said | n/a | Metaphor equivalent: follower bonds, `followerList`. |
| 24 | Events (triggers, Gatekeepers, objective mark) on the sonar, listed at any distance | partial | `sonar`, `landmarks`, `objectiveGuidance`; story triggers as a category [NEEDS VERIFICATION]. #652, #1097, #1215 open. |
| 25 | Number-key categories reordered | have | `nearbyCategories` (#697 closed). Order is ours to tune for Metaphor. |
| 26 | Town map names the area each person is in | partial | `travelMap`, `mapCursor`; #586 (area name). Person-per-area not built. |
| 27 | Settings shorter, regrouped; always-on options; key hints dropped for F1 | have | Grouped in `settings.md`; `keyHelp`, `menuKeysOnOpen`; #1029 open. Folding rarely-changed options into "always on" is a design choice we have not made. |

Counts: have 5 (1, 14, 17, 25, 27), partial 11 (2, 8, 9, 11, 12, 16, 18, 21, 22, 24, 26), gap 6 (3, 4, 6, 7, 10, 20),
unknown 1 (5), n/a 4 (13, 15, 19, 23). Total 27.

## Bug classes we may share

From the 0.9.0 notes and the 0.6.0 to 0.8.1 notes in the raw source:

1. **Order of a hit's lines** (0.9.0): damage said after the Down or ailment it caused. Check the order of
   `battleHits` and `battleOutcomes` lines on a weakness hit.
2. **Anonymous status events** (0.9.0): an ailment or buff ending, or a stat change, with no unit named. Check
   `battleBannerNames` on every banner kind, including expiry.
3. **Whole-side effects** (0.9.0): a skill on all enemies or the party read as one unit's. Check the banner and hit lines.
4. **One long results line** (0.9.0): the victory screen as a single string. Ours says "Victory", then the results
   text, then rewards; check each is its own utterance and that the repeat key is page-aware.
5. **Row not re-read on return** (0.6.0): coming back from a quantity, page or prompt to a list row. Related: #1088.
6. **Double or dropped keys at a low frame rate** (0.7.0). Check `PadHold` and `shoulderHold` timing.
7. **Input delay setting** (0.8.0): Arcana removed its trigger delay so triggers "reach the game at once". Compare
   `shoulderHold` ("hold or tap") for added latency.
8. **Ducking changed volumes** (0.8.1): character voices stayed far too loud after a ducking change. Relevant when
   description audio ducking lands (#822).
9. **Materials counted backwards** (0.8.0, Special Fusion): a cost line read in the wrong order. Compare #924.
10. **Same speaker named again each window** (0.6.0): check `dialogue` on a speaker continuing over several windows.

## Top 8 candidates for chapter 1

Ranked by value to a blind player of Chapter 1. The maintainer chooses; no issues were filed.

1. **Say who an ailment or buff ends on, and which** (rows 2, 3). A silent status change makes the next turn
   unreadable. Joins #164, with the by-ear check in #1273.
2. **Check and fix the order of a hit's lines** (row 5). Bug class 1; a weakness hit is in every early fight. Joins
   #954 as an audit item.
3. **Victory screen one page at a time, with position and arrows** (row 9). Players hear the rewards first, then
   levels. Joins #1092 and #1093.
4. **Enemy gets up from a Down; an enemy joins** (row 4). Tells you when your advantage ended. Joins #772 and #695.
5. **All-Out Attack total damage and Assist suggestion** (rows 6, 7). Both are decisions the player makes by ear.
   Joins #695 and #263.
6. **Menu animation speed** (row 10). Fast menus matter for screen-reader pace. Open a new issue after reading
   what #958 found.
7. **Multi-hit attacks: each hit, total on the last** (0.8.0, 0.7.0). `battleHitSpeech` has summary, numbers and
   both levels; whether a multi-hit total is read on the last hit is [NEEDS VERIFICATION]. Joins #855 (AoE hits) or opens one.
8. **Target line: nullify, barrier and critical rate** (row 8). Stops wasted turns on a wall. Joins #1273 (barriers)
   and #692.
