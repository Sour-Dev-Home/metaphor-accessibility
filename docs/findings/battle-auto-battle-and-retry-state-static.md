# Auto Battle is a byte on the battle package's Gui, and a retry is a package flag that sends the battle into its Rewind phase

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; builds on
  [`battle-escape-pass-retry-signals-logged.md`](battle-escape-pass-retry-signals-logged.md),
  [`battle-start-and-turn-notice-layouts-static.md`](battle-start-and-turn-notice-layouts-static.md),
  [`battle-enemy-list-order-and-update-hook-static.md`](battle-enemy-list-order-and-update-hook-static.md) and
  [`battle-formation-row-draw-static.md`](battle-formation-row-draw-static.md)
- **Functions:**
  - BattlePackageUpdate | 0x21e1c0 | .ecode | Battle | hooked | The package's per-frame update; calls the Gui's frame with the Gui at package `+0x358`. | docs/findings/battle-enemy-list-order-and-update-hook-static.md; src/Metaphor.Hooks/BattleHooks.cs
  - unnamed, at 0x326720 | 0x326720 | .ecode | Battle | known only | The Gui's frame: clears Auto Battle after a stop request, and stops it on action 86 or 5 while it is on. | finding
  - unnamed, at 0x324b30 | 0x324b30 | .ecode | Battle | known only | Starts Auto Battle: sets Gui `+0x10`, plays sound 0x3c. | finding
  - unnamed, at 0x325e50 | 0x325e50 | .ecode | Battle | known only | Stops Auto Battle: sets Gui `+0x11`, plays sound 0x3d; also called by Victory, Annihilation and Interruption. | finding
  - unnamed, at 0xe98fe0 | 0xe98fe0 | .ecode | Battle | known only | Maps a battle shortcut action to a command: action 86 to 0xd, action 91 to 0xe. | finding
  - btl::phase::Fight::vf2 | 0x228160 | .ecode | Battle | known only | Moves to the Rewind phase when package `+0x250` bit `0x80` is set. | finding
  - btl::phase::Annihilation::vf2 | 0x227860 | .ecode | Battle | known only | After a wipe, either finalizes or sets bit `0x80` and moves to Rewind. | finding
  - btl::phase::Rewind::vf2 | 0x22bf10 | .ecode | Battle | known only | Applies the package's undo data, clears `+0x248` bit 0, then moves to Finalize. | finding
  - btl::phase::Rewind::vf1 | 0x250cf0 | .ecode | Battle | known only | Returns the phase's id, 0x13. | finding
  - unnamed, at 0x1d66a0 | 0x1d66a0 | .ecode | Battle | known only | Sets package `+0x250` bit `0x80`; referenced as data from 0x1bbe70 and 0x162f20. | finding
  - BTL_RewindComfirm::vf41 | 0xd88510 | .ecode | Battle | known only | The Retry prompt's choice: on Yes (cursor 0) calls the choice's slot 50, otherwise closes it. | finding

For #257 and #262. Auto Battle's on/off state is the byte at `+0x10` of the battle package's `btl::Gui` (the pointer
at package `+0x358`), which the package hook can read each frame. Bit `0x80` of the package's flag word at `+0x250` sends the
Fight phase into `btl::phase::Rewind`, which applies the package's undo data and finalizes; a wiped party's retry sets
it, and that the Retry key's Yes sets it too is a lead `[NEEDS VERIFICATION]`. The player-turn count is at package
`+0x2d8`. Where Auto Battle keeps its tactic, and what the player-turn count reads after a
retry, aren't traced.

## Evidence

- **The input actions.** `ACTION_AUTO_BATTLE` (`.udata` `0x181e418`) and `ACTION_RETRY` (`0x181e470`) are read only by
  `0x24150`, which fills a name table at a 0x18 stride; `BoundKeys` already has them as actions 86 and 91
  ([key log](../raw-sources/action-default-keys-by-log-2026-12-01c.md)). The input test `0x7ae520(&action, &kind,
  0xffff)` is called with 0x56 (86) at `0x32677f` and `0xe99563`, and with 0x5b (91) at `0xe995bf`. In `0xe98fe0`, with
  its mode `+0x4c` equal to 1, action 86 returns command 0xd and action 91 command 0xe.
- **The Gui.** Package `+0x358` holds the raw `btl::Gui` pointer: `0x21af10` stores the object field of a
  `gfw::SmartPointer<btl::Gui>` there, and `BattlePackageUpdate` loads `RCX` from `[R15+0x358]`, skips the call when it
  is null, and calls `0x326720` with it and the package (`MOV RDX,R15` with `R15` the package, then
  `CALL 0x140326720`, at `0x21e24f` to `0x21e263`); `0x326720` reads `+0x10` on that pointer directly. Gui `+0x8` is the package (`0x325ec0` reads the package's `+0x250` through it).
- **Start.** `0x324b30` returns at once if Gui `+0x10` is set; otherwise it sets up the package's `btl::AIManager`
  (`+0x360`), sets `+0x10` to 1 and plays sound 0x3c. Its callers are `0x1353d0` and `0x32d370`. High: one write.
- **Stop.** `0x325e50` sets `+0x11` to 1 and plays sound 0x3d. On the next frame `0x326720` sees `+0x11` and writes the
  word at `+0x10` to 0, clearing both. While `+0x10` is set, `0x326720` calls the stop on action 86 or action 5. Victory,
  Annihilation and Interruption's `vf1` and the tutorial popup `0x326630` (when `+0x10` is set) call it too. That action
  5 is B is `[NEEDS VERIFICATION]`.
- **The animations.** `SpriteStudioManager::vf1` names entries 2397 to 2400 `parts_autostop/` `Setup`, `in`, `loop`,
  `out` (stores at `+0x4a08` to `+0x4a20`, by the formula in the formation note). Entry 2396 logged 378 times with
  `ClassLineLayout@Main@panel@command`, none of 2397 to 2400: no logged fight used Auto Battle. Which layout plays them
  isn't found (no `mov edx` of 0x95e; the 0x960 ones are other code).
- **Retry flag.** `Fight::vf2` moves to `Rewind` when package `+0x250` bit `0x80` is set (`0x228cd8`).
  `Annihilation::vf2` sets the bit and moves to `Rewind` when its byte `+0x29` is set, and otherwise finalizes: a wiped
  party's retry takes the same path. `0x1d66a0` sets the bit too (`OR [R15+0x250],0x80` at `0x1d9849`); it is reached
  only as data, so who calls it is `[NEEDS VERIFICATION]`. No `AND` that clears bit `0x80` was among the 500 first
  `+0x250` operands.
- **Rewind.** `Rewind::vf2` calls `0x213010` with the package, which hands the undo data at `+0x228` to `+0x240`
  (`btl::Undo::Data`) to `0x266250`; that restores units through the `G` getters. Then it clears `+0x248` bit 0 and moves
  to `Finalize`. Whether the restore touches `+0x2d8` isn't shown: no write to it in `0x266250`.
- **Turns.** `+0x2d8` gets one added in `Beginning::vf2` on the player's side and in `Participate::vf20` (`INC` at
  `0x2280bd` and `0x1ad94e`). Whether `Participate::vf20`'s add is a turn is `[NEEDS VERIFICATION]`.
- **The Retry prompt.** `BTL_RewindComfirm::vf41` reads its `ID` parameter; when it is neither -1 nor 1 it calls slot 11
  (`ChoiceGetCursor`) and on 0 calls slot 50 (`0xd482c0`, shared), else closes through slot 49. How slot 50 reaches the
  flag isn't traced.

So, statically: Auto Battle on/off and the retry flag are direct reads; the turn a retry goes back to is a lead. The
mod's lines are testing until a live battle checks them:

1. Auto Battle (`battleAutoBattle`): in a battle, press the Auto Battle key (3, or R3): hear "Auto battle on". Press B:
   hear "Auto battle off". Start it again and win: "Auto battle off" before the results.
2. Retry (`battleRetry`): on turn 2 or later, press Retry (1, or L3), choose Yes: hear "Retried to turn n" when the turn
   begins, then the turn line. The Debug log's `RetryLine` lines give each change of the flags and the count; check
   that n is the turn the screen shows. Retry a second time in the same battle: if nothing is said and the log shows
   the flag still set, nothing clears it and a retry needs another signal. Retry after a wiped party too.

## Steps

Ghidra 12.2 shared project (`pwsh scripts/dev/ghidra.ps1 batch <file>`), JDK 25.0.5+8, build above, 2026-12-09. Nothing in
`.text1`, `.xcode` or `.xtext` was decompiled.

1. Strings: `grep -a -b -o -E "ACTION_[A-Z_]+|parts_autostop[a-z/]*"` over the exe; in `.udata` the RVA is the file
   offset plus `0x1200`. `global 0x181e418`, `global 0x181e470`, `global 0x2218750` to `0x2218798`.
2. `vtable` of `app::ui::ope::BTL_RewindComfirm` and `btl::phase::Rewind`; `global 0x17db688` (the Rewind vtable: its
   users are `Fight::vf2` and `Annihilation::vf2`); `decompile` `0x2227c0`, `0x250cf0`, `0x22bf10`, `0xd88510`,
   `0x228160`, `0x227860`, `0x213010`, `0x266250`.
3. `offset 0x2d8`, `offset 0x250` (looking for `OR ...,0x80` and `TEST ...,0x80`), `callers 0x1d66a0`.
4. Calls to `0x7ae520`: in `.text` and `.ecode` only, each `E8` call whose target is `0x7ae520` with the 32-bit value
   0x56 or 0x5b in the 48 bytes before it. `decompile 0x32677f`, `0xe99563`, `0xd89dc0` (the 0x5a check, as a control).
5. `callers 0x326720`, `decompile 0x325e50`, `callers 0x325e50`, `disasm 0x21e1c0`, `decompile 0x326630`,
   `decompile 0x325ec0`, `0x21af10`.
6. The start: `C6 4x 10 01` (`mov byte [reg+0x10],1`) in `0x320000` to `0x330000` of `.ecode` (found at `0x324c12`),
   then `decompile 0x324c12`, `callers 0x324c12`, `decompile 0x3264c0`.
7. Animation names: entry `(k + 0xe0) / 8` for the store at `[RBP+k]` in `SpriteStudioManager::vf1`; the Debug
   `ui-anim` records of the local session logs, searched for `anim=2396` to `anim=2400`.
