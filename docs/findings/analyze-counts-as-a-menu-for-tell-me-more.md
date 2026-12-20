# Battle's Analyse screen counts as a menu for F3, which says the skill's description and the spoils

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (the Debug report and transcript logs of by-ear sessions), and reading the mod's own source and tests
- **Sources:** none, see Steps; builds on
  [`battle-affinity-discovery-from-move-banner.md`](battle-affinity-discovery-from-move-banner.md) (the screen's class)
- **Functions:** none

For #1037, left open by #2315's hand-back. While the Analyse screen's cursor is called, its owner's class is
`BTL_AnalyzeChoice@ope@ui@app`, a screen the menus know as shown outside the menus (`BattleAnalyzeFocus.Screen`). So the
menus' details key takes F3 first and hides it from the battle's own F3, the enemy's look (`BattleMoreKey`): on Analyse,
F3 says the focused skill's description and the enemy's spoils (`BattleAnalyzeFocus.Details`). No routing change is
needed.

## Evidence

- **The cursor names the class.** Every cursor line logged on the screen carries
  `screen=BTL_AnalyzeChoice@ope@ui@app` (cursor class `0x22045e8`, flags `0x46`): in the report logs of the by-ear
  sessions of 2026-11-23 13.52.36, 2026-11-23 19.22.38, 2026-11-24 14.37.01 (3642078 to 3643321 ms) and 2026-12-01
  (26 lines; 366477 and 381117 ms among them). The screen class comes from `CursorOwners`, the choice that last handed
  out the cursor's manager, so the owner tracking takes this class.
- **The details key answered there, by ear.** In the 2026-12-01 session the cursor moved to the second skill at
  381117 ms, and at 382206 ms the transcript has the details line: the skill's description, then "Spoils:" with two
  items, then the enemy's found affinity, level and HP (the enemy line was later dropped from the details as said
  with the name, `BattleAnalyzeFocus` remarks). That session predates #2315's battle F3.
- **The order holds since #2315.** `FeatureModules.Create` adds `MenusModule` before `BattleModule`, and the input
  frame hands each control what the one before it left (`InputFrame`, `handed = control.Keys(handed)`). `MenuControls`
  keeps a screen marked `OutsideMenus` while its cursor is called recently and hides the details key there, so
  `BattleMoreKey` never reads the press. `AnalyzeTellMeMoreWiringTests` pins it composed as the mod composes it, and
  fails with the two modules swapped (tried while writing it).
- **Once Analyse closes,** its cursor goes quiet (`CursorEvents.QuietMilliseconds`) and F3 is the look again, as I.

**Why the details, not the look.** Analyse already says the enemy's name, found affinities, level and HP on entering
and on each enemy switch; the look adds what the enemy looks like, which the player can still get with I there. The
skill's description and the spoils are what the screen holds and speech hasn't said, so they are the "more".

**Left open.** With `battleAnalyse` off, the screen is still known, so F3 there says "No more details" and is still
hidden from the look. It is on by default. Whether F3 should fall back to the look then is [NEEDS VERIFICATION] by ear.

## Steps

1. Read-only, in the local folder of by-ear session logs: `grep -l "BTL_AnalyzeChoice" */report-log.txt`, then
   the cursor lines and the transcript lines around them in `session-2026-12-01`. The logs stay local; none is
   committed.
2. `dotnet test tests/Metaphor.Settings.Tests --filter AnalyzeTellMeMoreWiringTests`: both pass; with
   `MenusModule` and `BattleModule` swapped in `src/Metaphor.Composition/FeatureModules.cs`, the first fails with the
   look said instead.
