# Release notes: v0.2.1

The text for the `v0.2.1` release on GitHub, approved by the maintainer on 2026-12-30. The mod is for the Steam version of Metaphor: ReFantazio on PC,
single-player only. This copy is the record; the release page is the source players read.

## Published text

**Metaphor accessibility 0.2.1: find every door and shop**

A small update: the mod can now list every door and exit around you, and it talks over the game less.

- Easiest: download `metaphor-accessibility-v0.2.1-installer.exe`, press Enter on it and choose Run. The zip, `metaphor-accessibility-v0.2.1.zip`, holds the same installer.
- Install it with [the install guide](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/install-the-mod.md).
- Check your download first with [the download check](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/check-a-download.md). The exe and the zip are listed in `SHA256SUMS`, and both are attested.

### What's new

- **Every door and exit in the area.** Hold RB and press X, or press `F3`, to hear the area described, then each door and exit, nearest first: where it leads, what kind of shop it is, and whether you have been through it. `6`, or RB and Y, says how much the whole area holds.
- **To go to a door that is near you:** hold RB and press D-pad down until you hear "Doors and exits", hold LB and press D-pad right until you hear the one you want, then hold LB and press Y to walk there.
- **The narrator is no longer talked over** on most day cards, with voiced lines on auto and English voice. When a card counts days, the mod says the number after the card closes.
- **Fewer key warnings.** The mod no longer warns that its own default keys are also game keys. A clash you made yourself is said once, while you walk around.

Everything is in the [CHANGELOG](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/CHANGELOG.md). Lines marked "testing" there are off unless you turn them on in the settings.

`F1`, or LT + RT + Y on the pad, says the keys that work where you are. The settings menu is `F2`, or LT + RT + View.

### Known gaps

- The changes in this version passed our automated checks, but haven't been played through yet. An earlier build's door list was, and worked well.
- The town map doesn't say its places yet. Reading them, and guiding you to shops farther away, are testing settings: `areaMap` and `nearbyPlaces`.
- Two countdown cards are still read over the narrator.
- Only fifteen scenes are described. The seven in the capital haven't been checked by ear yet.
- Auto walk heads straight for the beep, so it can run into boxes in cluttered places, like the mine's stealth tunnel (#2143).
- In some later areas the objective key finds nothing to lead to.
- After Grand Trad, parts of the game are read and parts aren't yet.
- Steam version only, on one game build. After a game update the mod may not load until a new version is out.
- Tested with NVDA only.

If something is wrong, press `F8` when it happens, then follow [report a problem](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/install-the-mod.md#report-a-problem).

Not affiliated with ATLUS or SEGA. Free for everyone.
