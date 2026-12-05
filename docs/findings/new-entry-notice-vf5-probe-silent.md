# The reward stack opens at the first desert notice, but its request handler `UUIC_Field_Reward::vf5` never runs

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
- **Sources:** none, see Steps; follows [`new-entry-notice-reward-stack-lead-static.md`](new-entry-notice-reward-stack-lead-static.md)
- **Functions:**
  - FieldRewardBgLayout::vf20 | 0xc7d480 | .ecode | Field | known only | Opens the reward stack's background part with animation `0xc40` (3136) through the wrapper `0xa6ffd0`, which the Release layout hook sees. | finding
  - FieldRewardLayout::vf20 | 0xc7d4d0 | .ecode | Field | known only | Opens the stack: a layout looked up by id `0xc4`, then the slot-20 opens of the objects at its own `+0x30`, `+0x22580` and `+0x2c350`; that `+0x30` is the background part failed live (2026-12-05, see Evidence). | finding; docs/findings/new-entry-notice-reward-stack-lead-static.md
  - app::dat::Memorandom::vf0 | 0x3c3a00 | .ecode | Field | known only | Loads `COMMON/ui/Memorandum/BookIDTable` and `BookOpen` tables; the class holds Memorandum data tables, not which entry is new. | finding

For #544. **The `UUIC_Field_Reward::vf5` lead is ruled out; the notice's text source is still unknown.** In two Debug
sessions the probe on `0xfcb860` (PR #1242) installed and never logged a call, while the reward stack opened 32 times,
the first time about 2 s after the first desert area loaded, where the "New: Memorandum" notice shows. So the stack
is still the likely notice, but its requests don't come through slot 5. Next: a Debug probe that reads the strings
held in the stack as it opens (`RewardStackProbe`, #544).

## Evidence

- **The probe never ran.** Session 2026-12-04c run1 and run2 (maintainer's local logs, grep only; not committed):
  each logs `hooks: hook FieldRewardRequestListener installed at module offset 0xfcb860`, and neither has a
  `ui-probe` record.
- **The stack did open.** The same logs have `ui-anim class=FieldRewardBgLayout@ui@app … anim=3136` 6 times in run1
  and 26 in run2. In run2 the first is at 288675 ms, after the desert area `f_0150_001` loaded (its objective record at
  286874 ms) and a fade (`DesignFadeLayout` anim 936 at 287996 ms). That matches the 2026-11-22 by-ear note on #544:
  the first Memorandum notice shows for about 3 s on arriving in the desert. No `resolve` record of a Memorandum serial
  comes with it.
- **Why 3136 means the stack opened.** `FieldRewardBgLayout::vf20` starts animation `0xc40` (3136), and
  `FieldRewardLayout::vf20` calls the slot-20 open of its part at `+0x30`, the only part whose open reaches the shared
  wrapper. So the background part sits at the stack's `+0x30` `[NEEDS VERIFICATION]`: the probe checks the class at
  that address before reading.
- **The `+0x30` guess failed, and 3136 is the field's layouts opening.** Session 2026-12-05 (maintainer's local
  logs, grep only): all nine `RewardStackProbe` records say `class=? (not the reward stack)` at the part's `-0x30`, so
  it never scanned. Each 3136 comes in the same millisecond as `FieldPlayerInfoLayout`, `FieldDateLayout` and
  `FieldMapLayout` opening, so the stack opens with the field, not with a notice; one scan at the open and one a second
  later can miss a notice shown after. The F8 mark of that session (834524 ms) was on the quick menu's Memorandum
  screen (`GlossaryListChoice`, positions only, as in #1087), not on a notice. The probe now looks back
  `0x34000` bytes (what it reads) from the part for the stack's vtable (`0x21a8600`, Ghidra `vtable app::ui::FieldRewardLayout`) and
  scans 11 times a second apart, logging only changed strings. The part's constructor (`0xc79400`) is called only from
  unanalysed code (`0x14c8e73c`), so where the part sits stays `[NEEDS VERIFICATION]`.
- **Memorandom holds tables.** `app::dat::Memorandom`'s four slots load and free two tables
  (`COMMON/ui/Memorandum/BookIDTable` and `…/BookOpen`); none tracks a new entry. No script function the game registers
  names a Memorandum (1523 `register` records in run2, grep for `memo`).
- **Strings are MSVC strings.** `Memorandom::vf0` builds its path strings with size `0x24` and capacity `0x2f` beside a
  pointer, the MSVC `std::string` layout the probe looks for.

## Steps

1. `grep -c` over both runs' `message-log.txt` for `ui-probe`, `FieldRewardBgLayout` and
   `FieldRewardRequestListener installed`; `awk` on the time column for 284000–292000 ms in run2.
2. Ghidra 12.2 project of this build (`scripts/dev/ghidra.ps1 batch`): `vtable` of `app::ui::FieldRewardBgLayout`,
   `app::ui::FieldRewardLayout`, `app::ui::layout::field::reward::StackLine`, `…::Statck`, `…::Fix`,
   `app::ui::UUIC_Field_Reward` and `0x17e7190`; `decompile` of `0xc7d480`, `0xc7d4d0`, `0xc7d9d0`, `0xc7d760` and
   `0x3c3a00`–`0x3c3d60`. `Statck::vf20` (`0xc7daf0`) is a jump into `.text1`, not followed.

## Live-session checklist

Debug build, any session (the probe needs no opt-in):

1. New game to the first desert "New: Memorandum" notice; F8 the moment the pop-up shows in the field. The quick
   menu's Memorandum screen is a different screen (#1087); a mark there doesn't test this probe.
2. Pick up one item; F8 when the small left box appears.
3. At each mark, grep `ui-probe class=FieldRewardBgLayout` for the search (`stack=… part=+0x…`, or `no … vtable`, or
   `not the reward stack`), then `ui-probe class=FieldRewardLayout` for `scan=0` to `scan=10`. A text record with the
   entry title, or a `New` line, in a scan just before the mark gives its offset in the stack: the build reads that
   string. `no … vtable` means the stack isn't before the part (it may hold a pointer to it instead). `stack gone`
   means the stack's class changed mid-scan. `changed=0` in every scan means no MSVC string in the
   stack's own bytes changed; the text may be behind a pointer, which the probe doesn't follow. `(capped)` means more
   strings than it logs.
