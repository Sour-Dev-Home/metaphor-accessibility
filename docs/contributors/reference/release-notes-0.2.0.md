# Release notes: v0.2.0

The text for the `v0.2.0` release on GitHub (#2521), approved by the maintainer on 2026-12-29. The mod is for the Steam version of
Metaphor: ReFantazio on PC, single-player only. This copy is the record; the release page is the source players read.

## Published text

**Metaphor accessibility 0.2.0: described cutscenes**

Fifteen early cutscenes now have spoken descriptions, and the sounds that guide you are easier to hear.

- Easiest: download `metaphor-accessibility-v0.2.0-installer.exe`, press Enter on it and choose Run. The zip, `metaphor-accessibility-v0.2.0.zip`, holds the same installer.
- Install it with [the install guide](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/install-the-mod.md).
- Check your download first with [the download check](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/check-a-download.md). The exe and the zip are listed in `SHA256SUMS`, and both are attested.

### What's new

- **Described cutscenes.** The movie before the title screen, seven scenes early in chapter 1 and seven in your first days in the capital. Animated ones pause for an important description; press A, or Enter, to go on. The details key, R3 or `F3`, gives smaller details, or a short quiet knock when there is nothing to describe. "Chapter" is our own word; the game doesn't number chapters.
- **Items and chests are heard from farther,** up to 60 steps instead of 40, and louder under the music.
- **One clear enemy sound.** Nearby enemies now make two soft wooden notes, much louder than before, and faster once one has seen you. The older hiss, noticed and gave-up sounds are gone or off.
- **New pad buttons for the nearby list.** Hold LB: D-pad right and left step through it, up says where you are, down starts or stops the guidance. Buttons you changed yourself stay.
- **Laptop keys.** Every F-key action also has a key that needs no Fn, such as `/` for help.
- **Yes or no questions are heard in full,** where the answer used to cut the question off.
- **Steadier guidance** on slopes, and to targets you can't walk right up to.
- **A warning sound** when NVDA has stopped speaking the mod's lines, most likely because its sleep mode is on.
- **The objective key covers the rest of the story,** drafted from the game's data. Nobody has played those parts with it yet, so expect mistakes.

Everything is in the [CHANGELOG](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/CHANGELOG.md). Lines marked "testing" there are off unless you turn them on in the settings.

`F1`, or LT + RT + Y on the pad, says the keys that work where you are. The settings menu is `F2`, or LT + RT + View.

### Known gaps

- Only those fifteen scenes are described. The seven in the capital haven't been checked by ear yet.
- Auto walk heads straight for the beep, so it can run into boxes in cluttered places, like the mine's stealth tunnel (#2143).
- In some later areas the objective key finds nothing to lead to.
- After Grand Trad, parts of the game are read and parts aren't yet.
- Steam version only, on one game build. After a game update the mod may not load until a new version is out.
- Tested with NVDA only.

If something is wrong, press `F8` when it happens, then follow [report a problem](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/install-the-mod.md#report-a-problem).

Not affiliated with ATLUS or SEGA. Free for everyone.
