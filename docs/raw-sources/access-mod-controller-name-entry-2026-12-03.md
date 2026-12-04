# Name entry on a controller in other screen-reader access mods: Arcana, Stardew Access, and what others say

- **Source:** each project's own repository on GitHub, read with `gh api` on 2026-12-03 at the commits named below;
  for projects whose licence isn't GPL-3.0-compatible, only their published text (README, release notes), never their
  code.
- **Saved:** 2026-12-03
- **Game build:** none; these mods are for Persona 3 Reload, Stardew Valley, Pokémon and Persona 5 Royal, not
  Metaphor: ReFantazio. Only design carries over.
- **Not reached / limits:** no thread on forum.audiogames.net about typing on a controller turned up in three searches,
  so no player forum is quoted here. How each mod's keyboard feels to its players isn't recorded anywhere read. Text
  from the repositories was treated as data.

## 1. Arcana (Persona 3 Reload), release v0.6.0

ChipsAhoiMcCoy, <https://github.com/ChipsAhoiMcCoy/arcana>, **Zlib** (GPL-3.0-compatible, so its code was read),
tag `v0.6.0`, commit `73db80228f283ae34d6d0764dc430e189a806e74`, released 2026-11-24. Files read:
`src/core/virtual_keyboard.h`, `src/core/virtual_keyboard.cpp`, `src/screens/name_entry.cpp`,
`src/core/strings.h`, `src/core/text_field.h`. Paraphrased; no code copied.

Release notes: "the contract can be filled in on a controller, with the mod's own on-screen keyboard, read key by key.
Steam's controller keyboard (Big Picture, Steam Deck), which a screen reader cannot read, is never used."

**Layout** (`virtual_keyboard.cpp`): a QWERTY grid of five rows: `1234567890`, `qwertyuiop`, `asdfghjkl`,
`zxcvbnm-'.`, then an action row of four word keys: Space, Capitals, Erase, Done. The cursor starts on `q` (row 2),
capitals off.

**Moving** (`move`): the D-pad. Edges don't wrap; at an edge the first press says the key again, a held D-pad's repeats
stay quiet. Up and down keep the column (or the row's last key when shorter); into and out of the action row, the same
part of the row.

**What's said** (`strings.h`, `text_field.h`):

- Across a row: the key and its place, "w, 2 of 10".
- Up or down: the key and its row, "a, row 3".
- A letter as itself; a capital as "capital Q"; "space", "dash", "apostrophe", "period"; the action keys by their
  names ("Capitals", "Erase", "Done"). No phonetic alphabet.
- Capitals toggled: "Capitals on" / "Capitals off".
- The typed character is echoed by the mod's text-field reader, which reads the game's own box.

**Buttons** (`name_entry.cpp`, `keyboard_pad`): A types the key under the cursor (or runs the action key); B erases the
last character, and with the box empty commits it empty (the keyboard closes, the name stays blank); Y toggles
capitals; X reads the name so far ("blank" when empty) and the cursor's key and place; Start commits. Every move plays
the game's own cursor sound, a typed key its decide sound, an erase its cancel sound, capitals its page-turn sound.

**Automatic capitals** (`activate`): a letter typed at the start of the box, or after a space or a dash, is a capital,
as is every letter with capitals on.

**How text reaches the game** (`name_entry.cpp` header comment): opening a field first asks Steam for its gamepad
keyboard (`ShowGamepadTextInput`); the mod answers that request as the no-Steam path does, so the game's own text box
always opens and the mod's keyboard takes the pad. A typed key sets the box's text through the engine's own setter;
Done or Start injects one Enter, the box's own commit. The keyboard takes the pad only when a pad is in use as the
field opens, or on a pad press while it's open.

## 2. Stardew Access (Stardew Valley)

khanshoaib3, <https://github.com/khanshoaib3/stardew-access>, **GPL-3.0**, branch `development` at commit
`c3568b659783975cd25f2385853a48ec15911e9c`. Files read: `stardew-access/Patches/OtherMenuPatches/TextEntryMenuPatch.cs`,
`stardew-access/Patches/OtherMenuPatches/NamingMenuPatch.cs`.

- Stardew Valley has its own controller keyboard (`TextEntryMenu`). The mod doesn't replace it: it labels each key with
  its character for the screen reader as the game lays the letters out (`ShowKeyboard`), and names the game's
  Backspace, Space, OK, upper-case toggle and symbols toggle buttons.
- The game's naming menu (`NamingMenu`) reads the text box's contents when it changes, and names its Done button and
  its **random-name button** (`menu-naming-random_button`): the game itself offers a random name there.

## 3. pokemon-access (Pokémon on emulators)

nuive, <https://github.com/nuive/pokemon-access>, **no licence file** (GitHub reports none), so only its README was
read, 2026-12-03. Its keys include "shift k - rename current item" and "shift M - rename current map": renaming the
mod's own labels from the PC keyboard. It says nothing about the games' naming screens.

## 4. Unseen Desire (Persona 5 Royal)

Haru, GPL-3.0, source on request; the repository's clean-room notes are
[`unseen-desire-0.1.7-2026-11-17.md`](unseen-desire-0.1.7-2026-11-17.md),
[`unseen-desire-0.1.8-2026-11-25.md`](unseen-desire-0.1.8-2026-11-25.md) and
[`unseen-desire-0.1.9-2026-11-28.md`](unseen-desire-0.1.9-2026-11-28.md). None of the three release texts mentions
name entry, an on-screen keyboard or typing on a controller (searched for "name entry", "keyboard", "text").
