# Key Configuration's controller bits are the pad mask, all 16 by ear; -3 is the right stick (#589)

- **Source:** the maintainer's by-ear session of 2026-12-01 (Debug build of main `7b8e0dda`, Xbox pad, PR #1222's
  Controller cell speech), written up in the comments of 2026-12-01 on issue #589. The comments hold game text, so only
  the bits, the buttons and the values are kept here.
- **Saved:** 2026-12-01.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Finding

Every bit of a Controller cell's value, pinned by ear by comparing what the mod said with the button the screen drew:

| Bit | Button | Bit | Button |
| --- | --- | --- | --- |
| `0x0001` | View | `0x0100` | LT |
| `0x0002` | L3 | `0x0200` | RT |
| `0x0004` | R3 | `0x0400` | LB |
| `0x0008` | Menu | `0x0800` | RB |
| `0x0010` | D-pad Up | `0x1000` | Y |
| `0x0020` | D-pad Right | `0x2000` | B |
| `0x0040` | D-pad Down | `0x4000` | A |
| `0x0080` | D-pad Left | `0x8000` | X |

A combination is the bits or-ed together (shown as "LB and X").

The value **-3** (`0xfffffffd`) is the right stick: it is on every camera rotation cell, and the screen shows the
right-stick icon. Other negative values (for example -2 on keyboard-only cells) are sentinels whose meaning is unknown
`[NEEDS VERIFICATION]`; they are not bits.
