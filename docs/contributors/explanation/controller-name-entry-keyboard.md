# Typing a name on a controller: what blind players meet elsewhere, and a design for the mod's keyboard

The maintainer brought #870 into v0.1.0 on 2026-12-03: the name screen won't take an empty name, has no default, and
outside Big Picture a pad alone can't type ([#1106](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1106),
spike PR #1441, [finding](../../findings/name-entry-enter-is-a-window-character.md)). So a controller-only blind player
needs the mod's own on-screen keyboard to start the game. This page gathers how blind players already type with a
controller, compares the patterns, and recommends a design for the maintainer to grill. It changes no code.

Sources, all saved with their headers:

- [`controller-text-entry-platforms-2026-12-03.md`](../../raw-sources/controller-text-entry-platforms-2026-12-03.md):
  Nintendo, PlayStation, Windows, the Xbox Accessibility Guidelines (XAG), Valve, Blizzard.
- [`access-mod-controller-name-entry-2026-12-03.md`](../../raw-sources/access-mod-controller-name-entry-2026-12-03.md):
  Arcana's keyboard (code read, Zlib), Stardew Access (code read, GPL-3.0), pokemon-access and Unseen Desire (text
  only).
- [`steamworks-gamepad-text-input-2026-12-03.md`](../../raw-sources/steamworks-gamepad-text-input-2026-12-03.md): how
  Steam's keyboard opens.

## What the research found

**The platforms' pages don't say what their screen readers say on the keyboard.** Every console types with a grid
keyboard walked by the D-pad: the Switch 2 page says to "navigate the keyboard using the Joy-Con 2 controllers" and
"press the A Button to enter each character", and its text-to-speech announces "the cursor's position"; Windows'
gamepad layout has "X button for backspace, Y button for spacebar" and keys "vertically aligned for better controller
navigation"; Sea of Thieves and Gears 5 open the Xbox system keyboard for text chat (XAG 119). None of the pages read
describes, key by key, what Narrator, the PS5 screen reader or the Switch 2's text-to-speech says there; the Xbox
Narrator page didn't load for the fetch tool. So the speech for each key is `[NEEDS VERIFICATION]` on every console,
best settled by a blind console player's account rather than more searching.

**Steam's keyboard is no help on Windows.** Valve's screen reader is for SteamOS (the June 2025 beta post names Big
Picture and SteamOS for the accessibility options; which of them has the screen reader isn't on the pages read), and
Arcana's release notes say Steam's controller keyboard "a screen reader cannot read". Metaphor asks Steam for that
keyboard only in Big Picture ([finding](../../findings/name-entry-enter-is-a-window-character.md)), and asking players
to start the game in Big Picture is a setup step the maintainer has chosen against (#1106, 2026-12-03).

**Arcana is the closest precedent, and it chose a grid.** Arcana, a screen-reader mod for another Atlus game, shipped
its own keyboard for the name screen in v0.6.0 (2026-11-24): a QWERTY grid with digits on top, three letter rows with
`- ' .`, and an action row (Space, Capitals, Erase, Done). It says "w, 2 of 10" across a row and "a, row 3" up or down,
which is the XAG 106 table pattern (column or row number with the cell). Edges don't wrap; letters are said as
themselves, capitals as "capital Q", never a phonetic word. A types, B erases, Y toggles capitals, X reads the name and
the key, Start commits; each move plays the game's own cursor sound. A letter at the start of the name, or after a
space or a dash, is a capital.

**Other access mods use the game's keyboard, not their own.** Stardew Access labels each key of Stardew Valley's own
controller keyboard and names its Backspace, Space, OK, capitals and symbols buttons; Stardew's naming menu also has a
random-name button, which the mod names. pokemon-access renames only its own labels from the PC keyboard, and
Unseen Desire's release texts say nothing about name entry.

**Default names are rare in what was read.** Of the games and mods above, only Stardew Valley's naming menu offers a
ready name (its random button). The Last of Us Part II has no name entry in its options list
([note](../../raw-sources/tlou2-accessibility-options-2026-11-21.md)); Diablo IV's accessibility article says nothing
on naming; the Forza Motorsport and Mortal Kombat 1 pages refused the fetch. Whether default names are common is
`[NEEDS VERIFICATION]`.

**No player forum was found.** Three searches found no AudioGames.net thread on typing with a controller. What blind
players prefer, a grid or a wheel, rests on the precedents above, not on players' own words.

## Comparison

| Where | Layout | Moving | Said per move | Type, delete, finish | Read back | Evidence |
| --- | --- | --- | --- | --- | --- | --- |
| Switch 2 system keyboard | Grid | Joy-Con 2 | "the cursor's position" (detail not given) | A per character; + confirms (with a USB keyboard) | Not given | Nintendo support |
| PS5 system keyboard | Not given | Not given | Not given | Not given | PS + R1 reads from the start (screen-wide) | PlayStation support |
| Xbox system keyboard | Grid | D-pad | Not given; Narrator page unread | Not given | Not given | XAG 119 (Sea of Thieves, Gears 5) |
| Windows gamepad layout | Grid, keys aligned in columns | D-pad | Nothing on Narrator | X backspace, Y space | Not given | Windows Insider Blog, 2024-10-18 |
| Steam's gamepad keyboard | Grid | D-pad | Not read by a screen reader on Windows (Arcana) | Steam's own | Steam's own | Steamworks, Arcana v0.6.0 |
| Arcana v0.6.0 | QWERTY grid, 5 rows, action row | D-pad, no wrap, quiet repeats at an edge | Key + "2 of 10" across, key + "row 3" down; "capital Q" | A type, B erase, Y capitals, Start done; auto capital at word start | X: name + key + place | Arcana code at `73db802` |
| Stardew Access | The game's own keyboard | The game's | Each key's character; named action buttons | The game's Backspace, Space, OK | Box read on change | Stardew Access code at `c3568b6` |
| Ours today, #970 (not wired) | Four groups (capitals, small, digits, symbols) | Left/right in a group (wraps), up/down between groups | The character; the group's name on a group change | Pick types, Delete deletes | R3 / Ctrl+R (#585) | `src/Metaphor.Features.Menus/NameEntryPicker.cs` |

**Grid against wheel.** A wheel (#970's groups) needs no layout knowledge, and wrapping keeps any letter within 13
presses of the last, though the average is about 6.5 per letter. A QWERTY grid is what every platform keyboard above
uses, so a player who has typed on a console, or on Arcana, already knows the map. From `q`, any letter is at most 9
moves away (row 2 is 10 wide), most fewer, but only if the player knows where the letter is. Without a source on
players' own preference, the deciding facts are that the grid matches every precedent and that Arcana's players are
the likeliest early users of this mod.

## Recommended design (to grill)

**When.** On either name screen's typing step (the screen's state 2,
[finding](../../findings/name-entry-enter-is-a-window-character.md)), when a pad press arrives, the mod's keyboard
takes the pad: the game gets no pad input while it's open. A PC keyboard keeps typing as today. On opening it says
once, after the screen's title: "On-screen keyboard. q, row 2. D-pad moves, A types, B deletes, X reads, Start
finishes." (hints once per screen, XAG 106).

**Layout.** Arcana's grid: `1234567890` / `qwertyuiop` / `asdfghjkl` / `zxcvbnm-'.` / Space, Capitals, Delete, Done.
Start on `q`. Which symbols the name box accepts is `[NEEDS VERIFICATION]` (#970); a refused one is dropped by the
game and isn't echoed.

**Controls.**

| Button | Does | Says |
| --- | --- | --- |
| D-pad | Moves; no wrap; holding repeats; at an edge the first press repeats the key, then silence | Across: "w, 2 of 10"; up/down: "a, row 3" |
| A | Types the key (or runs Space, Capitals, Delete, Done); a letter at the start or after a space or dash is a capital | The game box's echo, as today (`NameEntrySpeech`) |
| B | Deletes the last character; on an empty name does nothing | "deleted q" (today's echo); empty: "blank" |
| Y | Capitals on or off | "Capitals on" / "Capitals off" |
| X and R3 | Reads the name so far, then the key and its place | "Wil, w, 2 of 10, row 2"; empty: "blank" |
| Start (and Done) | Finishes typing | On an empty name: "Type a name first", nothing sent |

Sounds: the game's own cursor, decide and cancel sounds on move, type and delete, as Arcana does, if the mod can
play them `[NEEDS VERIFICATION]`. Letters are said as themselves (no phonetic words): no source found uses them, and the
screen reader's own character description is a fallback question below.

**Handing the name to the game (#1441).** The name screen's text handler `0x7e1f90` takes `WM_CHAR` at the game
window: a printable character appends, code 8 deletes the last, 0x0D commits
([finding](../../findings/name-entry-enter-is-a-window-character.md), game build 548ddc95, Steam 18330018). So the
keyboard sends exactly what a real keyboard's typing becomes: one `WM_CHAR` per A (the character), per B (8) and per
Start (0x0D), posted to the game window `GameWindowProcHook` already sees. The game stays the owner of the text: its
10-character limit ([name-entry-static](../../findings/name-entry-static.md)) and refusals apply, and today's echo and
read-back read the game's box. After Start, the confirm step (state 3) takes Enter from the keyboard read, which the
existing injection already does on A (#1106). Every post translates the player's own press on this one screen, so it
fits [ADR 0028](../../adr/0028-input-injection-only-translates-the-players-own-press.md) as a new row (`WM_CHAR`,
name entry's typing step), with a security review. One trap from the finding: `InputFrame.PassesWindowMessage` drops
character messages while the settings menu blocks keys (#754), so posts go out only when that block is off.

**The library.** Rework #970's `NameEntryPicker` into the grid (or keep both behind a setting, below); it stays a plain
library with tests, and Arcana's idea credit in `CREDITS.md` gains the grid layout when it ships.

## Questions for the maintainer

1. **Grid or wheel?** The QWERTY grid above (every precedent), #970's alphabetical groups, or both with a setting?
2. **A suggested name?** The game has none. Should Start on an empty name offer one (and which: is there an official
   protagonist name to use, `[NEEDS VERIFICATION]`), or only say "Type a name first"?
3. **B on an empty name:** nothing (above), or leave the keyboard as Arcana does, though the game refuses an empty
   name?
4. **Automatic capitals** at the start and after a space: keep, or type exactly what the key shows?
5. **Phonetic words** ("w, whiskey") on a second press of X, or never?
6. **Opening:** on any pad press during typing (above), or only when no PC keyboard key has been pressed on this screen?
