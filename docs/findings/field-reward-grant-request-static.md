# In code, a field defeat's rewards and a field pickup reach the reward queue through one `.ecode` grant whose request lists item IDs; no "New entry" notice does

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** none, see Steps; follows [`new-entry-notice-vf5-probe-silent.md`](new-entry-notice-vf5-probe-silent.md),
  [`field-kill-rewards-and-strike-battle-start-logged.md`](field-kill-rewards-and-strike-battle-start-logged.md) and
  [`battle-results-screen-numbers-static.md`](battle-results-screen-numbers-static.md)
- **Functions:**
  - FieldRewardGrant | 0xfcb8b0 | .ecode | Field | hooked | Takes a `0x80`-byte request of numbers and up to ten `{ item ID, count }` slots and pushes it to the common reward queue. | finding; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/UiComponentListeners.cs
  - unnamed, at 0x65f490 | 0x65f490 | .ecode | Field | known only | A field defeat's grant: fills the request from the enemy's unit and its drop list, then calls `0xfcb8b0`. | finding
  - unnamed, at 0x65ba70 | 0x65ba70 | .ecode | Field | known only | The request's constructor: zeroes `+0x00`–`+0x17`, sets the item array's vtable and count 10, zeroes the slots. | finding
  - unnamed, at 0x69df90 | 0x69df90 | .ecode | Field | known only | A field object's pickup grant (from `fldGmcObject::vf40`/`vf41` and a field script command): one item, no numbers. | finding
  - unnamed, at 0xf88790 | 0xf88790 | .ecode | Field | known only | Queues a reward for `UUIC_Common_Reward`, adds its money (`0x3b00f0`) and MAG (`0x3b00c0`), and updates each item's count. | finding

For #696 and #544. The field Result box's items most likely come from a request the hook can read in Release (that the
box shows exactly these is `[NEEDS VERIFICATION]` by ear): `0xfcb8b0`, an `.ecode`
function beside `UUIC_Field_Reward`'s slots, takes it from a field defeat, a strike's chance drop and a field pickup.
It holds item IDs and counts, no text: names come from the item tables. No analysed caller passes a Memorandum entry,
and the request has no field for one, so the "New: Memorandum" notice still has no known source.

## Evidence

- **The request** (`UUIC_Field_Reward::Arg`, `0x80` bytes). `0x65ba70` builds it: `+0x00`, `+0x08`, `+0x10` zeroed
  (three qwords), `+0x20` the vtable of `fw::StaticArray<UUIC_Field_Reward::Arg::GetItem,10>` (`0x1807a58`, `.udata`,
  its RTTI name in the exe), `+0x28` the count 10, then the slots zeroed. The array's slots 1 and 2 (`0x6613f0`,
  `0x6613e0`) return `this + 0x10`, so the ten 8-byte slots sit at `+0x30`. `0x65f490` and `0x69df90` write each slot as
  an `int` ID and an `int` count; `0xfcb8b0` copies `[+0x28]` slots into a vector, and `0xf88790` skips an ID of 0.
- **The numbers** (field defeat, `0x65f490`, from the enemy's unit at `+0x34e0`): `+0x00` the unit's `+0x26` and `+0x04`
  a bonus of it, `+0x08` the unit's `+0x28` and `+0x0c` its bonus (both cleared under a check in `.text1`), `+0x10` the
  unit's `+0x2c`, `+0x14` its `+0x2a`, `+0x18` its level (`0x3e62d0`). `0xfcb8b0` passes `+0x10` and `+0x14` on to where
  `0xf88790` adds them with `0x3b00f0` (money) and `0x3b00c0` (MAG), so they are money and MAG. It sums `+0x00`/`+0x04`
  and `+0x08`/`+0x0c`: by the 2026-12-01c log's rises (47 EXP, 23 archetype EXP), the first is EXP and the second
  archetype EXP `[NEEDS VERIFICATION]`.
- **The items are item IDs.** `0xf88790` looks each ID up with `0x3bcb10`, the bag count that dispatches on `id >> 12`
  ([`battle-item-list-rows-hold-item-ids-static.md`](battle-item-list-rows-hold-item-ids-static.md)), and
  `0x69df90` takes its ID from a table whose empty value is `0xffff`. So the ID is an `<ITEM n>` tag's
  ([`item-tag-numbers-are-item-ids.md`](item-tag-numbers-are-item-ids.md)), named through the item tables. The request
  carries no message serial or label.
- **Who calls `0xfcb8b0`** (`callers`): `0x65f490` (from `fldEnemy::vf58`, `0x65d7a0`, the field damage function, and
  from `fldCharaAct_Atk_Suicide::vf3` through `0x6617d0`); `fldEnemy::vf58` itself twice, once with one item of count 1
  at a chance (`[+0x58]` of a table row) and once with money only (`+0x10`, the enemy's level times a rate); and
  `0x69df90`. One more reference is data in unanalysed code (`0x14cb4788`).
- **Telling them apart.** A defeat's request has numbers in `+0x00`–`+0x17`; a pickup's and the chance drop's have
  them zero (`0x69df90` and `0x65ba70` zero only those three qwords, so `+0x18` is left as the stack held it). The
  defeat's items arrive inside the strike that takes the last HP, before the field read that sees it at 0, so the mod
  takes the items of grants from 1 s before that read (`FieldResult.ItemLeadMilliseconds`).
- **Where they go.** `0xfcb8b0` ignores its first argument and calls `0xf88790` on the object a `.text1` thunk
  (`0x43b26b0`) returns, the same thunk `UUIC_Field_Reward::vf5` uses. `0xf88790` makes or finds `UUIC_Common_Reward`
  (its allocation names `app\ui\universal\UniversalUIController.h`) and queues a `0x60`-byte entry. Four script
  functions (`0xf56800`, `0xf56880`, `0xf56930`, `0xf569c0`, called from `0x905f00`–`0x907400`) queue rewards there
  too, without `0xfcb8b0`.
- **No "New entry" notice.** None of the callers above handles a Memorandum, and neither the request nor the queued
  entry has a field for an entry ID (their `0xffff` defaults at `+0x2c` and `+0x48` of the entry are set by no caller
  seen). `UUIC_Field_Reward::vf5` has no caller in analysed code. `FieldRewardLayout`'s own slots `vf15`, `vf19` and
  `vf36`–`vf39` load resources and step its state; `vf13` and `vf16` run into protected code. So the notice's source is still
  `[NEEDS VERIFICATION]`.
- **Not seen.** Whether the game runs `0xfcb8b0` as read, and whether the Result box lists exactly these items,
  `[NEEDS VERIFICATION]` in a run; the Debug build logs each call (`ui-probe class=FieldRewardGrant items=…`).

## Steps

1. RTTI names: `grep -ao` over the exe for `UUIC_Field_Reward` and `Reward`; each type descriptor's vtable from its
   complete object locator (a short script over the exe's bytes, not committed).
2. Ghidra 12.2 project of this build (`scripts/dev/ghidra.ps1 batch`): `vtable` of `app::ui::UUIC_Field_Reward`,
   `app::ui::FieldRewardLayout`, each `layout::field::reward` class and `0x1807a58`; `global 0x1807a58` and
   `0x1807a30`; `decompile` and `callers` of `0x65ba70`, `0x65f490`, `0x69df90`, `0xfcb8b0` and `0xf88790`; `decompile`
   of `0x644ce0`–`0x644eb0`, `0x3e5a30`–`0x3e5e00`, `0x384470`, `0x6613e0`, `0x6613f0`, `0xf56800`–`0xf569c0` and
   `0x65d7a0`.
3. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" 0xfcb8b0 96` (in
   `.ecode`), and `--probes` with `tools/Metaphor.SignatureCheck/ui-component-probes.json`: `FieldRewardGrant` one match.

## Live-session checklist

Debug build, `field.fieldResult` on; no opt-in file:

1. **#544, the one capture still needed:** new game to the first desert "New: Memorandum" pop-up (own-capture
   inventory row 21) and F8 the moment it shows in the field (not the camp menu's Memorandum screen). Within 5 s before
   the mark, grep `ui-probe class=FieldRewardGrant`, `ui-probe class=FieldRewardBgLayout` and
   `ui-probe class=FieldRewardLayout scan=`. A grant line there means the notice rides a reward and its item ID names
   the entry; a `scan=` text line gives the string's offset in the stack; neither means the notice is drawn elsewhere,
   and the next lead is `FieldRewardLayout`'s protected `vf13` and `vf16`.
2. **#696:** defeat a field enemy that drops an item and listen for "Items: …" after the Result numbers; the log has a
   `FieldRewardGrant items=` line with a non-zero ID in the same second as `field strike hp=…->0`.
