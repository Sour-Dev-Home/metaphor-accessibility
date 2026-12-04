---
status: accepted
---

# Input injection only translates the player's own press

Decided by the maintainer in a grilling on 2026-11-29, for
[#1106](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1106) (name entry by pad: A becomes Enter).

The mod may send a key to the game only to translate a press the player has just made. It never starts a press on its
own, and it is single-player only (AGENTS.md rule 5).

Each allowed case is a row in this table; a new case is added by editing the table, in a reviewed change.

| Screen | From button | To key | Path | Setting | Issue |
| --- | --- | --- | --- | --- | --- |
| Name entry | A | Enter | `KeyboardRead`: mask bit `0x400` and code `0x0D`, held over 22 reads as a real press is ([finding](../findings/name-entry-enter-keyboard-read-logged.md), [held](../findings/name-entry-enter-held-over-reads.md)) | `nameEntryPadEnter` (testing) | [#1106](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1106) |
| Name entry, typing step, the mod's on-screen keyboard open | A (the key's character, or the ready name: Backspace for each character in the box, its letters, then Enter), B (Backspace), Start or Done (Enter) | Character messages | `PostMessageW` of `WM_CHAR` (letters, digits, space, `-`, `'`, `.`, 8, 0x0D only) to the game window `GameWindowProcHook` last ran for, posted only after that hook went live on a build it names, while the screen updated within 250 ms, and never while the settings menu keeps the keys ([finding](../findings/name-entry-enter-is-a-window-character.md)) | `nameEntryKeyboard` (testing) | [#870](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/870) |
| Field, auto-walk on, no pad read made for 500 ms | The walk key (H), until any other key, the beep ending, or leaving free roam or the map | The movement keys toward the beep (W, A, S, D unless set; one or two) | `KeyboardRead`: codes added to the key list of a made, unblocked read, never past six, none while the player holds one (`InputFrame`, `AutoWalk`); that the field walks on them is `[NEEDS VERIFICATION]` | `keyboardWalk` (testing) | [#1502](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1502) |

The injection lives in the hook layer, behind the build check (architecture rules 6 and 8 in
[coding standards](../coding-standards.md)), and so inside the security-review scope.

## Considered options

- **Inject freely when a feature wants to:** a mod that presses keys by itself can act for the player without their
  knowledge.
- **No injection at all:** a controller-only player cannot confirm name entry (#1106).

## Consequences

Every new case is a table edit plus a security review. Tests cover each row and that nothing is sent without a
player press.
