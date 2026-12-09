# Release notes: v0.1.0 (published)

The text published for the `v0.1.0` release on GitHub (#468), on 2026-12-09. The mod is for the Steam version of
Metaphor: ReFantazio on PC, single-player only. This copy is the record; the release page is the source players read.

## Published text

**Metaphor accessibility 0.1.0: technically playable blind, to the first boss**

This is the first stable release. With a screen reader, you can play from a new game through name entry, the tutorial and the first boss without sight. Past the first boss, parts of the game are read and parts aren't yet.

- Easiest: download `metaphor-accessibility-v0.1.0-installer.exe`, press Enter on it and choose Run. It's the spoken installer in one file, with nothing to unzip. The zip, `metaphor-accessibility-v0.1.0.zip`, holds the same installer.
- Install it with [the install guide](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/install-the-mod.md).
- Check your download first with [the download check](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/check-a-download.md). The exe and the zip are listed in `SHA256SUMS`, and both are attested.

### What it does

- Reads dialogue, reply choices, menus, name entry (with a spoken on-screen keyboard on the pad), tutorials, loot, quest screens and battle: turns, skills, hits, weaknesses, resists and results.
- Helps you get around in the field: a guidance beep to the objective, a sonar for people, objects and exits, enemy sight-zone pulses, and auto-walk.
- Every mod action has a keyboard key and a pad chord. `F1`, or LT + RT + Y on the pad, says the keys that work where you are.
- The mod's own settings menu is `F2`, or LT + RT + View.

What changed, in full, is in the [CHANGELOG](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/CHANGELOG.md).

### Known gaps

- Gallica's one-time battle question reads her line instead of the question (#1578).
- The New Bond screen after the first boss isn't read (#199).
- In battle's skill list, the repeat key doesn't repeat the skill yet.
- Steam version only, on one game build. After a game update the mod may not load until a new version is out.
- Tested with NVDA only.

If something is wrong, press `F8` when it happens, then follow [report a problem](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/install-the-mod.md#report-a-problem).

Not affiliated with ATLUS or SEGA. Free for everyone.
