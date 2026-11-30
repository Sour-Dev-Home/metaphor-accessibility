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

The injection lives in the hook layer, behind the build check (architecture rules 6 and 8 in
[coding standards](../coding-standards.md)), and so inside the security-review scope.

## Considered options

- **Inject freely when a feature wants to:** a mod that presses keys by itself can act for the player without their
  knowledge.
- **No injection at all:** a controller-only player cannot confirm name entry (#1106).

## Consequences

Every new case is a table edit plus a security review. Tests cover each row and that nothing is sent without a
player press.
