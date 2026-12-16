---
status: accepted
---

# Hooks in `.text1` stay opt-in in every build

Amended on 2026-12-09 by [ADR 0034](0034-one-build-with-a-hidden-dev-mode.md): `DevOnly` means dev mode, not a Debug
build. The rule is unchanged.

Amended on 2026-12-16 by [ADR 0036](0036-a-dev-jump-needs-one-call-that-runs-protected-code.md): in dev mode only, the
mod may call one `.ecode` function, `0x522510`, that itself runs `.text1` code. That call and nothing else.

Decided by the maintainer after spike session 1 (2026-11-16) and confirmed on 2026-11-17 (#206): a hook on a function in
the exe's `.text1` section is opt-in (`OptInFile`) or development-only (`DevOnly`) in every build, and is
dropped rather than worked around if the protection ever reacts to a detour there. Most of our signatures match in `.ecode`;
the dialogue window's script functions reach their bodies in `.text1` through `jmp` stubs
(`docs/raw-sources/msg-window-functions-2026-11-16.md`). The game uses Denuvo, whose EULA clause makes tampering with it
a material breach
([`eula-and-mod-stance-2026-11-16.md`](../raw-sources/eula-and-mod-stance-2026-11-16.md), section 18), and ground rule 5
forbids circumventing it. Hooks there have run whole sessions with no reaction
(`docs/raw-sources/spike-session-1-2026-11-16.md`), but a player should never meet that risk by default. What `.text1`
holds and why its code doesn't decode is [NEEDS VERIFICATION].

Each entry in `hook-signatures.json` names its `section`, read from the exe's section table
(`docs/raw-sources/hook-signature-sections-2026-11-17.md`), and architecture rule 15 fails a `.text1` hook with neither
flag. The rule was only in a note, so #153's always-on dialogue window hooks slipped past review (#167).

## Considered options

- **Ship `.text1` hooks on in Release once a session shows no reaction.** One quiet session says nothing about a later
  patch, and a crash lands on a player who didn't choose it.
- **Keep the rule in review notes only.** #153 shows it fails.

## Consequences

A feature needing a `.text1` function finds another default route: the dialogue window moves to a read-only flag
(#232). A function only called through `Calls` (`sq_getstring`) isn't patched, so the rule skips it.
