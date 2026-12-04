# A keyboard-only player has a key for every mod action, but auto-walk, speech stop and several prompts still assume a pad

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the mod's own code and docs (no game analysis, so no ADR 0002 row applies)
- **Sources:** [`battle-key-bindings-2026-11-22.md`](../raw-sources/battle-key-bindings-2026-11-22.md); the findings
  and files cited in each row
- **Functions:** none

Static audit for #1307, from `main` at `25c875a5`; nothing here was run against the game. Every mod action that has a
pad binding also has a keyboard key ([keys and speech](../players/reference/keys-and-speech.md), lines 19 to 46;
[settings](../players/reference/settings.md#keys), lines 380 to 430), so no mod binding is pad-only; pad-only
behaviour without a binding is K4. The gaps
are features that act on the pad's state, lines that name keys by their defaults, and the game's own keyboard bindings,
which are recorded only for battle. Each row is `[NEEDS VERIFICATION]` by ear unless it says otherwise.

## Evidence

### Gaps not yet in an issue

Ranked by what a blind keyboard-only player loses in chapter 1. Size: S is under a day, M a few days, L more.

| # | Area | What is missing | Evidence | By ear | Size |
|---|---|---|---|---|---|
| K1 | Field | Auto-walk and cursor walk can't move a keyboard-only player: they push the left stick of a pad read, which isn't made with no pad connected. `H` still says "Auto-walk on" (`:176-180`), and nothing moving is `[NEEDS VERIFICATION]`. | `src/Metaphor.Features.Field/AutoWalk.cs:7-15`, `:176-180`; [`pad-sticks-in-pad-state-static.md`](pad-sticks-in-pad-state-static.md) lines 40-41; settings.md:221, :231 | Yes: `H` with no pad connected | M (inject movement keys) or S (say it needs a controller) |
| K2 | Game keys | The game's default keyboard bindings are recorded for Battle only. Common (23 cells), Event (3), Field (14) and Dungeon (14) are not, so the mod's keyboard defaults (field `N K J L G [ ] Z V B H O U F5`, the arrows for the map cursor; dialogue `R T P O U`; menus `F`; `F8`) are unchecked against them. A clash takes a game action from a keyboard-only player where the mod hides the key. | [`key-config-bindings-and-capture-static.md`](key-config-bindings-and-capture-static.md) (sub-tab table); [`battle-key-bindings-2026-11-22.md`](../raw-sources/battle-key-bindings-2026-11-22.md); keys-and-speech.md:57, :103, :144 | Yes: read the Keyboard tab of each sub-tab aloud | S session, then S per clash |
| K3 | Battle | The command wheel's keyboard line is a fixed string of default keys: it ignores keyboard remaps, though the live binding map holds each action's key at `+0x1c`, and it has no Formation or Target keys, which the pad line has. | `src/Metaphor.Features.Battle/CommandWheel.cs:18-26`, `:31-36`; [`live-action-bindings-static.md`](live-action-bindings-static.md) (the value's three fields) | Yes: the Formation and Target keys | S |
| K4 | Speech | No key press stops the mod's speech. `padSpeechStop` cuts speech on a pad press; its keyboard read hands the keys on and stops nothing. Whether the screen reader's own key-press interrupt covers the mod's lines is unknown. | `src/Metaphor.Features.Menus/PadSpeechStop.cs:6-12`, `:53`; keys-and-speech.md:13-15 | Yes: menu moves with NVDA's default settings | S |
| K5 | Prompts | The game-over and Skip? lines name the default keys, "Space" and "Escape", not the player's binding. | `src/Metaphor.Features.Dialogue/GameOverScreen.cs:73`; `src/Metaphor.Features.Menus/SkipSceneQuestion.cs:143` | No | S |
| K6 | Field | The camera-tilt warning says how to recenter only after pad input ("press right stick to recenter"); the keyboard key that recenters is unknown. | `src/Metaphor.Features.Field/TiltWarning.cs:179` | Yes: find the key | S |
| K7 | Device | Before any input the mod counts the device as a controller, unless the game's glyph global names one, so a keyboard-only player's first lines may name pad buttons. | `src/Metaphor.Core/Input/LastInputDevice.cs:10-13`; [`game-over-component-and-input-device-static.md`](game-over-component-and-input-device-static.md) lines 15-16 | Yes: title screen before the first key | S |
| K8 | Docs | The player keys table says the name read-back key is "Coming", though `Ctrl+R` is in the code; the table has no rows for `Ctrl+R`, the objective key `O` or the scan key `U`. | keys-and-speech.md:48; settings.md:391, :417, :419 | No | S |

### Gaps already in an issue

| Area | What is missing | Evidence | Issue |
|---|---|---|---|
| Prompts | A button icon after keyboard input is said as "key", not the bound key, in tutorials, field prompts and dialogue. | `src/Metaphor.Core/Messages/GameTerms.cs:116-118`, `:206-216`; settings.md:162 | #109 (decided 2026-11-22: say the key's name) |
| Prompts | The game's prompt bar is not read; F1 says only the mod's keys. | keys-and-speech.md:198-200; [`button-prompt-guide-bar-static.md`](button-prompt-guide-bar-static.md) | #1029 |
| Name entry | Typed characters are echoed; `Ctrl+R` read-back and the confirm question still need their by-ear check. | `src/Metaphor.Features.Menus/NameReadBack.cs`; settings.md:391 | #585 |
| Settings | Key Configuration's grid and its rebind prompts and clash dialogs. | [`key-config-bindings-and-capture-static.md`](key-config-bindings-and-capture-static.md) | #589, #564 |
| Keys | Changing mod keys in F2, and warning when one clashes with a game key. | settings.md:363-366 | #1166, #1207 |
| Input | One shared key map. | `src/Metaphor.Core/Input/KeyPress.cs:15-22` | #722 |
| Field | Auto-walk itself (K1 is its keyboard path). | `src/Metaphor.Features.Field/AutoWalk.cs` | #184 |

### Checked and covered

- **Skip? menu from the keyboard:** Escape opened it once in a logged session
  ([`skip-menu-open-ui-sound.md`](skip-menu-open-ui-sound.md), lines 35-38), and after keyboard input the mod says
  Space to skip and Escape to keep watching (`src/Metaphor.Features.Menus/SkipSceneQuestion.cs:143-144`). #809's
  closing comment reports a by-ear pass on the keyboard; no saved source holds it, so the pass is
  `[NEEDS VERIFICATION]`.
- **Name entry:** the keyboard types into the game directly; the pad's injected Enter (#1106) and on-screen keyboard
  (#870) are for controller players and leave keyboard input alone (`src/Metaphor.Core/Input/NameEntryEnter.cs:4-11`).
- **F2, first-launch setup, F1 and F8:** each has a key and uses the arrows, `Enter`, `Escape`, `Shift`, `Page Up` and
  `Page Down` (keys-and-speech.md:44-91).
- **Pad-only conveniences:** the `LB` tap for Tactics, the `R3` hold for the command wheel and the `LS` hold for status
  each have a keyboard route: the game's `Tab` ([`battle-key-bindings-2026-11-22.md`](../raw-sources/battle-key-bindings-2026-11-22.md)),
  the mod's `C` (keys-and-speech.md:43) and `B` (settings.md:393-394).
- **Battle keys:** the mod's battle keys `K J L M I C B` are none of the twelve battle keys recorded. The menu controls
  hide the details key and the reader key (`F` and `T` by default, keys-and-speech.md:25, :37) while a screen shown
  outside the menus, such as battle's skill list, is open (`src/Metaphor.Features.Menus/MenuControls.cs:51-57`); in
  battle `F` is Wield Arms and `T` Analyse, so whether either matters on those lists is `[NEEDS VERIFICATION]`. Whether
  the Common sub-tab binds any of the mod's keys in battle is K2.
- **Sticky, Toggle and Filter Keys:** the game turns off only their shortcuts, and a feature the player turned on stays
  on (#821, closed; [`game-turns-off-accessibility-shortcut-keys-static.md`](game-turns-off-accessibility-shortcut-keys-static.md)).

## Steps

1. On `main` at `25c875a5`, listed every binding in `docs/players/reference/settings.md` (Keys) and
   `keys-and-speech.md`, and paired each pad binding with its key.
2. Searched `src/` for code that reads the pad's state or the input device rather than a binding:
   `grep -rn "InputDevice\.\(Controller\|Keyboard\)" src`, then the sticks (`IStickControls`) and `Keys(` returning its
   input unchanged.
3. Searched `docs/findings/` and `docs/raw-sources/` for "keyboard" for recorded game bindings and keyboard checks.
4. Checked each gap against `gh issue list --state open --limit 300` and the issues named in #1307 (#809, #1106,
   #1229, #870).
