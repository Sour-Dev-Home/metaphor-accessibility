# PlayStation and Switch pads reach the game only through Steam Input's glyph type today; direct support means feeding the game's pad read

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Desk research over existing findings and saved sources; no new game analysis.
- **Sources:** docs/raw-sources/pad-libraries-and-steam-input-2026-11-29.md; docs/raw-sources/input-route-2026-11-16.md; docs/raw-sources/unseen-desire-0.1.7-2026-11-17.md
- **Functions:** none

Research for [#878](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/878). The game reads pads through
`XInputGetState`, so a PlayStation or Switch pad works for the game only when something presents it as XInput (Steam
Input, or a wrapper). The mod does not read pads itself; it reads the game's pad mask, so direct support is a change
to what the game sees, not to our own reader.

## Evidence

**1. The game.** The game's one `XInputGetState` caller is `PadRead`, and its only XInput vibration import is
`XInputSetState` ([pad-rumble-pipeline-static](pad-rumble-pipeline-static.md), `input-route-2026-11-16.md`). The
findings searched (`grep` of `docs/findings` for xinput, steam input, dinput) show no DirectInput or HID use; a full
import-list check is `[NEEDS VERIFICATION]`. The game also queries Steam Input (`PadGlyphSetFromSteam`) to pick PS4, PS5
or Switch glyphs ([pad-icon-glyph-tables-static](pad-icon-glyph-tables-static.md)); that only chooses icons. Whether
the game takes pad *input* from Steam's native API instead of XInput is `[NEEDS VERIFICATION]`
(`input-route-2026-11-16.md`). So: no native DualSense or Switch Pro input found; Steam Input presenting an Xbox-style
pad is the only path seen.

**2. Our side.** In `src` the mod hooks `PadRead` (`src/Metaphor.Hooks/PadReadHook.cs`) and works on the game's 16-bit
mask by XInput bit (`src/Metaphor.Core/Settings/BindingNames.cs`, `InputFrame`). It has no XInput or HID code of its
own. Direct support would need:
- a HID reader per family (DualShock 4, DualSense, Switch Pro: report formats, USB versus Bluetooth, Switch's
  initialisation handshake), or a library that does it;
- a mapper from those to the game's mask, written into the `PadRead` result (the mod then injects input, a new
  capability, and the pad is seen twice if Steam Input is also on);
- button names for #109 (the glyph tables already hold PlayStation and Switch names);
- rumble if wanted: HID output reports, since the game's `XInputSetState` would not reach the pad.

Libraries (licences and versions in the raw source): SDL3 (Zlib, release-3.4.20) with its gamepad API and the community
mapping database (Zlib); its coverage and rumble for these three families is `[NEEDS VERIFICATION]` from SDL's own docs.
HIDAPI (choose BSD-3-Clause or GPL-3.0) is low level and leaves every report format to us. C# bindings: SDL3-CS (MIT,
no GitHub releases, so pin a package version or commit). All are GPL-3.0-compatible; each ships as a pinned
third-party library (ADR 0005) plus a native DLL, which the release checks must allow.

**3. Steam Input path.** Per Steam's docs the player enables the pad type in Steam > Settings > Controller, with the pad
connected, then opens the game's controller configuration. The pages fetched cover PS4 only; PS5 and Switch Pro steps,
and whether Steam's controller settings are screen-reader accessible, are `[NEEDS VERIFICATION]` (the docs are silent).
Wrappers such as DS4Windows make Steam see an Xbox pad and lose PlayStation glyph detection.

**4. Other mods.** Unseen Desire (P5R, heavenay.com) says Xbox pads work as they are, and PlayStation and Switch Pro
pads work "with no Steam Input and no DS4Windows", a PlayStation pad hearing its own button names
(`unseen-desire-0.1.7-2026-11-17.md`). Its method is not published (docs only, no code read). Idea only, credited by
name; it shows players ask for this.

## Options

| Option | Cost | Risks |
| --- | --- | --- |
| A. Document Steam Input (test PS4, PS5, Switch Pro once, write a short guide) | Small: docs plus a by-ear test with the pads and NVDA | Steam's UI may be hard with a screen reader; non-Steam installs get nothing |
| B. Direct support via SDL3, feeding `PadRead` | Large: a feature project, native dependency, real-pad tests, #109 names, optional rumble | Input injection and a new DLL: full security review; double input with Steam Input; per-pad quirks; rule 5 review of the injection point |
| C. Direct support via HIDAPI and our own parsers | Largest: three report formats by hand | Same as B, plus parser correctness |
| D. A now, B later only if testers report A fails | A's cost now | Delays direct support |

## Recommendation

D: write and test A first (it also answers the open Steam Input questions in `input-route-2026-11-16.md`), and keep B
(SDL3, not hand-written HID) as the follow-up if a blind tester cannot set Steam Input up. The decision is the
maintainer's: A only, or commit to B.

## Steps

1. `gh issue view 878 --comments` (no comments on 2026-11-29).
2. `grep -rn -i -E 'xinput|steam input|dinput' docs/findings`; `grep -rn -i -E 'XInput|InputFrame' src`.
3. Library facts: `gh api repos/<owner>/<repo>/releases/latest` and `.../license`, as in the raw source.
