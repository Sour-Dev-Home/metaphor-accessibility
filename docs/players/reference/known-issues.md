# Known issues

What the mod does not do yet, or does wrongly, that can get in your way while testing. Status as of 2026-12-01, from the
[v0.1.0 checklist](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/546). Each entry links its issue; add
what you hear to it, or use the Alpha feedback form ([Report a problem](../how-to/install-the-mod.md#report-a-problem)).
Most important first.

- **Shops are not spoken.** Quantities and prices are not said.
  [#197](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/197)
- **"New entry" pop-ups are silent.**
  [#544](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/544)
- **Battle targeting says only the enemy's name** (`battleTargetSpeech`). Not yet its
  HP, or which one it is when several enemies share a name.
  [#253](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/253)
- **The "enemy noticed you" cue may still miss some chases.** It stays silent when an enemy goes straight into an
  attack, since the game sounds its own, and the falling gave-up sound isn't yet checked by ear. The sight-zone
  sound's new default, pulse (`field.sightZoneSound`), and its wall and floor checks are not yet heard in the game. [#649](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/649),
  [#693](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/693)
- **Poison is not announced properly.** A hit that poisons an enemy can say nothing, and the names the testing
  `battleConditions` gives each condition are not checked by ear yet.
  [#164](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/164)
- **Level-ups and new archetypes are not confirmed by ear yet.** The results screen says the experience and money, but not who
  levelled up or what changed.
  [#624](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/624),
  [#625](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/625),
  [#1092](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1092)
- **Analyse is incomplete.** Switching enemies with `LB` and `RB`, and the affinities you have found, are not checked yet.
  [#255](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/255)
- **Keyboard-only gaps.** The "Skip?" question opened with Escape hasn't been checked by ear yet; it is spoken on a
  controller. More gaps are likely, since the mod was tested with a controller first.
  [#1307](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1307),
  [#809](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/809)
- **Allies' HP has no maximum.** It says the number left, not "of" the full amount. This waits on research into how the
  game works it out. [#1287](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1287)
- **No one has played chapter 1 blind from a new game with the mod yet.** Expect gaps nobody has found.
  [#627](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/627)

Settings marked "testing" in [the settings reference](settings.md) are off by default; the pages here say when a
feature needs one.
