# Key Configuration: device tab names, the rebind prompt's fetches and the cursor while waiting, from the combined session (#564, #589)

- **Source:** the mod's `message-log.txt` from the maintainer's combined session on 2026-11-21 at 18.43 (Debug mod build
  of ten PRs on main, NVDA), the log [`key-config-actions-session-2026-11-21.md`](key-config-actions-session-2026-11-21.md)
  re-read. Re-read on 2026-11-30 with grep and awk (Git for Windows). The log holds game text, so it stays local; only
  labels, serials, fields, button masks, manager addresses and line numbers are kept, plus three labels' one-word texts,
  quoted to name them. Line numbers are the log's own.
- **Saved:** 2026-11-30.
- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018).

## Steps

1. `grep -o 'label=System_mid_subject_name_key_PC_1[567] text="[^"]*"' | sort | uniq -c`.
2. `grep -o 'label=System_message_PC_[0-9]*' | sort | uniq -c`, then for each `serial=11806` record the last `input`,
   `cursor`, `select-window` or `selected` record in the 400 lines before it, and the next two `cursor`,
   `select-window`, `keyconfig-state` or non-zero `input` records in the 3000 lines after it.
3. awk over the `cursor` records on `ConfigMenuChoiceKeyConfig@ope@ui@app`: each change of `mgr=` or `count=`.
4. `awk` over lines 249300–249740, record kinds only.

## Device tab labels

Each resolved 18 times, always together: `System_mid_subject_name_key_PC_15` "Keyboard", `_16` "Mouse", `_17`
"Controller".

## The rebind prompt

- The only `System_message_PC_*` prompt label resolved on the page is `System_message_PC_39`, serial 11806 (`0x2e1e`),
  five times. No `_20`, `_21`, `_25`–`_27` or `_38` resolve: every rebind in this run was on the controller tab.
- Three follow an A press (`input pad0 buttons=0x4000`) on the page by about 20 lines: 249327 (press 249306), 254789
  (254768), 262004 (261983).
- Two follow a `selected id=0` (a yes/no dialog closing) by about 20 lines, before the page's next `cursor` record:
  253034 (`selected` 253013, `cursor` 253059) and 258499 (258478, 258524).
- 249306–249737: after the A press, the page re-resolves its action, sub-tab and device tab labels, then `_39`; then
  only `pane`, `cue` and `input` records until a pad press `0x0800` (249727) and `select-window kind=1
  prompt="System_message_PC_40"` (249728), then the dialog's `cursor` (249737, `YesNoChoiceSample@ope@ui@app`). No
  `cursor`, `grid` or `keyconfig-state` record on the page comes between the prompt and the dialog.
- After a rebind ends, the page's next `cursor` record is `cmd=0x1`, 6 to 14 ms later: 253059 (after the dialog's
  `selected id=0`), 262395 (after an A press at 262370 while waiting).

## The page's fields at `+0x900`

From the `keyconfig-state` records (`bytes=` from `+0x900`): the dword at `+0x918` reads `0x00e00001` before the
first rebind (246784–247524) and `0xffffffff` after it (253061 on). The byte at `+0x908` reads `0x7f` before and `0x00`
after.

## The cursor manager across sub-tabs

One manager per visit, kept across every sub-tab switch: `mgr=0x640e5b60` while `count=` runs 23, 3, 14, 12, 23, 3,
14, 12, 14, 3, 23 (first visit), then `0x414f7490` for 23, 3, 14, 12 (a later visit).
