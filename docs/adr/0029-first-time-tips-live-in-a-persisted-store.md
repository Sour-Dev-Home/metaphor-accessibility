---
status: accepted
---

# First-time tips live in a persisted store

Decided by the maintainer in a grilling on 2026-11-29, for
[#1109](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1109) and
[#1099](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1099).

A "tips heard" list sits in the settings file, beside `welcomed`.

- A tip is one queued, non-interrupting sentence, said after its trigger.
- It is marked heard only once it has been spoken in full.
- A replay row in the settings menu clears the list, so every tip plays again.
- It replaces the every-open keys line ([#1029](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1029)).

## Considered options

- **Keep the every-open keys line:** it repeats for players who already know it.
- **A separate tips file:** a second file to load, migrate and reset, for one list.

## Consequences

The settings file gains a list, so its loader and snapshot handle it. A tip cut off by the player's own input is said
again next time.
