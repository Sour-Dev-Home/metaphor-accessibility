# Choice catalogue

Every choice message in game build 548ddc95's EN message files, where the
scripts and event timelines put it up, and whether the mod speaks it (#1946). Ids, counts and file names
only; the full list is [`data/choices/choices.json`](../../../data/choices/choices.json). Do not edit by hand;
regenerate both from the repository root, from the game's files (extracted with `Metaphor.CpkExtract`):

```sh
dotnet run --project tools/Metaphor.ChoiceCatalogue -- --messages <EN message folder> --scripts <.cnut folder> --events <.EVT folder> [--sessions <sessions folder>]
```

or, after a change to the mod, with no game files, from the committed catalogue:

```sh
dotnet run --project tools/Metaphor.ChoiceCatalogue -- --page
```

A test (`ChoiceCatalogueTests`) fails when a status here or in the catalogue no longer matches the mod.
Without `--sessions`, the sessions seen are kept as they were. How each part is read, and on what evidence,
is [the finding](../../findings/choice-catalogue.md).

The page has no totals and one line per entry, a blank line between entries, so two pull requests that
change different choices or routes merge without a conflict (#1964); the tool prints the totals when it
runs, and the catalogue holds every choice.

## Routes

Each entry is the route | the feature that speaks it | its screen | whether it is spoken now.

- ScriptSelect | `DialogueChoices` | none | yes

- ReplyWindow | `SelectWindowChoices` | `CommonTalkChoice@ope@ui@app` | yes

- YesNo | `YesNoDialogFocus` | `YesNoChoiceSample@ope@ui@app` | yes

- OtherWindow | none | none | no

- **voiced**: a route it takes is spoken now.
- **unvoiced**: it takes routes, and none is spoken.
- **unknown**: no script names it at a call, no event timeline puts it up, and no session saw it.

## Other facts

- Sessions counted: 28.

- Event choice commands whose choice line has no message in its scene's file: 8.

## Calls by number

Calls that ask for a choice by number (`MsgRequestSelectID`) name no choice, so no choice below counts them.

- Calls: 4.

- Script: `COMMON/field/source/script/npc/npc_0001_002_TOBAKU_01.cnut`

- Status: Voiced

## Unvoiced

Each entry is the choice | its file | its options | its routes | where it comes up.

## Unknown

Each entry is the choice | its file | its options | whether a script holds its label as a constant.

- `MES_BARRACK_000_007_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_009_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_009_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_009_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_009_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_GAISENSYA_001_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_GAISENSYA_001_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_GAISENSYA_001_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_GAISENSYA_001_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q10_007_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q10_007_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q10_007_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q10_007_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_010_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_010_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_010_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_010_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_029_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_029_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_029_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q112_029_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q134_012_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q134_012_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q134_012_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q134_012_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q14_008_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q14_008_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q14_008_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q14_008_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q16_006_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q16_006_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q16_006_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q16_006_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q21_009_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q21_009_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q21_009_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q21_009_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_014_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_014_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_014_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_014_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_037_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_037_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_037_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q46_037_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q63_012_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q63_012_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q63_012_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q63_012_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_013_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_013_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_013_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_013_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_034_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_034_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_034_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_034_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_043_CLIFF` | `message/field/npc_0002_001_CLIFF_01_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_043_KING` | `message/field/npc_0011_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_043_MOUNT` | `message/field/npc_0015_007_BARRACK_01.msg` | 2 | no constant

- `MES_BARRACK_Q80_043_OCEAN` | `message/field/npc_0013_007_BARRACK_01.msg` | 2 | no constant

- `MES_D08_11_e01_002` | `message/field/dng_D08_02.msg` | 2 | constant

- `MES_D08_11_e01_008` | `message/field/dng_D08_02.msg` | 2 | constant

- `MES_D08_11_e01_014` | `message/field/dng_D08_02.msg` | 2 | constant

- `MES_DEBUG_000_002` | `message/Debug_Message.msg` | 9 | constant

- `MES_DEBUG_000_002_00` | `message/Debug_Message.msg` | 5 | constant

- `MES_DEBUG_001_002` | `message/Debug_Message.msg` | 10 | no constant

- `MES_Debug_Demo_Select_Sel_000` | `message/Debug_Message.msg` | 2 | no constant

- `MES_Debug_alpha_Start_005` | `message/Debug_Message.msg` | 2 | no constant

- `MES_Follower_General_Request_Choice_02` | `message/event/follower/Follower_General.msg` | 5 | no constant

- `MES_GoBackHome_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_GoLongTripTravel_Altavely_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_GoLongTripTravel_Brilhaven_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_GoLongTripTravel_Grand_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_GoLongTripTravel_Martyra_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_GoLongTripTravel_Virga_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_GoLongTripTravel_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_GoTravel_hiru_sel` | `message/ui/Townmap.msg` | 2 | no constant

- `MES_col_0001_001_KING_LANDSCAPE_01_009` | `message/field/col_0001_001_KING_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0001_001_KING_LANDSCAPE_01_020` | `message/field/col_0001_001_KING_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0001_001_KING_LANDSCAPE_01_031` | `message/field/col_0001_001_KING_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0001_001_KING_LANDSCAPE_01_109` | `message/field/col_0001_001_KING_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0001_001_KING_LANDSCAPE_01_120` | `message/field/col_0001_001_KING_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0001_001_KING_LANDSCAPE_01_131` | `message/field/col_0001_001_KING_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0001_001_KING_LANDSCAPE_01_142` | `message/field/col_0001_001_KING_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0001_003_KING_FACEOBJECT_01_001` | `message/field/col_0001_003_KING_FACEOBJECT_01.msg` | 2 | no constant

- `MES_col_0001_003_KING_FACEOBJECT_01_001_00` | `message/field/col_0001_003_KING_FACEOBJECT_01.msg` | 3 | no constant

- `MES_col_0002_004_CLIFF_LANDSCAPE_04_009` | `message/field/col_0002_004_CLIFF_LANDSCAPE_04.msg` | 2 | constant

- `MES_col_0002_004_CLIFF_LANDSCAPE_04_020` | `message/field/col_0002_004_CLIFF_LANDSCAPE_04.msg` | 2 | constant

- `MES_col_0002_004_CLIFF_LANDSCAPE_04_031` | `message/field/col_0002_004_CLIFF_LANDSCAPE_04.msg` | 2 | constant

- `MES_col_0003_003_OCEAN_LANDSCAPE_01_009` | `message/field/col_0003_003_OCEAN_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0003_003_OCEAN_LANDSCAPE_01_020` | `message/field/col_0003_003_OCEAN_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0003_003_OCEAN_LANDSCAPE_01_031` | `message/field/col_0003_003_OCEAN_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0005_004_MOUNT_LANDSCAPE_01_009` | `message/field/col_0005_004_MOUNT_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0005_004_MOUNT_LANDSCAPE_01_020` | `message/field/col_0005_004_MOUNT_LANDSCAPE_01.msg` | 2 | constant

- `MES_col_0005_004_MOUNT_LANDSCAPE_01_031` | `message/field/col_0005_004_MOUNT_LANDSCAPE_01.msg` | 2 | constant

- `MES_d12_008_000_016_04` | `message/event/daily/d12_008_000.msg` | 2 | no constant

- `MES_dng0170_T1N2_Q008_boss_sel` | `message/field/dng_0170_T1_N2.msg` | 2 | constant

- `MES_dng0170_T1N2_reserve_sel` | `message/field/dng_0170_T1_N2.msg` | 2 | no constant

- `MES_dng0170_T1N4_Q14_boss_sel` | `message/field/dng_0170_T1_N4.msg` | 2 | constant

- `MES_dng0170_T1N4_reserve_sel` | `message/field/dng_0170_T1_N4.msg` | 2 | no constant

- `MES_dng0170_T1N6_Q046_boss_sel` | `message/field/dng_0170_T1_N6.msg` | 2 | constant

- `MES_dng0170_T2N2_Q21_sel` | `message/field/dng_0170_T2_N2.msg` | 2 | constant

- `MES_dng0170_T2N2_reserve_sel` | `message/field/dng_0170_T2_N2.msg` | 2 | no constant

- `MES_dng0170_T2N4_reserve_sel` | `message/field/dng_0170_T2_N4.msg` | 2 | no constant

- `MES_dng0170_T3N10_Q80_boss_sel` | `message/field/dng_0170_T3_N10.msg` | 2 | constant

- `MES_dng0170_T3N10_reserve_sel` | `message/field/dng_0170_T3_N10.msg` | 2 | no constant

- `MES_dng0170_T3N1_reserve_sel` | `message/field/dng_0170_T3_N1.msg` | 2 | no constant

- `MES_dng0170_T3N4_Q40_boss_sel` | `message/field/dng_0170_T3_N4.msg` | 2 | constant

- `MES_dng0170_T3N4_Q97_boss_sel` | `message/field/dng_0170_T3_N4.msg` | 2 | constant

- `MES_dng0170_T3N5_Q63_boss_sel` | `message/field/dng_0170_T3_N5.msg` | 2 | constant

- `MES_dng0170_T3N5_reserve_sel` | `message/field/dng_0170_T3_N5.msg` | 2 | no constant

- `MES_dng0170_T4N2_Q89_boss_sel` | `message/field/dng_0170_T4_N2.msg` | 2 | constant

- `MES_dng0170_T4N2_reserve_sel` | `message/field/dng_0170_T4_N2.msg` | 2 | no constant

- `MES_dng0170_T4N4_Q88_boss_sel` | `message/field/dng_0170_T4_N4.msg` | 2 | constant

- `MES_dng0170_T4N4_reserve_sel` | `message/field/dng_0170_T4_N4.msg` | 2 | no constant

- `MES_dng0170_T4N6_Q41_boss_sel` | `message/field/dng_0170_T4_N6.msg` | 2 | constant

- `MES_dng0170_T4N6_Q98_boss_sel` | `message/field/dng_0170_T4_N6.msg` | 2 | constant

- `MES_dng0170_T5N1_Q42_boss_sel` | `message/field/dng_0170_T5_N1.msg` | 2 | constant

- `MES_dng0170_T5N1_Q99_boss_sel` | `message/field/dng_0170_T5_N1.msg` | 2 | constant

- `MES_dng0170_T5N6_Q113_boss_sel` | `message/field/dng_0170_T5_N6.msg` | 2 | constant

- `MES_dng_0170_T1_N1_reserve_sel` | `message/field/dng_0170_T1_N1.msg` | 2 | no constant

- `MES_dng_0170_T1_N6_entrance_007` | `message/field/dng_0170_T1_N6_entrance.msg` | 2 | no constant

- `MES_dng_0170_T3N4_reserve_sel` | `message/field/dng_0170_T3_N4.msg` | 2 | no constant

- `MES_dng_0170_T4N6_reserve_sel` | `message/field/dng_0170_T4_N6.msg` | 2 | no constant

- `MES_dng_0170_T5N1_reserve_sel` | `message/field/dng_0170_T5_N1.msg` | 2 | no constant

- `MES_dng_0170_T5_N3_reserve_sel` | `message/field/dng_0170_T5_N3.msg` | 2 | no constant

- `MES_dng_0170_T5_N4_reserve_sel` | `message/field/dng_0170_T5_N4.msg` | 2 | no constant

- `MES_dng_0170_T5_N6_entrance_013` | `message/field/dng_0170_T5_N6_entrance.msg` | 2 | no constant

- `MES_dng_0170_T5_N6_reserve_sel` | `message/field/dng_0170_T5_N6.msg` | 2 | no constant

- `MES_dng_D02_001_Party_11_007` | `message/field/dng_D02_001_Party_11.msg` | 2 | no constant

- `MES_dng_global_return_last_002_D11` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_002_D4` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_002_D6` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_002_D7` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_002_D8` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_008_D11` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_008_D4` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_008_D6` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_008_D7` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_return_last_008_D8` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_returnselect_001_D0` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_returnselect_001_D4` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_returnselect_001_D6` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_returnselect_001_D7` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_global_safe_select_001` | `message/field/col_dng_globalmessage.msg` | 6 | constant

- `MES_dng_npc_D04_02_Hulkenberg_103` | `message/field/dng_npc_D04_02_Hulkenberg.msg` | 2 | no constant

- `MES_dng_npc_D04_02_Hulkenberg_107` | `message/field/dng_npc_D04_02_Hulkenberg.msg` | 7 | no constant

- `MES_dng_npc_D04_02_Stroll_103` | `message/field/dng_npc_D04_02_Stroll.msg` | 2 | no constant

- `MES_dng_npc_D04_02_Stroll_107` | `message/field/dng_npc_D04_02_Stroll.msg` | 7 | no constant

- `MES_dng_npc_T1_N1_01_002_10` | `message/field/dng_npc_T1_N1_01.msg` | 2 | no constant

- `MES_dng_npc_T1_N1_01_002_6` | `message/field/dng_npc_T1_N1_01.msg` | 2 | no constant

- `MES_dng_start_04a_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_04a_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_04b_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_04b_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_04c_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_04c_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_04d_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_04d_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_05_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_06a_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_06a_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_06b_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_06b_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_06c_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_06c_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_06d_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_07_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_07_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08a_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08a_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08b_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08b_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08c_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08c_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08d_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08d_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08e_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08e_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08f_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_08f_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_11a_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_11a_005` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_dng_start_12_003` | `message/field/col_dng_globalmessage.msg` | 2 | no constant

- `MES_door_0004_001_PAGAN_01_INN_001` | `message/field/door_0004_001_PAGAN_01.msg` | 2 | no constant

- `MES_e00_002_001_014_01` | `message/event/e00_002_001.msg` | 5 | no constant

- `MES_e02_003_001_027` | `message/event/e02_003_001.msg` | 3 | no constant

- `MES_e04_004_001_015_01` | `message/event/e04_004_001.msg` | 2 | no constant

- `MES_e04_018_001_005_03` | `message/event/e04_018_001.msg` | 2 | no constant

- `MES_e04_018_001_005_28` | `message/event/e04_018_001.msg` | 3 | no constant

- `MES_e04_018_001_017` | `message/event/e04_018_001.msg` | 3 | no constant

- `MES_e04_020_001_002_00` | `message/event/e04_020_001.msg` | 2 | no constant

- `MES_e08_017_002m_005_02` | `message/event/e08_017_002m.msg` | 3 | no constant

- `MES_e08_096_001_028_00` | `message/event/e08_096_001.msg` | 3 | no constant

- `MES_e09_032_002m_000_04` | `message/event/e09_032_002m.msg` | 2 | no constant

- `MES_e12_001_001m_002_02` | `message/event/e12_001_001m.msg` | 2 | no constant

- `MES_e13_006_001_034_00` | `message/event/e13_006_001.msg` | 2 | no constant

- `MES_e14_014_006m_005_04` | `message/event/e14_014_006m.msg` | 2 | no constant

- `MES_e15_004_001_017` | `message/event/e15_004_001.msg` | 2 | no constant

- `MES_f01_FLT_normal_SayHello_002` | `message/event/follower/f01_FieldTalk_normal.msg` | 2 | no constant

- `MES_f01_FLT_normal_SayHello_102_00` | `message/event/follower/f01_FieldTalk_normal.msg` | 2 | no constant

- `MES_f01_FieldTalk_normal_003` | `message/event/follower/f01_FieldTalk_normal.msg` | 2 | no constant

- `MES_f01_FieldTalk_normal_008` | `message/event/follower/f01_FieldTalk_normal.msg` | 1 | no constant

- `MES_f01_FieldTalk_normal_027` | `message/event/follower/f01_FieldTalk_normal.msg` | 2 | no constant

- `MES_f02_003_001_038_00` | `message/event/follower/f02_003_001.msg` | 2 | no constant

- `MES_f02_007_001_045_00` | `message/event/follower/f02_007_001.msg` | 2 | no constant

- `MES_f03_007_002_000_02` | `message/event/follower/f03_007_002.msg` | 2 | no constant

- `MES_f03_007_003_030_03` | `message/event/follower/f03_007_003.msg` | 2 | no constant

- `MES_f04_004_001_042_00` | `message/event/follower/f04_004_001.msg` | 2 | no constant

- `MES_f04_007_001_044_00` | `message/event/follower/f04_007_001.msg` | 3 | no constant

- `MES_f05_002_002_022_00` | `message/event/follower/f05_002_002.msg` | 3 | no constant

- `MES_f05_004_001_019_00` | `message/event/follower/f05_004_001.msg` | 3 | no constant

- `MES_f05_007_001_011_00` | `message/event/follower/f05_007_001.msg` | 3 | no constant

- `MES_f07_001_002_058_00` | `message/event/follower/f07_001_002.msg` | 2 | no constant

- `MES_f07_003_001_006_01` | `message/event/follower/f07_003_001.msg` | 3 | no constant

- `MES_f07_004_002_050_00` | `message/event/follower/f07_004_002.msg` | 2 | no constant

- `MES_f07_005_002_024_01` | `message/event/follower/f07_005_002.msg` | 2 | no constant

- `MES_f07_006_002_031_00` | `message/event/follower/f07_006_002.msg` | 2 | no constant

- `MES_f08_005_001_037_01` | `message/event/follower/f08_005_001.msg` | 2 | no constant

- `MES_f08_006_002_011_00` | `message/event/follower/f08_006_002.msg` | 2 | no constant

- `MES_f08_FLT_playspot_LT_Training_select_001` | `message/event/follower/f08_FieldTalk_playspot.msg` | 2 | no constant

- `MES_f08_FLT_playspot_StoryTeller_select_001` | `message/event/follower/f08_FieldTalk_playspot.msg` | 2 | constant

- `MES_f09_FThour_Grantrad_04_00_004` | `message/event/follower/f09_FieldTalk_hour.msg` | 2 | no constant

- `MES_f10_002_002_048_01` | `message/event/follower/f10_002_002.msg` | 2 | no constant

- `MES_f10_003_001_055_01` | `message/event/follower/f10_003_001.msg` | 2 | no constant

- `MES_f10_006_001_000_00` | `message/event/follower/f10_006_001.msg` | 2 | no constant

- `MES_f11_001_001_013_00` | `message/event/follower/f11_001_001.msg` | 2 | no constant

- `MES_f12_001_002_071_04` | `message/event/follower/f12_001_002.msg` | 2 | no constant

- `MES_f12_002_001_004_04` | `message/event/follower/f12_002_001.msg` | 2 | no constant

- `MES_f70_010_002_021_04` | `message/event/follower/f70_010_002.msg` | 2 | no constant

- `MES_fld_GAllicA_talk_Common_Follower_Choice_001` | `message/field/fld_GAllicA_Common.msg` | 2 | no constant

- `MES_fld_GAllicA_talk_Common_Follower_Choice_003` | `message/field/fld_GAllicA_Common.msg` | 2 | no constant

- `MES_fld_GAllicA_talk_Common_Quest_Choice` | `message/field/fld_GAllicA_Common.msg` | 2 | no constant

- `MES_fld_GAllicA_talk_Common_Quest_Choice_G` | `message/field/fld_GAllicA_Common.msg` | 2 | no constant

- `MES_fld_GAllicA_talk_Follower_global_Choice_001` | `message/field/fld_GAllicA_Follower.msg` | 15 | no constant

- `MES_fld_GAllicA_talk_Follower_global_Choice_002` | `message/field/fld_GAllicA_Follower.msg` | 2 | no constant

- `MES_fld_npc_Fairy_063` | `message/field/fld_npc_Fairy.msg` | 2 | no constant

- `MES_fld_npc_Fairy_078` | `message/field/fld_npc_Fairy.msg` | 2 | no constant

- `MES_fld_npc_Psychotic_002` | `message/field/fld_npc_Psychotic.msg` | 2 | no constant

- `MES_h_dng_global_return_stop_D8orD14_01` | `message/field/col_h_dng_globalmessage.msg` | 2 | no constant

- `MES_h_dng_global_return_yaei_reserve_01` | `message/field/col_h_dng_globalmessage.msg` | 2 | no constant

- `MES_ini_e04_003_002m_before_01` | `message/field/col_0011_001_INN_01.msg` | 2 | no constant

- `MES_npc_0001_001_KING_03_030` | `message/field/npc_0001_001_KING_03.msg` | 2 | no constant

- `MES_npc_0001_001_KING_05_005` | `message/field/npc_0001_001_KING_05.msg` | 2 | no constant

- `MES_npc_0001_001_KING_11_002` | `message/field/npc_0001_001_KING_11.msg` | 2 | no constant

- `MES_npc_0001_001_KING_17_027_01` | `message/field/npc_0001_001_KING_17.msg` | 2 | no constant

- `MES_npc_0001_001_KING_17_029_00` | `message/field/npc_0001_001_KING_17.msg` | 2 | no constant

- `MES_npc_0001_001_KING_19_002` | `message/field/npc_0001_001_KING_19.msg` | 2 | no constant

- `MES_npc_0001_001_KING_19_025_00` | `message/field/npc_0001_001_KING_19.msg` | 2 | no constant

- `MES_npc_0001_001_KING_32_002` | `message/field/npc_0001_001_KING_32.msg` | 2 | no constant

- `MES_npc_0001_001_KING_33_002` | `message/field/npc_0001_001_KING_33.msg` | 2 | no constant

- `MES_npc_0001_001_KING_41_010` | `message/field/npc_0001_001_KING_41.msg` | 2 | no constant

- `MES_npc_0001_001_KING_43_019` | `message/field/npc_0001_001_KING_43.msg` | 2 | no constant

- `MES_npc_0001_001_KING_55_002` | `message/field/npc_0001_001_KING_55.msg` | 2 | no constant

- `MES_npc_0001_001_KING_56_002` | `message/field/npc_0001_001_KING_56.msg` | 2 | no constant

- `MES_npc_0001_002_KING_01_002` | `message/field/npc_0001_002_KING_01.msg` | 2 | no constant

- `MES_npc_0001_002_KING_01_019` | `message/field/npc_0001_002_KING_01.msg` | 2 | no constant

- `MES_npc_0001_002_KING_06_019_01` | `message/field/npc_0001_002_KING_06.msg` | 2 | no constant

- `MES_npc_0001_002_KING_20_002` | `message/field/npc_0001_002_KING_20.msg` | 2 | no constant

- `MES_npc_0001_002_KING_20_027_01` | `message/field/npc_0001_002_KING_20.msg` | 2 | no constant

- `MES_npc_0001_002_KING_33_006` | `message/field/npc_0001_002_KING_33.msg` | 2 | no constant

- `MES_npc_0001_002_KING_35_002` | `message/field/npc_0001_002_KING_35.msg` | 2 | no constant

- `MES_npc_0001_002_KING_37_001` | `message/field/npc_0001_002_KING_37.msg` | 2 | no constant

- `MES_npc_0001_002_KING_42_003` | `message/field/npc_0001_002_KING_42.msg` | 2 | no constant

- `MES_npc_0001_002_KING_43_002` | `message/field/npc_0001_002_KING_43.msg` | 2 | no constant

- `MES_npc_0001_003_KING_01_027` | `message/field/npc_0001_003_KING_01.msg` | 2 | no constant

- `MES_npc_0001_003_KING_03_010` | `message/field/npc_0001_003_KING_03.msg` | 2 | no constant

- `MES_npc_0001_003_KING_03_017` | `message/field/npc_0001_003_KING_03.msg` | 2 | no constant

- `MES_npc_0001_003_KING_21_002` | `message/field/npc_0001_003_KING_21.msg` | 2 | no constant

- `MES_npc_0001_003_KING_22_012_00` | `message/field/npc_0001_003_KING_22.msg` | 2 | no constant

- `MES_npc_0001_003_KING_35_001` | `message/field/npc_0001_003_KING_35.msg` | 2 | no constant

- `MES_npc_0001_003_KING_39_001_00` | `message/field/npc_0001_003_KING_39.msg` | 2 | no constant

- `MES_npc_0001_003_KING_39_005` | `message/field/npc_0001_003_KING_39.msg` | 2 | no constant

- `MES_npc_0001_003_KING_48_002` | `message/field/npc_0001_003_KING_48.msg` | 3 | no constant

- `MES_npc_0001_003_KING_49_002` | `message/field/npc_0001_003_KING_49.msg` | 2 | no constant

- `MES_npc_0001_003_KING_50_002` | `message/field/npc_0001_003_KING_50.msg` | 2 | no constant

- `MES_npc_0001_003_KING_53_003` | `message/field/npc_0001_003_KING_53.msg` | 2 | no constant

- `MES_npc_0001_003_KING_54_005` | `message/field/npc_0001_003_KING_54.msg` | 2 | no constant

- `MES_npc_0001_003_KING_55_002` | `message/field/npc_0001_003_KING_55.msg` | 2 | no constant

- `MES_npc_0001_003_KING_SHOP_01_007` | `message/field/npc_0001_003_KING_SHOP_01.msg` | 5 | constant

- `MES_npc_0001_003_KING_SHOP_02_011` | `message/field/npc_0001_003_KING_SHOP_02.msg` | 3 | constant

- `MES_npc_0001_003_KING_SHOP_02_012_01` | `message/field/npc_0001_003_KING_SHOP_02.msg` | 2 | constant

- `MES_npc_0001_003_KING_SHOP_02_013_01` | `message/field/npc_0001_003_KING_SHOP_02.msg` | 2 | constant

- `MES_npc_0001_003_KING_SHOP_04_005` | `message/field/npc_0001_003_KING_SHOP_04.msg` | 5 | constant

- `MES_npc_0002_001_CLIFF_03_004` | `message/field/npc_0002_001_CLIFF_03.msg` | 2 | no constant

- `MES_npc_0002_001_CLIFF_04_022` | `message/field/npc_0002_001_CLIFF_04.msg` | 2 | no constant

- `MES_npc_0002_001_CLIFF_05_005` | `message/field/npc_0002_001_CLIFF_05.msg` | 2 | no constant

- `MES_npc_0002_001_CLIFF_09_008` | `message/field/npc_0002_001_CLIFF_09.msg` | 2 | no constant

- `MES_npc_0002_001_CLIFF_16_007` | `message/field/npc_0002_001_CLIFF_16.msg` | 2 | no constant

- `MES_npc_0002_001_CLIFF_16_014` | `message/field/npc_0002_001_CLIFF_16.msg` | 2 | no constant

- `MES_npc_0002_002_CLIFF_02_004` | `message/field/npc_0002_002_CLIFF_02.msg` | 2 | no constant

- `MES_npc_0002_002_CLIFF_03_001` | `message/field/npc_0002_002_CLIFF_03.msg` | 2 | no constant

- `MES_npc_0002_002_CLIFF_04_002` | `message/field/npc_0002_002_CLIFF_04.msg` | 2 | no constant

- `MES_npc_0002_002_CLIFF_15_006` | `message/field/npc_0002_002_CLIFF_15.msg` | 2 | no constant

- `MES_npc_0002_002_CLIFF_16_015` | `message/field/npc_0002_002_CLIFF_16.msg` | 2 | no constant

- `MES_npc_0002_002_CLIFF_17_002` | `message/field/npc_0002_002_CLIFF_17.msg` | 2 | no constant

- `MES_npc_0002_003_CLIFF_02_006` | `message/field/npc_0002_003_CLIFF_02.msg` | 2 | no constant

- `MES_npc_0002_003_CLIFF_06_004` | `message/field/npc_0002_003_CLIFF_06.msg` | 2 | no constant

- `MES_npc_0002_003_CLIFF_06_019` | `message/field/npc_0002_003_CLIFF_06.msg` | 2 | no constant

- `MES_npc_0002_003_CLIFF_SHOP_01_012` | `message/field/npc_0002_003_CLIFF_SHOP_01.msg` | 3 | constant

- `MES_npc_0002_003_CLIFF_SHOP_02_012` | `message/field/npc_0002_003_CLIFF_SHOP_02.msg` | 4 | constant

- `MES_npc_0002_004_CLIFF_02_004` | `message/field/npc_0002_004_CLIFF_02.msg` | 2 | no constant

- `MES_npc_0003_001_OCEAN_01_003_00` | `message/field/npc_0003_001_OCEAN_01.msg` | 2 | no constant

- `MES_npc_0003_001_OCEAN_06_001` | `message/field/npc_0003_001_OCEAN_06.msg` | 2 | no constant

- `MES_npc_0003_001_OCEAN_06_008` | `message/field/npc_0003_001_OCEAN_06.msg` | 2 | no constant

- `MES_npc_0003_001_OCEAN_07_003` | `message/field/npc_0003_001_OCEAN_07.msg` | 3 | no constant

- `MES_npc_0003_001_OCEAN_07_017` | `message/field/npc_0003_001_OCEAN_07.msg` | 3 | no constant

- `MES_npc_0003_001_OCEAN_17_001` | `message/field/npc_0003_001_OCEAN_17.msg` | 2 | no constant

- `MES_npc_0003_001_OCEAN_17_020` | `message/field/npc_0003_001_OCEAN_17.msg` | 2 | no constant

- `MES_npc_0003_001_OCEAN_SHOP_01_027` | `message/field/npc_0003_001_OCEAN_SHOP_01.msg` | 6 | constant

- `MES_npc_0003_001_OCEAN_SHOP_01_027_00` | `message/field/npc_0003_001_OCEAN_SHOP_01.msg` | 6 | constant

- `MES_npc_0003_001_OCEAN_SHOP_01_027_01` | `message/field/npc_0003_001_OCEAN_SHOP_01.msg` | 6 | constant

- `MES_npc_0003_001_OCEAN_SHOP_01_027_02` | `message/field/npc_0003_001_OCEAN_SHOP_01.msg` | 7 | constant

- `MES_npc_0003_001_OCEAN_SHOP_01_027_03` | `message/field/npc_0003_001_OCEAN_SHOP_01.msg` | 4 | constant

- `MES_npc_0003_002_OCEAN_08_012` | `message/field/npc_0003_002_OCEAN_08.msg` | 2 | no constant

- `MES_npc_0003_002_OCEAN_24_001` | `message/field/npc_0003_002_OCEAN_24.msg` | 2 | no constant

- `MES_npc_0003_002_OCEAN_24_010` | `message/field/npc_0003_002_OCEAN_24.msg` | 2 | no constant

- `MES_npc_0003_002_OCEAN_26_001` | `message/field/npc_0003_002_OCEAN_26.msg` | 2 | no constant

- `MES_npc_0003_002_OCEAN_27_001` | `message/field/npc_0003_002_OCEAN_27.msg` | 2 | no constant

- `MES_npc_0003_002_OCEAN_29_003` | `message/field/npc_0003_002_OCEAN_29.msg` | 2 | no constant

- `MES_npc_0003_002_OCEAN_SHOP_01_006` | `message/field/npc_0003_002_OCEAN_SHOP_01.msg` | 2 | constant

- `MES_npc_0003_002_OCEAN_SHOP_01_009` | `message/field/npc_0003_002_OCEAN_SHOP_01.msg` | 2 | constant

- `MES_npc_0003_002_OCEAN_SHOP_01_012` | `message/field/npc_0003_002_OCEAN_SHOP_01.msg` | 2 | constant

- `MES_npc_0003_002_OCEAN_SHOP_01_015` | `message/field/npc_0003_002_OCEAN_SHOP_01.msg` | 2 | constant

- `MES_npc_0003_002_OCEAN_SHOP_01_018` | `message/field/npc_0003_002_OCEAN_SHOP_01.msg` | 2 | constant

- `MES_npc_0003_003_OCEAN_01_009` | `message/field/npc_0003_003_OCEAN_01.msg` | 2 | no constant

- `MES_npc_0003_003_OCEAN_03_009` | `message/field/npc_0003_003_OCEAN_03.msg` | 2 | no constant

- `MES_npc_0003_003_OCEAN_04_010` | `message/field/npc_0003_003_OCEAN_04.msg` | 2 | no constant

- `MES_npc_0003_003_OCEAN_12_001` | `message/field/npc_0003_003_OCEAN_12.msg` | 2 | no constant

- `MES_npc_0003_003_OCEAN_15_005` | `message/field/npc_0003_003_OCEAN_15.msg` | 3 | no constant

- `MES_npc_0003_003_OCEAN_INN_01_003` | `message/field/npc_0003_003_OCEAN_INN_01.msg` | 2 | no constant

- `MES_npc_0003_003_OCEAN_INN_02_001` | `message/field/npc_0003_003_OCEAN_INN_02.msg` | 2 | no constant

- `MES_npc_0003_004_OCEAN_03_002` | `message/field/npc_0003_004_OCEAN_03.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_009_01_002` | `message/field/npc_0004_001_PAGAN_009_01.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_021_01_000_02` | `message/field/npc_0004_001_PAGAN_021_01.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_023_01_001` | `message/field/npc_0004_001_PAGAN_023_01.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_032_01_000_00` | `message/field/npc_0004_001_PAGAN_032_01.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_002` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_011` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_029_00` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_038` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_044` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_047` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_051` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_061` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_079` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_099` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_106` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_116` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_122` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_134` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_143` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_EDENI_188` | `message/field/npc_0004_001_PAGAN_EDENI.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_INN_01_015` | `message/field/npc_0004_001_PAGAN_INN_01.msg` | 2 | no constant

- `MES_npc_0004_001_PAGAN_SHOP_01_014` | `message/field/npc_0004_001_PAGAN_SHOP_01.msg` | 3 | constant

- `MES_npc_0004_001_PAGAN_SHOP_01_015` | `message/field/npc_0004_001_PAGAN_SHOP_01.msg` | 3 | constant

- `MES_npc_0004_001_PAGAN_SHOP_01_016` | `message/field/npc_0004_001_PAGAN_SHOP_01.msg` | 5 | constant

- `MES_npc_0004_001_PAGAN_SHOP_01_017` | `message/field/npc_0004_001_PAGAN_SHOP_01.msg` | 3 | constant

- `MES_npc_0004_001_PAGAN_SHOP_01_018` | `message/field/npc_0004_001_PAGAN_SHOP_01.msg` | 5 | constant

- `MES_npc_0004_001_PAGAN_SHOP_02_004` | `message/field/npc_0004_001_PAGAN_SHOP_02.msg` | 2 | constant

- `MES_npc_0005_001_MOUNT_10_01_004` | `message/field/npc_0005_001_MOUNT_10_01.msg` | 2 | no constant

- `MES_npc_0005_002_MOUNT_24_01_011` | `message/field/npc_0005_002_MOUNT_24_01.msg` | 2 | no constant

- `MES_npc_0005_002_MOUNT_33_01_001` | `message/field/npc_0005_002_MOUNT_33_01.msg` | 2 | no constant

- `MES_npc_0005_003_MOUNT_19_01_001_00` | `message/field/npc_0005_003_MOUNT_19_01.msg` | 2 | no constant

- `MES_npc_0005_003_MOUNT_19_01_004_00` | `message/field/npc_0005_003_MOUNT_19_01.msg` | 2 | no constant

- `MES_npc_0005_003_MOUNT_SHOP_02_006` | `message/field/npc_0005_003_MOUNT_SHOP_02.msg` | 2 | constant

- `MES_npc_0011_001_INN_01_009` | `message/field/npc_0011_001_INN_01.msg` | 2 | no constant

- `MES_npc_0011_001_INN_04_001` | `message/field/npc_0011_001_INN_04.msg` | 2 | no constant

- `MES_npc_0011_007_BARRACK_11_000_01` | `message/field/npc_0011_007_BARRACK_11.msg` | 2 | no constant

- `MES_npc_0011_008_CHURCH_01_001` | `message/field/npc_0011_008_CHURCH_01.msg` | 2 | no constant

- `MES_npc_0011_010_MADOUKI_01_001_00` | `message/field/npc_0011_010_MADOUKI_01.msg` | 2 | no constant

- `MES_npc_0011_010_MADOUKI_01_006` | `message/field/npc_0011_010_MADOUKI_01.msg` | 2 | no constant

- `MES_npc_0011_010_MADOUKI_01_01_109` | `message/field/npc_0011_010_MADOUKI_01_01.msg` | 2 | no constant

- `MES_npc_0011_010_MADOUKI_01_01_116` | `message/field/npc_0011_010_MADOUKI_01_01.msg` | 2 | no constant

- `MES_npc_0011_010_MADOUKI_01_01_136` | `message/field/npc_0011_010_MADOUKI_01_01.msg` | 2 | no constant

- `MES_npc_0012_002_BAR_02_01_003` | `message/field/npc_0012_002_BAR_02_01.msg` | 2 | no constant

- `MES_npc_0013_002_BAR_01_01_902` | `message/field/npc_0013_002_BAR_01_01.msg` | 2 | no constant

- `MES_npc_0013_002_BAR_03_005` | `message/field/npc_0013_002_BAR_03.msg` | 2 | no constant

- `MES_npc_0014_003_WEAPON_01_001` | `message/field/npc_0014_003_WEAPON_01.msg` | 2 | no constant

- `MES_npc_ACTIVIST_000_00_KING` | `message/field/npc_0001_002_KING_003_01.msg` | 2 | no constant

- `MES_npc_ACTIVIST_000_00_MOUNT` | `message/field/npc_0015_002_BAR_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_000_00_OCEAN` | `message/field/npc_0003_003_OCEAN_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_004_KING` | `message/field/npc_0001_002_KING_003_01.msg` | 2 | no constant

- `MES_npc_ACTIVIST_004_MOUNT` | `message/field/npc_0015_002_BAR_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_004_OCEAN` | `message/field/npc_0003_003_OCEAN_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_010_KING` | `message/field/npc_0001_002_KING_003_01.msg` | 2 | no constant

- `MES_npc_ACTIVIST_010_MOUNT` | `message/field/npc_0015_002_BAR_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_010_OCEAN` | `message/field/npc_0003_003_OCEAN_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_017_KING` | `message/field/npc_0001_002_KING_003_01.msg` | 2 | no constant

- `MES_npc_ACTIVIST_017_OCEAN` | `message/field/npc_0003_003_OCEAN_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_028_01_KING` | `message/field/npc_0001_002_KING_003_01.msg` | 2 | no constant

- `MES_npc_ACTIVIST_028_01_MOUNT` | `message/field/npc_0015_002_BAR_ACTIVIST.msg` | 2 | no constant

- `MES_npc_ACTIVIST_028_01_OCEAN` | `message/field/npc_0003_003_OCEAN_ACTIVIST.msg` | 2 | no constant

- `MES_npc_BONUS_004_KING` | `message/field/npc_0001_002_KING_16.msg` | 2 | no constant

- `MES_npc_BONUS_004_MOUNT` | `message/field/npc_0005_002_MOUNT_BONUS.msg` | 2 | no constant

- `MES_npc_BONUS_004_OCEAN` | `message/field/npc_0003_004_OCEAN_002_01.msg` | 2 | no constant

- `MES_npc_FARMER_004_CLIFF` | `message/field/npc_0002_003_CLIFF_002_01.msg` | 2 | no constant

- `MES_npc_FARMER_004_PAGAN` | `message/field/npc_0004_001_PAGAN_003_01.msg` | 2 | no constant

- `MES_npc_FARMER_010_CLIFF` | `message/field/npc_0002_003_CLIFF_002_01.msg` | 2 | no constant

- `MES_npc_FARMER_010_PAGAN` | `message/field/npc_0004_001_PAGAN_003_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_006_CLIFF` | `message/field/npc_0002_001_CLIFF_007_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_006_KING` | `message/field/npc_0001_001_KING_004_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_006_MOUNT` | `message/field/npc_0005_003_MOUNT_FOLKTALE.msg` | 2 | no constant

- `MES_npc_FOLKTALE_006_OCEAN` | `message/field/npc_0003_003_OCEAN_004_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_036_CLIFF` | `message/field/npc_0002_001_CLIFF_007_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_036_KING` | `message/field/npc_0001_001_KING_004_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_036_MOUNT` | `message/field/npc_0005_003_MOUNT_FOLKTALE.msg` | 2 | no constant

- `MES_npc_FOLKTALE_036_OCEAN` | `message/field/npc_0003_003_OCEAN_004_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_058_CLIFF` | `message/field/npc_0002_001_CLIFF_007_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_058_KING` | `message/field/npc_0001_001_KING_004_01.msg` | 2 | no constant

- `MES_npc_FOLKTALE_058_MOUNT` | `message/field/npc_0005_003_MOUNT_FOLKTALE.msg` | 2 | no constant

- `MES_npc_FOLKTALE_058_OCEAN` | `message/field/npc_0003_003_OCEAN_004_01.msg` | 2 | no constant

- `MES_npc_GOLIARD_004_KING` | `message/field/npc_0001_003_KING_004_01.msg` | 2 | no constant

- `MES_npc_GOLIARD_004_MOUNT` | `message/field/npc_0005_004_MOUNT_001_01.msg` | 2 | no constant

- `MES_npc_GOLIARD_004_OCEAN` | `message/field/npc_0003_004_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_00_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_00_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_00_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_MOUNT` | `message/field/npc_0005_002_MOUNT_HEATHEN.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_002_PAGAN` | `message/field/npc_0004_001_PAGAN_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_00_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_00_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_00_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_MOUNT` | `message/field/npc_0005_002_MOUNT_HEATHEN.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_008_PAGAN` | `message/field/npc_0004_001_PAGAN_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_00_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_00_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_00_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_MOUNT` | `message/field/npc_0005_002_MOUNT_HEATHEN.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_016_PAGAN` | `message/field/npc_0004_001_PAGAN_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_00_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_00_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_00_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_CLIFF` | `message/field/npc_0002_001_CLIFF_004_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_KING` | `message/field/npc_0001_002_KING_002_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_MOUNT` | `message/field/npc_0005_002_MOUNT_HEATHEN.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_OCEAN` | `message/field/npc_0003_003_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_HEATHEN_032_PAGAN` | `message/field/npc_0004_001_PAGAN_002_01.msg` | 2 | no constant

- `MES_npc_MUSICIAN_004_00` | `message/field/npc_0013_002_BAR_MUSICIAN.msg` | 2 | no constant

- `MES_npc_MUSICIAN_005` | `message/field/npc_0013_002_BAR_MUSICIAN.msg` | 3 | no constant

- `MES_npc_MUSICIAN_005_01` | `message/field/npc_0013_002_BAR_MUSICIAN.msg` | 4 | no constant

- `MES_npc_NEWS_General_Caution_01` | `message/field/npc_0011_001_INN_03.msg` | 2 | no constant

- `MES_npc_QUEST_002_001_015` | `message/field/npc_QUEST_002_001.msg` | 2 | no constant

- `MES_npc_QUEST_003_001_002` | `message/field/npc_QUEST_003_001.msg` | 2 | no constant

- `MES_npc_QUEST_005_001_002` | `message/field/npc_QUEST_005_001.msg` | 2 | no constant

- `MES_npc_QUEST_006_001_002` | `message/field/npc_QUEST_006_001.msg` | 2 | no constant

- `MES_npc_QUEST_027_003_004` | `message/field/npc_QUEST_027_003.msg` | 2 | no constant

- `MES_npc_QUEST_027_003_008` | `message/field/npc_QUEST_027_003.msg` | 2 | no constant

- `MES_npc_QUEST_027_004_004` | `message/field/npc_QUEST_027_004.msg` | 3 | no constant

- `MES_npc_QUEST_041_001_014` | `message/field/npc_QUEST_041_001.msg` | 2 | no constant

- `MES_npc_QUEST_041_001_037` | `message/field/npc_QUEST_041_001.msg` | 3 | no constant

- `MES_npc_QUEST_043_001_068` | `message/field/npc_QUEST_043_001.msg` | 2 | no constant

- `MES_npc_QUEST_060_001_037` | `message/field/npc_QUEST_060_001.msg` | 2 | no constant

- `MES_npc_QUEST_060_001_101` | `message/field/npc_QUEST_060_001.msg` | 2 | no constant

- `MES_npc_QUEST_062_001_070` | `message/field/npc_QUEST_062_001.msg` | 2 | no constant

- `MES_npc_QUEST_062_002_003` | `message/field/npc_QUEST_062_002.msg` | 3 | no constant

- `MES_npc_QUEST_062_002_016` | `message/field/npc_QUEST_062_002.msg` | 2 | no constant

- `MES_npc_QUEST_062_002_022` | `message/field/npc_QUEST_062_002.msg` | 2 | no constant

- `MES_npc_QUEST_062_002_026` | `message/field/npc_QUEST_062_002.msg` | 2 | no constant

- `MES_npc_QUEST_062_002_026_00` | `message/field/npc_QUEST_062_002.msg` | 3 | no constant

- `MES_npc_QUEST_062_002_034` | `message/field/npc_QUEST_062_002.msg` | 2 | no constant

- `MES_npc_QUEST_064_001_049` | `message/field/npc_QUEST_064_001.msg` | 2 | no constant

- `MES_npc_QUEST_064_001_080` | `message/field/npc_QUEST_064_001.msg` | 2 | no constant

- `MES_npc_QUEST_067_001_066` | `message/field/npc_QUEST_067_001.msg` | 2 | no constant

- `MES_npc_QUEST_068_001_073` | `message/field/npc_QUEST_068_001.msg` | 2 | no constant

- `MES_npc_QUEST_068_001_101` | `message/field/npc_QUEST_068_001.msg` | 2 | no constant

- `MES_npc_QUEST_070_001_056` | `message/field/npc_QUEST_070_001.msg` | 2 | no constant

- `MES_npc_QUEST_092_001_064` | `message/field/npc_QUEST_092_001.msg` | 2 | no constant

- `MES_npc_QUEST_092_001_101` | `message/field/npc_QUEST_092_001.msg` | 2 | no constant

- `MES_npc_QUEST_111_001_034` | `message/field/npc_QUEST_111_001.msg` | 3 | no constant

- `MES_npc_QUEST_111_001_062` | `message/field/npc_QUEST_111_001.msg` | 2 | no constant

- `MES_npc_QUEST_111_001_070` | `message/field/npc_QUEST_111_001.msg` | 3 | no constant

- `MES_npc_QUEST_114_001_030` | `message/field/npc_QUEST_114_001.msg` | 2 | no constant

- `MES_npc_QUEST_114_001_056` | `message/field/npc_QUEST_114_001.msg` | 2 | no constant

- `MES_npc_QUEST_114_001_101` | `message/field/npc_QUEST_114_001.msg` | 2 | no constant

- `MES_npc_QUEST_115_001_019` | `message/field/npc_QUEST_115_001.msg` | 2 | no constant

- `MES_npc_QUEST_120_001_034` | `message/field/npc_QUEST_120_001.msg` | 2 | no constant

- `MES_npc_TAROT_005_CLIFF` | `message/field/npc_0002_001_CLIFF_003_01.msg` | 2 | no constant

- `MES_npc_TAROT_005_KING` | `message/field/npc_0001_001_KING_002_01.msg` | 2 | no constant

- `MES_npc_TAROT_005_MOUNT` | `message/field/npc_0005_003_MOUNT_005_01.msg` | 2 | no constant

- `MES_npc_TAROT_005_OCEAN` | `message/field/npc_0003_001_OCEAN_001_01.msg` | 2 | no constant

- `MES_npc_Watashi_001_OCEAN_01` | `message/field/npc_0003_001_OCEAN_08.msg` | 6 | no constant

- `MES_npc_Watashi_001_OCEAN_02` | `message/field/npc_0003_002_OCEAN_12.msg` | 6 | no constant

- `MES_npc_Watashi_001_OCEAN_03` | `message/field/npc_0003_002_OCEAN_13.msg` | 6 | no constant

- `MES_npc_Watashi_001_OCEAN_04` | `message/field/npc_0003_003_OCEAN_11.msg` | 6 | no constant

- `MES_npc_Watashi_001_OCEAN_05` | `message/field/npc_0003_003_OCEAN_20.msg` | 6 | no constant

- `MES_npc_Watashi_001_OCEAN_06` | `message/field/npc_0003_003_OCEAN_23.msg` | 6 | no constant

- `MES_npc_Watashi_001_OCEAN_07` | `message/field/npc_0003_004_OCEAN_01.msg` | 6 | no constant

- `MES_npc_Watashi_001_OCEAN_08` | `message/field/dng_npc_D07_01_03.msg` | 6 | no constant

- `MES_npc_Watashi_002` | `message/field/npc_Watashi.msg` | 4 | constant

- `MES_npc_Watashi_008_OCEAN_01` | `message/field/npc_0003_001_OCEAN_08.msg` | 4 | no constant

- `MES_npc_Watashi_008_OCEAN_02` | `message/field/npc_0003_002_OCEAN_12.msg` | 4 | no constant

- `MES_npc_Watashi_008_OCEAN_03` | `message/field/npc_0003_002_OCEAN_13.msg` | 4 | no constant

- `MES_npc_Watashi_008_OCEAN_04` | `message/field/npc_0003_003_OCEAN_11.msg` | 4 | no constant

- `MES_npc_Watashi_008_OCEAN_05` | `message/field/npc_0003_003_OCEAN_20.msg` | 4 | no constant

- `MES_npc_Watashi_008_OCEAN_06` | `message/field/npc_0003_003_OCEAN_23.msg` | 4 | no constant

- `MES_npc_Watashi_008_OCEAN_07` | `message/field/npc_0003_004_OCEAN_01.msg` | 4 | no constant

- `MES_npc_Watashi_009_OCEAN_01` | `message/field/npc_0003_001_OCEAN_08.msg` | 5 | no constant

- `MES_npc_Watashi_009_OCEAN_02` | `message/field/npc_0003_002_OCEAN_12.msg` | 5 | no constant

- `MES_npc_Watashi_009_OCEAN_03` | `message/field/npc_0003_002_OCEAN_13.msg` | 5 | no constant

- `MES_npc_Watashi_009_OCEAN_04` | `message/field/npc_0003_003_OCEAN_11.msg` | 5 | no constant

- `MES_npc_Watashi_009_OCEAN_05` | `message/field/npc_0003_003_OCEAN_20.msg` | 5 | no constant

- `MES_npc_Watashi_009_OCEAN_06` | `message/field/npc_0003_003_OCEAN_23.msg` | 5 | no constant

- `MES_npc_Watashi_009_OCEAN_07` | `message/field/npc_0003_004_OCEAN_01.msg` | 5 | no constant

- `MES_playspot_Reading_Gallica_02` | `message/field/playspot_0030_001_CAR01_01.msg` | 2 | no constant

- `MES_playspot_Reading_Gallica_06` | `message/field/playspot_0030_001_CAR01_01.msg` | 2 | no constant

- `MES_q01_100_001_023_02` | `message/event/quest/q01_100_001.msg` | 2 | no constant

- `MEScol_Sleep_02` | `message/field/fld_AccessPoint.msg` | 2 | no constant

- `MEScommon_AKADEMEIA_CHOICE_00` | `message/field/common_0016_001_AKADEMEIA_01.msg` | 2 | constant

- `MEScommon_AKADEMEIA_CHOICE_01` | `message/field/common_0016_001_AKADEMEIA_01.msg` | 2 | constant

- `MEScommon_AKADEMEIA_TUTORIAL_GURA_02` | `message/field/common_0016_001_AKADEMEIA_01.msg` | 2 | constant

- `MESini_SPOT01_SHOP01_end_sel` | `message/field/ini_0050_001_SPOT_01.msg` | 3 | no constant

- `MESini_SPOT04_SHOP01_end_sel` | `message/field/ini_0050_004_SPOT_04.msg` | 2 | no constant

- `MESini_SPOT04_SHOP02_q19` | `message/field/ini_0050_004_SPOT_04.msg` | 5 | no constant

- `MESini_SPOT08_SHOP01_end_sel` | `message/field/ini_0050_008_SPOT_08.msg` | 2 | no constant

- `MESini_after_dungeon_explore_sel` | `message/field/ini_0031_001_TRAVEL_01.msg` | 2 | no constant

- `MSG_TV_SYSTEM_003` | `message/system/System_Network.msg` | 2 | no constant

- `System_GameOver_04` | `message/system/System_Message.msg` | 5 | no constant

- `System_GameOver_07` | `message/system/System_Message.msg` | 2 | no constant

- `System_GameOver_08` | `message/system/System_Message.msg` | 2 | no constant

- `System_GameOver_09` | `message/system/System_Message.msg` | 3 | no constant

- `System_GameOver_10` | `message/system/System_Message.msg` | 4 | no constant

- `System_GameOver_11` | `message/system/System_Message.msg` | 3 | no constant

- `System_GameOver_12` | `message/system/System_Message.msg` | 3 | no constant

- `System_GameOver_13` | `message/system/System_Message.msg` | 3 | no constant

- `System_GameOver_14` | `message/system/System_Message.msg` | 3 | no constant

- `System_GameOver_battle_choice` | `message/system/System_Message.msg` | 3 | no constant

- `System_GameOver_common` | `message/system/System_Message.msg` | 10 | no constant

- `System_GameOver_common_2` | `message/system/System_Message.msg` | 15 | constant

- `System_Option_98` | `message/system/System_Message.msg` | 2 | no constant

- `Title_System_14` | `message/system/Title_System.msg` | 2 | no constant

- `col_0031_001_TRAVEL_01_Bath_15` | `message/field/col_0031_001_TRAVEL_01.msg` | 2 | no constant

- `dinner_unique_b_02_09` | `message/event/daily/dinner_unique.msg` | 8 | no constant

- `f02_FieldTalk_Rank01_002` | `message/event/follower/f02_FieldTalk.msg` | 3 | constant

- `f02_FieldTalk_Rank02_009` | `message/event/follower/f02_FieldTalk.msg` | 3 | constant

- `f02_FieldTalk_Rank03_003` | `message/event/follower/f02_FieldTalk.msg` | 3 | constant

- `f02_FieldTalk_Rank04_002` | `message/event/follower/f02_FieldTalk.msg` | 3 | constant

- `f02_FieldTalk_Rank05_007` | `message/event/follower/f02_FieldTalk.msg` | 3 | constant

- `f02_FieldTalk_Rank06_003` | `message/event/follower/f02_FieldTalk.msg` | 3 | constant

- `f02_FieldTalk_Rank07_003` | `message/event/follower/f02_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank01_014` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank01_2nd_002` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank02_006` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank03_002` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank04_002` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank05_001` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank07_OK_005` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank07_OK_008` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f03_FieldTalk_Rank08_002` | `message/event/follower/f03_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank01_OK_005` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank01_OK_009` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank02_003` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank03_002` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank04_002` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank05_002` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank06_002` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank06_OK_003` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f04_FieldTalk_Rank07_002` | `message/event/follower/f04_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank01_003` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank02_002` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank03_002` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank04_OK_005` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank05_OK_007` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank05_OK_010` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank06_2_001` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f05_FieldTalk_Rank07_001` | `message/event/follower/f05_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank01_002` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank02_002` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank03_002` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank04_003` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank05_002` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank05_OK_007` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank06_OK_005` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank06_OK_007` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f07_FieldTalk_Rank07_002` | `message/event/follower/f07_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank01_003` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank02_002` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank03_001` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank04_001` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank05_003` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank05_OK_006` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank06_002` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank07_002` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f08_FieldTalk_Rank07_OK_006` | `message/event/follower/f08_FieldTalk.msg` | 3 | constant

- `f09_FieldTalk_Runk02_003` | `message/event/follower/f09_FieldTalk.msg` | 3 | constant

- `f09_FieldTalk_Runk03_003` | `message/event/follower/f09_FieldTalk.msg` | 3 | constant

- `f09_FieldTalk_Runk04_002` | `message/event/follower/f09_FieldTalk.msg` | 3 | constant

- `f09_FieldTalk_Runk05_001` | `message/event/follower/f09_FieldTalk.msg` | 3 | constant

- `f09_FieldTalk_Runk06_001` | `message/event/follower/f09_FieldTalk.msg` | 3 | constant

- `f09_FieldTalk_Runk07_001` | `message/event/follower/f09_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_FirstTime_002` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_FirstTime_OK_006` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_Rank02_005` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_Rank03_002` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_Rank04_009` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_Rank05_002` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_Rank06_OK_005` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_Rank06_OK_009` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f10_FieldTalk_Rank07_002` | `message/event/follower/f10_FieldTalk.msg` | 3 | constant

- `f11_FieldTalk_Rank04_OK_004` | `message/event/follower/f11_FieldTalk.msg` | 3 | constant

- `f11_FieldTalk_Rank05_OK_004` | `message/event/follower/f11_FieldTalk.msg` | 3 | constant

- `f11_FieldTalk_Rank05_OK_006` | `message/event/follower/f11_FieldTalk.msg` | 3 | constant

- `f11_FieldTalk_Rank06_002` | `message/event/follower/f11_FieldTalk.msg` | 3 | constant

- `f11_FieldTalk_Rank07_002` | `message/event/follower/f11_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank00_3rd_002` | `message/event/follower/f12_FieldTalk.msg` | 2 | no constant

- `f12_FieldTalk_Rank02_002` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank02_OK_003` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank03_001` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank04_OK_003` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank05_002` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank06_002` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank07_007` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank07_OK_005` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank08_003` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f12_FieldTalk_Rank4_005` | `message/event/follower/f12_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank02_002` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank03_002` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank04_002` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank05_OK_004` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank05_OK_006` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank06_004` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank07_002` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f13_FieldTalk_Rank08_002` | `message/event/follower/f13_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank02_002` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank03_001` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank04_003` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank05_002` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank05_OK_004` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank06_001` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank07_OK_005` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank07_OK_008` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `f14_FieldTalk_Rank08_002` | `message/event/follower/f14_FieldTalk.msg` | 3 | constant

- `morning_Journey_destination_000` | `message/event/daily/morning_status.msg` | 2 | no constant

- `morning_Journey_destination_100` | `message/event/daily/morning_status.msg` | 3 | no constant

- `morning_Journey_destination_199` | `message/event/daily/morning_status.msg` | 3 | no constant
