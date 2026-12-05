# EvtTool's field layouts for the P5 camera, model-position and look-at commands, and its object types

- **Source:** TGE's EvtTool, <https://github.com/tge-was-taken/EvtTool> at commit
  `92c539ba6f8c1f480bd0f9f9ff4e8f233c7312ed` (2024-01-14, branch `main`), files
  `src/EvtTool/Commands/CsdCommandData.cs`, `MsdCommandData.cs`, `MLaCommandData.cs` and `src/EvtTool/EvtObjectType.cs`,
  fetched with `gh api repos/tge-was-taken/EvtTool/contents/<file>?ref=<commit>`. EvtTool has no licence file, so
  nothing is copied: the layouts are recorded in our words. Also the Amicitia wiki's EVT page
  (<https://amicitia.miraheze.org/wiki/EVT>, revision oldid 5846, last edited 2025-02-28, CC BY-SA 4.0), read again for
  `CSD_`, `MSD_` and `MLa_`.
- **Saved:** 2026-12-05.
- **Game build:** none; both describe Persona 5 / Persona 5 Royal, not Metaphor. What matches Metaphor's files is in
  [csd-camera-set-static.md](../findings/csd-camera-set-static.md). Extends
  [atlus-evt-ecs-format-community-2026-11-24.md](atlus-evt-ecs-format-community-2026-11-24.md).

## `CSD_` (EvtTool's camera data, 0x50 bytes)

Offsets from the command's data. A 32-bit word EvtTool calls "some camera bitfield" at `+0x00`; a position, three floats,
at `+0x04`; a rotation, three floats, at `+0x10`, with the comment "in degrees"; a float it names the field of view at
`+0x1C`; then unnamed fields: floats at `+0x20` to `+0x2C`, 32-bit ints at `+0x30` and `+0x34`, floats at `+0x38` and
`+0x3C`, ints at `+0x40` to `+0x4C`.

The wiki's row says only: "Sets up camera parameters such as position, rotation, fov." It gives no offsets.

## `MSD_` (EvtTool's model position data, 0x40 bytes)

A position, three floats, at `+0x00`; a rotation, three floats, at `+0x0C`; an int at `+0x18`, a float at `+0x1C`, an int
at `+0x20`, a float at `+0x24`, then ints to `+0x3C`, all unnamed. The wiki: "Sets up positioning data for a model
object, and can trigger animations as well", with `Field1C` "Cue animation from animation pack bfxxxx_xxx.gap (starts
from 0)" and `Field24` "Animation speed".

## `MLa_` (EvtTool's look-at data, 0x20 bytes)

"Model Look At. Makes a model object look at a target." Three ints at `+0x00`, `+0x04`, `+0x08`; a target, three floats,
at `+0x0C`; ints at `+0x18` and `+0x1C`. The file also defines a look-at interpolation mode with four values: none and
three smooth ones. The wiki: "Makes a model object look at a target position."

## Object types (EvtTool's enum)

Field `0x00000003`, ParticlePak `0x00000007`, Camera `0x00000009`, SymShadow `0x00000401`, Item `0x00000601`,
ResrcTableNpc `0x00020101`, Particle `0x01000002`, Character `0x01000101`, FieldCharacter `0x02000101`, Persona
`0x04000201`, Enemy `0x00000301`, FieldObject `0x02000701`, Image `0x00000005`, Env `0x00000004`, Movie `0x00000008`.
There is no `0x00040101`.
