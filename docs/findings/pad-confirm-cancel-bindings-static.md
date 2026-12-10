# The pad's Confirm and Cancel buttons are input actions 4 and 5's pad masks in the live binding map

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`action-default-pad-masks-by-log-2026-12-01c.md`](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md),
  [`action-default-keys-by-log-2026-12-01c.md`](../raw-sources/action-default-keys-by-log-2026-12-01c.md); builds on
  [`live-action-bindings-static.md`](live-action-bindings-static.md)
- **Functions:**
  - unnamed, at 0x7ae000 | 0x1407ae000 | .ecode | Settings | known only | Tests whether an input action is pressed: its live pad mask first, then its key, with Enter always taking action 4 and Escape action 5. | finding; docs/findings/live-action-bindings-static.md

For #1506. The game keeps the pad's bindings in the same live map as the keyboard's: each input action's node holds
its 16-bit pad mask at `+0x14`, beside the key at `+0x1c` (`live-action-bindings-static.md`). Confirm is input
action 4 (default A, `0x4000`) and Cancel input action 5 (default B, `0x2000`), so the button a player swapped them
to in Key Configuration's Controller tab is the pad mask of actions 4 and 5. The mod already reads that map for keys
(`BoundKeys`); the pad masks come from the same read.

## Evidence

- **Which actions.** The first Debug log line of 2026-12-01c lists action 4 on `0x4000` (A) and action 5 on `0x2000`
  (B) (`action-default-pad-masks-by-log-2026-12-01c.md`), the same two actions whose default keys are Space and C,
  Common's Confirm and Cancel (`action-default-keys-by-log-2026-12-01c.md`).
- **The press test reads the pad mask from the live map.** `0x7ae000(action, ...)` looks the action up in the live map
  (`0x142ee85d0`, through `0x7a9f00`), takes the node's 8 bytes at `+0x14` (pad mask and mouse) and 4 at `+0x1c`
  (key), and tests the pad mask first (`0x7b45b0` with mask `0xffff`; a stick sentinel of -3 or -2 reads another map
  at `0x142ee8590` instead). Only then does it test the key. So a remapped pad mask for action 4 or 5 is the button
  that action now takes.
- **No fixed pad fallback, but fixed keys.** After the bound key fails, the same function takes Enter (`0x0d`) for
  action 4 and Escape (`0x1b`) for action 5 whatever they are bound to. There is no such fallback for a pad button,
  so after a swap A no longer confirms where the game asks action 4.
- **Key Configuration writes it.** Its OK copies each row's staged binding, pad mask included, into the settings map
  and refreshes the live map (`0x7e8c10`, `live-action-bindings-static.md`); by log on 2026-12-01d, a pad remap of
  Lock On (LB to RB) showed in the live map as actions 48 and 73 trading masks (the same raw source).
- `[NEEDS VERIFICATION]`: that the Skip and Game Over questions take actions 4 and 5 rather than other actions on the
  same buttons (the keyboard side carries the same flag), and that swapping Confirm and Cancel on the pad leaves
  action 4 on B and 5 on A in one step, as the Lock On remap traded two actions. A by-ear check with the swap settles
  both.

## Steps

Ghidra 12.2, the shared project (`scripts/dev/ghidra.ps1`), on the build above: `decompile 0x7ae000`. The other
addresses are from `live-action-bindings-static.md`'s steps. The decompiled output stayed in the scratch folder
(rule 4).
