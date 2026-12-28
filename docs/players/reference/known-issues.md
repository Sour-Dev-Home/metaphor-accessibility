# Known issues

What the mod does not do yet, or does wrongly, that can get in your way while testing. Status as of 2026-12-16, after `v0.1.0`, from the
[v0.1.0 checklist](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/546). Each entry links its issue; add
what you hear to it, or use the Alpha feedback form ([Report a problem](../how-to/install-the-mod.md#report-a-problem)).
Most important first.

- **Shops are not spoken.** Quantities and prices are not said.
  [#197](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/197)
- **"New entry" pop-ups are silent.**
  [#544](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/544)
- **Battle targeting says the enemy's name and place, not its HP.** `battleTargetSpeech` says "Sword Scourge, 2 of 3".
  The enemy keys (`K`, `J`, `L`) say HP. [#253](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/253)
- **The "enemy noticed you" cue may still miss some chases.** It stays silent when an enemy goes straight into an
  attack, since the game sounds its own. The steady drone from every nearby enemy (`field.sightZones`) is new and not yet
  heard in the game. [#649](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/649),
  [#1704](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1704)
- **Poison is not confirmed by ear.** The `battleConditions` setting now reads what a hit gives, but no poisoning
  hit has been heard with it yet, and the names it gives each condition are not checked by ear yet.
  [#164](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/164)
- **Level-ups and new archetypes are not confirmed by ear yet.** The results screen says the experience and money, and
  `battleLevelUps` says who levelled up. A newly gained archetype has no cue yet.
  [#625](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/625),
  [#1092](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1092)
- **Analyse is not confirmed by ear.** Switching enemies with `LB` and `RB`, and the affinities you have found, are
  not checked yet. [#255](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/255)
- **Keyboard-only gaps.** The mod was tested with a controller first, so more gaps are likely on a keyboard.
  [#1307](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1307)
- **No one has played chapter 1 blind from a new game with the mod yet.** Expect gaps nobody has found.
  [#627](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/627)

Settings marked "testing" in [the settings reference](settings.md) are off by default; the pages here say when a
feature needs one.
