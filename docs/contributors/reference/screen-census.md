# Screen census

Every UI screen class in game build 548ddc95's type information, and how far the mod speaks each (#1917).
Class names, module offsets and counts only. Do not edit by hand; regenerate it from the repository root:

```sh
dotnet run --project tools/Metaphor.ScreenCensus -- [--exe <METAPHOR.exe>] [--sessions <sessions folder>]
```

A screen class is a class in the exe whose run-time type information has `SingleChoiceBase@ope@ui@app`
among its bases and that no other class derives from: the class a cursor owner on screen has, as the
cursor log's `screen=` names it. Classes outside that set that the mod speaks are listed too, marked
`other`. The tool reads the exe on disk, as `RttiName` and `tools/ghidra/MetaphorQuery.java` read the
same layouts; a test (`ScreenCensusTests`) fails when a feature speaks a class this page lacks or a row's
status no longer matches the mod. Without `--sessions`, the sessions field is kept as it was. Other
lists join on the class through `CensusPage.Parse`, as the prompt catalogue (#1918) can for its
unvoiced prompts.

- **voiced**: a feature claims it in `KnownScreens.All`, and the evidence is the member that declares it;
  or a feature reaches it under another name or by a key and says so with `[CoversScreen]`, and the
  evidence names that feature.
- **partly**: the mod's code names it (a cursor read, a question, a feature's own list) but no feature
  claims it: something on it may be said, and its focus is the unknown-screen position ("n of total");
  the evidence is the files that name it.
- **unhandled**: nothing in the mod names it; if it opens, only the unknown-screen position is said.

The page has no totals and one line per entry, a blank line between screens, so two pull requests that
voice different screens merge without a conflict (#1953); the tool prints the totals when it runs.

## The mod's own screen names, not classes

- `details:skills`
- `slots:load`
- `slots:save`

## Screens

Sessions counted: 29 play sessions whose logs name a screen class; each entry's last field says how many named it.

Each entry is the class | its status | the mod's evidence | its type information | sessions.

- `?$ConfigMenuChoicePcT@$0HG@@ope@ui@app` | voiced | `SettingsFocus.Screens (System settings)` | choice, vtable 0x1822a60 | 18

- `?$ConfigMenuChoicePcT@$0HH@@ope@ui@app` | voiced | `SettingsFocus.Screens (Sound settings)` | choice, vtable 0x1822e20 | 8

- `?$ConfigMenuChoicePcT@$0HI@@ope@ui@app` | voiced | `SettingsFocus.Screens (Graphics settings)` | choice, vtable 0x18231e0 | 8

- `?$ConfigMenuChoicePcT@$0HJ@@ope@ui@app` | voiced | `SettingsFocus.Screens (Display settings)` | choice, vtable 0x18235a0 | 7

- `?$ConfigTopChoicePc@VConfigTopChoicePcLayout@ui@app@@@ope@ui@app` | voiced | `SettingsFocus.ListInPlay (Settings)` | choice, vtable 0x18253e0 | 7

- `?$ConfigTopChoicePc@VConfigTopChoicePcLayoutInit@ui@app@@@ope@ui@app` | voiced | `SettingsFocus.List (Settings)` | choice, vtable 0x1825cb0 | 22

- `AcademiaClassChangeConfirm@ope@ui@app` | voiced | `ArchetypeChangeFocus.Screen (Archetype change)` | choice, vtable 0x21f6860 | 1

- `AcademiaClassDetailChoice@ope@ui@app` | voiced | `NewSkillFocus covers it (details:skills)` | choice, vtable 0x21f42f8 | 0

- `AcademiaClassDetailLearnChoice@ope@ui@app` | voiced | `NewSkillFocus covers it (details:skills)` | choice, vtable 0x21f4fd8 | 0

- `AcademiaClassGetCharaSel@ope@ui@app` | voiced | `ArchetypeTreeFocus.CharacterPick (Archetype Tree)` | choice, vtable 0x21eac68 | 8

- `AcademiaClassSelectChoice@ope@ui@app` | partly | `named in Metaphor.Features.Menus/ArchetypeTreeScreens.cs` | choice, vtable 0x21f7130 | 0

- `AcademiaCustomSkillCharaSel@ope@ui@app` | voiced | `SkillInheritFocus.Characters (Inherit skills)` | choice, vtable 0x21ea398 | 0

- `AcademiaCustomSkillChoice@ope@ui@app` | voiced | `SkillInheritFocus.Skills (Skill to inherit)` | choice, vtable 0x21f3710 | 0

- `AcademiaPurchaseNumSelectChoicePersona@ope@ui@app` | voiced | `ExperimentCountFocus.Screen (How many to make)` | choice, vtable 0x21fc330 | 0

- `AcademiaSelectCustomSlot@ope@ui@app` | voiced | `SkillInheritFocus.Slots (Skill slot)` | choice, vtable 0x21f4008 | 0

- `AcademiaShopChoicePersona@ope@ui@app` | voiced | `SpecialExperimentsFocus.Masks (Masks to make)` | choice, vtable 0x21f8bf8 | 0

- `AcademiaShopChoiceSummon@ope@ui@app` | voiced | `SpecialExperimentsFocus.Vessels (Vessels to make)` | choice, vtable 0x21f97c8 | 0

- `AcademiaShopConfirmChoicePersona@ope@ui@app` | voiced | `SpecialExperimentsFocus.MaskConfirm (Make this mask?)` | choice, vtable 0x21fa808 | 0

- `AcademiaShopConfirmChoiceSummon@ope@ui@app` | voiced | `SpecialExperimentsFocus.VesselConfirm (Make this vessel?)` | choice, vtable 0x21fb3c8 | 0

- `AcademiaShopTopChoice@ope@ui@app` | voiced | `SpecialExperimentsFocus.Top (Special Experiments)` | choice, vtable 0x21f59b0 | 0

- `AcademiaTopChoice@ope@ui@app` | voiced | `AkademeiaMenuFocus.Screen (Akademeia)` | choice, vtable 0x21f2e18 | 0

- `BTL_AnalyzeChoice@ope@ui@app` | voiced | `BattleAnalyzeFocus.Screen (Analyse)` | choice, vtable 0x21cc200 | 6

- `BTL_ClassChange@ope@ui@app` | voiced | `NewSkillFocus covers it (details:skills)` | choice, vtable 0x21cac48 | 0

- `BTL_Comfirm@ope@ui@app` | voiced | `BattleConfirmFocus.Confirm (Confirm)` | choice, vtable 0x21c7308 | 0

- `BTL_CommandSelectChoice@ope@ui@app` | voiced | `CommandWheel covers it (the command wheel key)` | choice, vtable 0x21c95c8 | 0

- `BTL_ItemSelect@ope@ui@app` | voiced | `BattleListFocus.ItemList (Items)` | choice, vtable 0x21cb608 | 13

- `BTL_OrderMove@ope@ui@app` | voiced | `BattleMoveFocus.Screen (Move)` | choice, vtable 0x21cd700 | 0

- `BTL_OrderPartyBattleMember@ope@ui@app` | voiced | `BattleScreens.Party (Party)` | choice, vtable 0x21cec28 | 4

- `BTL_OrderPartyChgSynthesis@ope@ui@app` | voiced | `BattleListFocus.PartySynthesisList (Party Synthesis)` | choice, vtable 0x21d0a70 | 0

- `BTL_OrderPartyReserve@ope@ui@app` | voiced | `BattleScreens.Reserve (Reserve)` | choice, vtable 0x21cf530 | 3

- `BTL_OrderTactics@ope@ui@app` | voiced | `BattleOrderFocus.Tactics (Tactics)` | choice, vtable 0x21ce348 | 3

- `BTL_OrderTop@ope@ui@app` | voiced | `BattleOrderFocus.Orders (Orders)` | choice, vtable 0x21ccb30 | 11

- `BTL_RewindComfirm@ope@ui@app` | voiced | `BattleConfirmFocus.Retry (Retry)` | choice, vtable 0x21c69f8 | 1

- `BTL_SkillSelect@ope@ui@app` | voiced | `BattleListFocus.SkillList (Skills)` | choice, vtable 0x21c9fe8 | 22

- `BTL_SyentesisSkillList@ope@ui@app` | voiced | `BattleListFocus.SynthesisList (Synthesis)` | choice, vtable 0x21cfea0 | 8

- `BountyCounterChoice@ope@ui@app` | voiced | `BountyCounterFocus.Screen (Bounty counter)` | choice, vtable 0x21fd150 | 0

- `CalendarChoice@ope@ui@app` | voiced | `CalendarFocus.Screen (Calendar)` | choice, vtable 0x21d4228 | 6

- `CampQuestChoice@ope@ui@app` | voiced | `QuestFocus.List (Quests)` | choice, vtable 0x21e1150 | 7

- `CampQuestDetailChoice@ope@ui@app` | voiced | `QuestFocus.Detail (Quest detail)` | choice, vtable 0x21e1a58 | 4

- `CommonTalkChoice@ope@ui@app` | voiced | `UnknownScreenFocus.DialogueChoice (Dialogue choice)` | choice, vtable 0x21c60e8 | 28

- `CommonWarningChoiceWithLayout@ope@ui@app` | voiced | `WarningBoxFocus.Screen (Warning)` | choice, vtable 0x21c57f0 | 2

- `ConfigBrightnessChoice@ope@ui@app` | voiced | `SettingsFocus.Brightness (Screen brightness)` | choice, vtable 0x21d5668 | 5

- `ConfigMenuChoiceKeyConfig@ope@ui@app` | voiced | `SettingsFocus.KeyConfig (Key Configuration)` | choice, vtable 0x1820e28 | 14

- `CookingChoice@ope@ui@app` | voiced | `CookingFocus.Screen (Cooking)` | choice, vtable 0x21fe768 | 0

- `CookingComfirmChoice@ope@ui@app` | voiced | `CookingConfirmFocus.Screen (Cook this?)` | choice, vtable 0x21ff908 | 0

- `CookingNumberSelectChoice@ope@ui@app` | voiced | `CookingQuantityFocus.Screen (How many to cook)` | choice, vtable 0x21ff038 | 0

- `CooperationDetailChoice@ope@ui@app` | voiced | `FollowerDetailFocus.Screen (Follower details)` | choice, vtable 0x21d70e0 | 0

- `CooperationMenuChoice@ope@ui@app` | voiced | `FollowerFocus.List (Followers)` | choice, vtable 0x21d6810 | 8

- `CooperationSkillMenuChoice@ope@ui@app` | voiced | `FollowerAbilityFocus.Screen (Abilities)` | choice, vtable 0x21d7cf0 | 0

- `EquipCharaSelChoice@ope@ui@app` | voiced | `EquipmentFocus.Characters (Equipment)` | choice, vtable 0x21eb940 | 14

- `EquipClassDetailChoice@ope@ui@app` | voiced | `NewSkillFocus covers it (details:skills)` | choice, vtable 0x21dc988 | 0

- `EquipMenuClassChange@ope@ui@app` | voiced | `EquipArchetypeFocus.Screen (Change archetype)` | choice, vtable 0x21db7e8 | 1

- `EquipMenuClassChangeConfirm@ope@ui@app` | voiced | `YesNoDialogFocus.ClassChange (Change equipment)` | choice, vtable 0x21dc698 | 1

- `EquipMenuItemList@ope@ui@app` | voiced | `EquipmentFocus.Items (Equipment items)` | choice, vtable 0x21daf18 | 10

- `EquipPartsChoice@ope@ui@app` | voiced | `EquipmentFocus.Slots (Equipment slots)` | choice, vtable 0x21da558 | 12

- `EquipSwapCharaSelChoice@ope@ui@app` | voiced | `EquipmentFocus.Swap (Equipment swap)` | choice, vtable 0x21ec500 | 6

- `GlossaryChoice@ope@ui@app` | voiced | `MemorandumEntryFocus.Screen (Memorandum entry)` | choice, vtable 0x21de878 | 4

- `GlossaryListChoice@ope@ui@app` | voiced | `MemorandumListFocus.Screen (Memorandum)` | choice, vtable 0x21ddcb8 | 8

- `HumanParamChoice@ope@ui@app` | unhandled | none | choice, vtable 0x21e53b0 | 0

- `InstantMenuChoice@ope@ui@app` | voiced | `QuickMenuFocus.Screen (Quick menu)` | choice, vtable 0x21e6b88 | 25

- `InstantStoryChoice@ope@ui@app` | voiced | `StoryListFocus.QuickScreen (Story)` | choice, vtable 0x21e8fe0 | 3

- `InstantTutorialChoice@ope@ui@app` | voiced | `TutorialListFocus.QuickScreen (Tutorials)` | choice, vtable 0x21e7dc8 | 5

- `ItemCharaSelChoice@ope@ui@app` | voiced | `ItemFocus.Target (Item target)` | choice, vtable 0x21ed1f0 | 4

- `ItemMenuChoice@ope@ui@app` | voiced | `ItemFocus.List (Item)` | choice, vtable 0x21df708 | 8

- `ItemMenuClassSelectChoice@ope@ui@app` | voiced | `ItemArchetypeFocus.Screen (Choose archetype)` | choice, vtable 0x21e0028 | 0

- `ItemShopAppraisalChoice@ope@ui@app` | voiced | `ShopAppraisalFocus.Screen (Appraisal)` | choice, vtable 0x2201ea8 | 1

- `ItemShopChoice@ope@ui@app` | voiced | `ShopFocus.List (Shop items)` | choice, vtable 0x2200938 | 8

- `ItemShopConfirmChoice@ope@ui@app` | voiced | `ShopFocus.Confirm (Shop confirm)` | choice, vtable 0x2202ad0 | 8

- `ItemShopDispelChoice@ope@ui@app` | voiced | `ShopPurifyFocus.Screen (Purify)` | choice, vtable 0x22021e8 | 0

- `ItemShopMenuChoice@ope@ui@app` | voiced | `ShopFocus.Top (Shop)` | choice, vtable 0x2201270 | 8

- `PurchaseNumSelectChoice@ope@ui@app` | partly | `named in Metaphor.Core/Menus/ShopRows.cs` | choice, vtable 0x2201b90 | 3

- `RecruitmentPlaceChoice@ope@ui@app` | voiced | `RecruitmentMenuFocus.Screen (Recruitment menu)` | choice, vtable 0x21fdc98 | 0

- `ResultClassDetail@ope@ui@app` | voiced | `NewSkillFocus covers it (details:skills)` | choice, vtable 0x21d32c8 | 0

- `ResultDistributionPointChoice@ope@ui@app` | voiced | `LevelUpFocus.Screen (Level up)` | choice, vtable 0x21d9540 | 4

- `RootMenuChoice@ope@ui@app` | voiced | `MainMenuFocus.Screen (Menu)` | choice, vtable 0x21e2830 | 25

- `ShopCharaSelChoice@ope@ui@app` | voiced | `ShopEquipPickFocus.Screen (Who equips it)` | choice, vtable 0x21edc98 | 0

- `ShopItemShopResultAppr@ope@ui@app` | voiced | `ShopResultsFocus.Screen (Items received)` | choice, vtable 0x2202dc0 | 0

- `SkillCharaSelChoice@ope@ui@app` | voiced | `SkillFocus.Characters (Skill)` | choice, vtable 0x21eeae8 | 6

- `SkillSelectChoice@ope@ui@app` | voiced | `SkillFocus.Skills (Skill list)` | choice, vtable 0x21e3398 | 5

- `SkillTargetCharaSelChoice@ope@ui@app` | voiced | `SkillFocus.Target (Skill target)` | choice, vtable 0x21ef3b8 | 1

- `SortieMenuChoice@ope@ui@app` | voiced | `PrepScreenFocus.Screen (Prep screen)` | choice, vtable 0x21f2250 | 0

- `StatusCharaSelChoice@ope@ui@app` | voiced | `PartyFocus.Party (Party)` | choice, vtable 0x21f0080 | 12

- `StatusDistributionPointChoice@ope@ui@app` | voiced | `StatusPointsFocus.Screen (Distribute points)` | choice, vtable 0x21d8c20 | 0

- `StatusMenuChoice@ope@ui@app` | voiced | `PartyFocus.Status (Status)` | choice, vtable 0x21e3b50 | 0

- `StatusMenuClassDetailChoice@ope@ui@app` | voiced | `NewSkillFocus covers it (details:skills)` | choice, vtable 0x21e3e68 | 0

- `SystemMenuChoice@ope@ui@app` | voiced | `SystemMenuFocus.Screen (System)` | choice, vtable 0x21e6268 | 24

- `SystemStoryChoice@ope@ui@app` | voiced | `StoryListFocus.Screen (Story)` | choice, vtable 0x21e8710 | 3

- `SystemTutorialChoice@ope@ui@app` | voiced | `TutorialListFocus.Screen (Tutorials)` | choice, vtable 0x21e74f8 | 6

- `TacticalChangeChoice@ope@ui@app` | voiced | `PartyFocus.Tactics (Tactics)` | choice, vtable 0x21e47f0 | 3

- `TitleChoice@ope@ui@app` | voiced | `TitleMenuFocus.Screen (Title menu)` | choice, vtable 0x21f16b8 | 29

- `TitleConfigBrightnessChoice@ope@ui@app` | voiced | `SettingsFocus.TitleBrightness (Screen brightness)` | choice, vtable 0x21d5968 | 0

- `TitleMenuChoice@ope@ui@app` | unhandled | none | choice, vtable 0x21f10b0 | 0

- `UUIC_Common_CampAudioSelectPc@ui@app` | voiced | `SettingsFocus.AudioList (Audio device)` | other, vtable 0x2250c80 | 0

- `UUIC_Common_CampLanguageSelect@ui@app` | voiced | `SettingsFocus.LanguageList (Text language)` | other, vtable 0x2250f88 | 0

- `UUIC_Common_DifficultySelect@ui@app` | voiced | `DifficultyFocus.Screen (Difficulty)` | other, vtable 0x2251798 | 18

- `YesNoChoiceSample@ope@ui@app` | voiced | `YesNoDialogFocus.Screen (Yes or no)` | choice, vtable 0x21c4918 | 29
