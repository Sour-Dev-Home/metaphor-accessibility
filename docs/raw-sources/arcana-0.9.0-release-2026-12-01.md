# Arcana 0.9.0 release notes (and 0.6.0 to 0.8.1 for context)

- **Source:** <https://github.com/ChipsAhoiMcCoy/arcana/releases/tag/v0.9.0>, read with `gh release view v0.9.0 -R ChipsAhoiMcCoy/arcana`;
  also the notes of `v0.6.0`, `v0.7.0`, `v0.8.0` and `v0.8.1` the same way.
- **Saved:** 2026-12-01.
- **Tag:** `v0.9.0` (pre-release, published 2026-12-01T08:10:10Z), a lightweight tag pointing at commit
  `dc5072774e9961cc36bd16e397c08b9de32452a8` (`gh api repos/ChipsAhoiMcCoy/arcana/git/ref/tags/v0.9.0`).
- **Licence:** the release notes say "The mod itself is under the zlib license", and earlier notes here record Zlib. A
  request for this note called it GPL-3.0; the release page says zlib. [NEEDS VERIFICATION: check `LICENSE` at the tag
  before copying any code.] No code was read for this note and none is copied.
- **Game build:** none; this is another project's release notes about Persona 3 Reload.

Earlier Arcana notes (not repeated here): `arcana-v0.1.0-alpha.3-2026-11-16.md`, `arcana-combat-navigation-2026-11-22.md`
(v0.5.0), `arcana-audio-origins-2026-11-23.md`, `arcana-p3r-calendar-shop-quest-screens-2026-11-19.md`.

## 0.9.0 items (own summary, short quotes)

Battle
- Turn line names whose turn and the target, no HP/SP; party keys 1 to 4 and Backslash read them; option "HP and SP at
  each turn" restores it.
- Stat changes say whose: "Fleetfooted Cavalry: Attack reverted!"; a whole-side skill names the side: "Party: Attack up!".
- An ailment wearing off names who and which; an enemy getting up from a Down is said; an enemy joining a battle under
  way is announced.
- "A hit's damage comes before its Down or ailment"; All-Out Attack says its total damage; Assist says what the
  navigator suggests; the target line names nullified resistances, walls, Stagnant Air and a raised critical rate.
- Victory screen: "one line per page with its position", arrows read the rest (items, level ups, HP and SP). Menu
  animation speed also speeds Shuffle Time and the victory screen.

Menus and screens
- Persona status page ends with the game's lore text; passive skills say "passive" where active ones say cost.
- After fusion, Igor's skill change can be checked: "Check skills".
- Key configuration names every key and button (many were "key code" and a number).
- Mail says "unread"; picture-only texts are read; "New mail" comes with the area's name, once you can move.
- Shops name item, count and total before buy or sell. Save list numbers slots as the game does. Calendar reads only
  days with plans.
- Missing persons list says each case's deadline. Quest names its tabs and each request's number. Sorting in Fusion
  Search, the compendium and Elizabeth's requests says the order.
- Tutorial pictures described; DLC notices and New Game Plus carry-over list read; a Social Link's reversal or recovery
  said as such.

Exploring
- Events (story triggers, Gatekeepers, full-moon Shadow, objective mark) sound on the sonar and are listed at any
  distance.
- Number-key categories reordered: 1 Exits, 2 Objects, 3 Events, 4 Shadows, 5 People, 6 Shops, 7 Doors.
- New option "Town map areas": the town map names the area each person is in; entrances say who is there.

Settings
- Settings shorter and regrouped, new Tartarus and Battle categories. Always dash, Shadow alerts, Shadow sight, lower
  pitch behind you and keeping heading through passages are always on. "Menu key hints on entry" and "Emote marks" are
  gone: F1 reads a menu's keys.
- Menu animation speed defaults to 16 times on a new install.

Known issues listed: right-stick scan has no keyboard key (we have one: `field.stickScan`); translations unchecked.

## Context from 0.6.0 to 0.8.1 (one line each)

- 0.8.1: Theurgy descriptions over the shouts; fixed character voices playing far too loud since 0.8.0.
- 0.8.0: self-update; icons and badges spoken; emote marks; gear Effect and compare arrows; keys 1 to 4 step through
  each member's HP/SP/ailments/buffs; "Multi-hit attacks read each hit again, with the total on the last"; greyed
  skills "not enough", WEAK badges, unknown affinities; "Triggers reach the game at once: the Trigger delay setting is
  gone"; "Special Fusion counted its materials backwards; fixed".
- 0.7.0: battle scene descriptions; stairs as points of interest; "Game over is one press"; "Time's up", "Escaped",
  Full Analysis results and "1 More!" said; achievements said as they unlock; "At a low frame rate menus no longer
  ignore or double keys"; "Always advantage" option.
- 0.6.0: 13 languages; on-screen keyboard for the contract on a controller; Alt to walk; Always dash; "no more 'Stuck'
  beside furniture" in auto-walk; people list says who has something to say; "Coming back to a menu row from a
  quantity, page or prompt reads that row again"; "A speaker who goes on across message windows ... is no longer
  named again"; a crash while a description held a 3D scene.
