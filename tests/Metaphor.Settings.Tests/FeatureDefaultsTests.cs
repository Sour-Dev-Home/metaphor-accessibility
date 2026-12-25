using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;
using Metaphor.Features.Updates;
using Metaphor.SettingsReference;

namespace Metaphor.Settings.Tests;

/// <summary>A toggle for every feature (#661), declared in its own project (#784): each has its own key, the keys
/// and their places on the page are unique, and every feature is on by default unless it is still being tested.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FeatureDefaultsTests
{
    private static readonly SettingCatalogue Features = AllFeatures.Catalogue();

    private readonly List<string> logged = [];

    [Fact]
    public void NoTwoF2RowsShareAName()
    {
        var rows = PlayerSettings.Rows(Features, []);

        var duplicates = rows.GroupBy(row => row.Spoken, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToList();

        Assert.Empty(duplicates);
    }

    [Fact]
    public void EveryFeatureAndCueHasItsOwnKeySpokenNameAndDescription()
    {
        var keys = Features.Features.Select(SettingKey.Of).ToList();
        var all = keys.Concat(Enum.GetValues<Cue>().Select(cue => SettingKey.Of(cue))).ToList();

        Assert.All(all, key => Assert.False(string.IsNullOrWhiteSpace(key.Spoken)));
        Assert.All(all, key => Assert.False(string.IsNullOrWhiteSpace(key.Description)));
        Assert.Equal(all.Count, all.Select(key => key.Path).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void EveryFeatureEnumIsInTheCatalogue()
    {
        Enum[] declared =
        [
            .. Enum.GetValues<BattleFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<DialogueFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<FieldFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<ExamineFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<SoundFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<WalkFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<MenusFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<CampMenusFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<SettingsMenuFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<UpdatesFeature>().Select(feature => (Enum)feature),
            .. Enum.GetValues<SpeechPolicySetting>().Select(setting => (Enum)setting),
            .. Enum.GetValues<SampledSoundSetting>().Select(setting => (Enum)setting),
            .. Enum.GetValues<Core.Input.RumbleSetting>().Select(setting => (Enum)setting),
        ];

        Assert.Equal(declared.Length, Features.Features.Count);
        Assert.All(declared, feature => Assert.Contains(feature, Features.Features));
    }

    // Passed by ear in the 2026-11-22 session, so they ship on (#622, #193, #733, #254, #730).
    [Fact]
    public void AFeatureThatPassedItsByEarCheckIsOnByDefault()
    {
        Enum[] passed =
        [
            MenusFeature.SaveSlots, CampMenusFeature.Calendar, MenusFeature.SystemMenu, BattleFeature.BattleOutcomes,
            DialogueFeature.ChoiceCount,
        ];

        Assert.All(passed, feature =>
        {
            Assert.False(SettingKey.Of(feature).Testing);
            Assert.True(ModSettings.Defaults.IsOn(feature));
        });
    }

    // Passed by ear in the 2026-11-23 session, so they ship on (#770, #772, #767, #736).
    [Fact]
    public void AFeatureThatPassedTheSecondByEarCheckIsOnByDefault()
    {
        Enum[] passed =
        [
            MenusFeature.LearnedSettingValues, FieldFeature.StunCallouts, BattleFeature.BattleEnemyKeys,
            MenusFeature.ShopMenu, DialogueFeature.WindowCloseStop, DialogueFeature.TermNames,
        ];

        Assert.All(passed, feature =>
        {
            Assert.False(SettingKey.Of(feature).Testing);
            Assert.True(ModSettings.Defaults.IsOn(feature));
        });
    }

    // Passed by ear in the 2026-11-23 evening session, so they ship on.
    [Fact]
    public void AFeatureThatPassedTheThirdByEarCheckIsOnByDefault()
    {
        Enum[] passed =
        [
            MenusFeature.ReturnToTitleQuestion, DialogueFeature.ChoiceDelay, DialogueFeature.ButtonNames,
            MenusFeature.NameReadBack, FieldFeature.CameraTilt, MenusFeature.BattleOrderMenu,
            MenusFeature.BattleListViews, CampMenusFeature.ItemMenu, CampMenusFeature.QuestList,
            CampMenusFeature.FollowerList,
            BattleFeature.BattleStart, BattleFeature.BattleBanners,
        ];

        Assert.All(passed, feature =>
        {
            Assert.False(SettingKey.Of(feature).Testing);
            Assert.True(ModSettings.Defaults.IsOn(feature));
        });
    }

    // Passed by ear on 2026-11-24, so they ship on; battleAffinities ships untested on the maintainer's decision.
    [Fact]
    public void AFeatureThatPassedTheFourthByEarCheckIsOnByDefault()
    {
        Enum[] passed =
        [
            DialogueFeature.DialogueKeys, FieldFeature.CornerAdvice, FieldFeature.GuidancePause,
            FieldFeature.ShoulderHold, FieldFeature.ObjectiveGuidance, SoundFeature.WallTones,
            FieldFeature.FieldStrikes, MenusFeature.AutosaveNotice, CampMenusFeature.ArchetypeTree,
            MenusFeature.SettingsMenu, MenusFeature.KeyHelp, MenusFeature.SettingsHelp, MenusFeature.BattleItemTabs,
            BattleFeature.BattleAffinities, BattleFeature.BattleBannerNames,
        ];

        Assert.All(passed, feature =>
        {
            Assert.False(SettingKey.Of(feature).Testing);
            Assert.True(ModSettings.Defaults.IsOn(feature));
        });
    }

    // Passed by ear on 2026-11-29 (Debug, main cd3a2886, build 548ddc95, #1036, #215, #218), so they ship on.
    [Fact]
    public void TheSkillPartyAndPadStopFeaturesPassedByEarAndAreOnByDefault()
    {
        Enum[] passed = [MenusFeature.PadSpeechStop, CampMenusFeature.SkillMenu, CampMenusFeature.PartyMenu];

        Assert.All(passed, feature =>
        {
            Assert.False(SettingKey.Of(feature).Testing);
            Assert.True(ModSettings.Defaults.IsOn(feature));
        });
    }

    // Passed by ear on 2026-11-29 (Debug, main b6f85a8f, build 548ddc95, #1156), so pickups ship on.
    [Fact]
    public void PickupsPassedByEarAndAreOnByDefault()
    {
        Assert.False(SettingKey.Of(FieldFeature.Pickups).Testing);
        Assert.True(ModSettings.Defaults.IsOn(FieldFeature.Pickups));
    }

    // #1783: graduated for the first stable release (chapter 1 to the first boss); the release run decides (#949, #1306).
    [Fact]
    public void ExamineObjectsAndOpenedChestsAreOnByDefault()
    {
        Assert.False(SettingKey.Of(ExamineFeature.ExamineObjects).Testing);
        Assert.True(ModSettings.Defaults.IsOn(ExamineFeature.ExamineObjects));
        Assert.False(SettingKey.Of(ExamineFeature.OpenedChests).Testing);
        Assert.True(ModSettings.Defaults.IsOn(ExamineFeature.OpenedChests));
    }

    // Passed by ear on 2026-11-29 (#1085, #1165), so the navigation sound files ship on.
    [Fact]
    public void NavigationSoundFilesPassedByEarAndAreOnByDefault()
    {
        Assert.False(SettingKey.Of(SoundFeature.SoundFiles).Testing);
        Assert.True(ModSettings.Defaults.IsOn(SoundFeature.SoundFiles));
    }

    // Passed by ear on 2026-11-29 (#1084, #1137), so the F2 sound library ships on.
    [Fact]
    public void SoundLibraryPassedByEarAndIsOnByDefault()
    {
        Assert.False(SettingKey.Of(MenusFeature.SoundLibrary).Testing);
        Assert.True(ModSettings.Defaults.IsOn(MenusFeature.SoundLibrary));
    }

    // #2493: the maintainer judged the chapter 1 descriptions with the pauses on (2026-12-23), so they ship on.
    [Fact]
    public void MovieDescriptionPausesAreOnByDefaultWithTheDescriptions()
    {
        Assert.False(SettingKey.Of(DialogueFeature.MovieCuePauses).Testing);
        Assert.True(ModSettings.Defaults.IsOn(DialogueFeature.MovieCuePauses));
        Assert.True(ModSettings.Defaults.IsOn(DialogueFeature.SceneDescriptions));
    }

    // #1151: every sound default is 10 up from before, capped at 100; a player's saved values still win.
    [Fact]
    public void EverySoundDefaultVolumeIsTenAboveTheOldOne()
    {
        var defaults = ModSettings.Defaults;

        Assert.Equal(60, defaults.SoundCueVolume);
        Assert.Equal(70, SonarLimits.LoudestSlider.Default);
        Assert.Equal(14, SonarLimits.QuietestSlider.Default);
        Assert.Equal(100, WallLimits.Loudness.Default);
        Assert.Equal(95, RoutePingLimits.Loudness.Default);
        Assert.Equal(100, new SoundLibraryEntry("x", "x", "x").Volume);
        Assert.Equal(95, SoundLibraryEntries.All.Single(e => e.Channel == ToneChannel.Guidance).Volume);
    }

    // By-ear passes recorded on #193, #1271, #692, #1093, #262, #622, #217, #937, #1412 and #1104 (2026-11-24 to
    // 2026-12-04, game build 548ddc95), so each ships on (#1165). Saved player values still win.
    // Passed by ear in run 3, 2026-12-05 (#1704), so it ships on (#1165). Saved player values still win.
    [Fact]
    public void EnemyAwarenessIsOnByDefault()
    {
        Assert.False(SettingKey.Of(FieldFeature.EnemyAwareness).Testing);
        Assert.True(ModSettings.Defaults.IsOn(FieldFeature.EnemyAwareness));
    }

    [Theory]
    [InlineData(BattleFeature.BattleHpMp)]
    [InlineData(BattleFeature.BattleRankUps)]
    [InlineData(BattleFeature.BattleSkillCosts)]
    public void MoreBattleFeaturesThatPassedByEarAreOnByDefault(BattleFeature feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    [Theory]
    [InlineData(CampMenusFeature.CalendarMonth)]
    [InlineData(CampMenusFeature.CalendarEvents)]
    [InlineData(MenusFeature.DifficultyDescriptions)]
    [InlineData(MenusFeature.BattleConfirms)]
    [InlineData(MenusFeature.SaveSlotDetails)]
    [InlineData(CampMenusFeature.EquipmentMenu)]
    [InlineData(MenusFeature.BattleItemCounts)]
    [InlineData(CampMenusFeature.StatusExpToNext)]
    [InlineData(CampMenusFeature.SkillMenuCosts)]
    public void MenusFeaturesThatPassedByEarAreOnByDefault(Enum feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    // The Memorandum list's titles passed by ear 2026-12-05 run 3 (Debug, build 548ddc95, Steam 18330018; #1087), so
    // they ship on; an opened entry's text is new and stays testing.
    [Fact]
    public void TheMemorandumListPassedByEarAndIsOnByDefault()
    {
        Assert.False(SettingKey.Of(MenusFeature.MemorandumList).Testing);
        Assert.True(ModSettings.Defaults.IsOn(MenusFeature.MemorandumList));
        Assert.False(SettingKey.Of(MenusFeature.MemorandumEntries).Testing);
        Assert.True(ModSettings.Defaults.IsOn(MenusFeature.MemorandumEntries));
    }

    // #1783: graduated for the first stable release; the level-up confirm's missing question is #1578.
    [Theory]
    [InlineData(CampMenusFeature.LevelUpPoints)]
    [InlineData(CampMenusFeature.EquipmentRank)]
    public void FeaturesGraduatedForTheFirstStableReleaseAreOnByDefault(Enum feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    // By-ear passes of 2026-12-05 (Debug, build 548ddc95, Steam 18330018, two runs), so each ships on (#1165).
    [Theory]
    [InlineData(BattleFeature.BattleScreenOrder)]
    [InlineData(BattleFeature.BattlePartyScreen)]
    [InlineData(BattleFeature.BattleReserveHealth)]
    public void BattleFeaturesThatPassedByEarOn20261205AreOnByDefault(BattleFeature feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    [Theory]
    [InlineData(SoundFeature.SightZones)]
    public void FieldFeaturesThatPassedByEarOn20261205AreOnByDefault(Enum feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    // By ear 2026-12-15 (dev mode, build 548ddc95): "sounds good" on the boost line (#1165).
    [Fact]
    public void BattleStatChangesPassedByEarOn20261215AndIsOnByDefault()
    {
        Assert.False(SettingKey.Of(BattleFeature.BattleStatChanges).Testing);
        Assert.True(ModSettings.Defaults.IsOn(BattleFeature.BattleStatChanges));
    }

    [Fact]
    public void APlayerWhoTurnedBattleStatChangesOffKeepsItOff()
    {
        var settings = ModSettings.Parse("""{"speech":{"battleStatChanges":false}}""", Features, logged.Add);

        Assert.False(settings.IsOn(BattleFeature.BattleStatChanges));
    }

    // By ear 2026-12-17 (main a46f2960 and 416221a8, build 548ddc95), chapter 1 to Grand Trad (#2149, #1165).
    [Theory]
    [InlineData(FieldFeature.GuidanceResume)]
    [InlineData(WalkFeature.RouteCrossings)]
    [InlineData(ExamineFeature.ShutDoors)]
    [InlineData(DialogueFeature.RestMenu)]
    [InlineData(CampMenusFeature.ArchetypeDetails)]
    [InlineData(CampMenusFeature.ArchetypeChange)]
    [InlineData(BattleFeature.BattleWearOffs)]
    [InlineData(FieldFeature.TimedRun)]
    [InlineData(CampMenusFeature.StatusPoints)]
    public void ChapterOneFeaturesThatPassedByEarOn20261217AreOnByDefault(Enum feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    [Fact]
    public void APlayerWhoTurnedGuidanceResumeOffKeepsItOff()
    {
        var settings = ModSettings.Parse("""{"field":{"guidanceResume":false}}""", Features, logged.Add);

        Assert.False(settings.IsOn(FieldFeature.GuidanceResume));
    }

    [Fact]
    public void DoorDestinationsPassedByEarOn20261205AndIsOnByDefault()
    {
        Assert.False(SettingKey.Of(ExamineFeature.DoorDestinations).Testing);
        Assert.True(ModSettings.Defaults.IsOn(ExamineFeature.DoorDestinations));
    }

    // #2130: on for a fresh player without testing or dev mode; the objective line itself stays silent for a fight with no flag (BattleObjectiveLineTests).
    [Fact]
    public void TheBattleObjectiveIsOnByDefaultAndAPlayerWhoTurnedItOffKeepsItOff()
    {
        Assert.False(SettingKey.Of(BattleFeature.BattleObjective).Testing);
        Assert.True(ModSettings.Defaults.IsOn(BattleFeature.BattleObjective));
        var settings = ModSettings.Parse("""{"speech":{"battleObjective":false}}""", Features, logged.Add);

        Assert.False(settings.IsOn(BattleFeature.BattleObjective));
    }

    // By-ear run 4 of 2026-12-06: P said the place's name where the map has no description (#698, #1165).
    [Fact]
    public void AreaDescriptionPassedByEarOn20261206AndIsOnByDefault()
    {
        Assert.False(SettingKey.Of(FieldFeature.AreaDescription).Testing);
        Assert.True(ModSettings.Defaults.IsOn(FieldFeature.AreaDescription));
    }

    [Fact]
    public void MenusFeaturesThatPassedByEarOn20261205AreOnByDefault()
    {
        Assert.False(SettingKey.Of(CampMenusFeature.ArchetypeTreeDescription).Testing);
        Assert.True(ModSettings.Defaults.IsOn(CampMenusFeature.ArchetypeTreeDescription));
        Assert.False(SettingKey.Of(SettingsMenuFeature.KeyRebinding).Testing);
        Assert.True(ModSettings.Defaults.IsOn(SettingsMenuFeature.KeyRebinding));
    }

    // #1783: graduated for the first stable release (the enemy list's numbering order is #750, #1447).
    [Theory]
    [InlineData(BattleFeature.BattleEnemyList)]
    [InlineData(BattleFeature.BattleActionLines)]
    public void BattleFeaturesGraduatedForTheFirstStableReleaseAreOnByDefault(BattleFeature feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    // #1783: kept testing for the first stable release: a no-op (battleResultsText), a guessed distance
    // (squadBattleCue), or an open bug (voiceHold #1091, pauseInSettings #1483).
    [Fact]
    public void FeaturesKeptTestingForTheFirstStableReleaseStayOff()
    {
        Enum[] kept = [BattleFeature.BattleResultsText, FieldFeature.SquadBattleCue, SpeechPolicySetting.VoiceHold,
            SettingsMenuFeature.FieldPauseInSettings,
            // Not reached in chapter 1: left as they were.
            SoundFeature.HeightPan, FieldFeature.NearbyHeight, MenusFeature.QuickMenuHelpOnFocus,
            WalkFeature.CursorNorthUp, WalkFeature.CursorListener, WalkFeature.CursorWalls, WalkFeature.CursorWalk];

        Assert.All(kept, feature =>
        {
            Assert.True(SettingKey.Of(feature).Testing);
            Assert.False(ModSettings.Defaults.IsOn(feature));
        });
    }

    // LB with the D-pad passed by ear on 2026-11-24 (build 2fdf9f63, #811), so the enemy pad chords ship on.
    [Fact]
    public void TheEnemyPadChordsPassedByEarAndAreOnByDefault()
    {
        Assert.False(SettingKey.Of(BattleFeature.BattleEnemyPad).Testing);
        Assert.True(ModSettings.Defaults.IsOn(BattleFeature.BattleEnemyPad));
    }

    // Passed by ear on 2026-11-30 (#772, #1094, #1088, #923, #1200; main 53c3c73b), so each ships on (#1165).
    [Theory]
    [InlineData(BattleFeature.BattleTurnLine)]
    [InlineData(BattleFeature.BattleStartStun)]
    [InlineData(BattleFeature.BattleCommandWheel)]
    [InlineData(BattleFeature.BattleSynthesis)]
    public void BattleFeaturesThatPassedByEarAreOnByDefault(BattleFeature feature)
    {
        Assert.False(SettingKey.Of(feature).Testing);
        Assert.True(ModSettings.Defaults.IsOn(feature));
    }

    [Fact]
    public void GearDescriptionsAndTheBlockedBumpPassedByEarAndAreOnByDefault()
    {
        Assert.False(SettingKey.Of(CampMenusFeature.GearDescriptions).Testing);
        Assert.True(ModSettings.Defaults.IsOn(CampMenusFeature.GearDescriptions));
        Assert.False(SettingKey.Of(SoundFeature.BlockedBump).Testing);
        Assert.True(ModSettings.Defaults.IsOn(SoundFeature.BlockedBump));
    }

    // Passed by ear on 2026-11-30 with set 3 and two per kind (#1085, #1165); its mode stays Always.
    [Fact]
    public void TheSonarPassedByEarAndIsOnByDefaultAlways()
    {
        Assert.False(SettingKey.Of(SoundFeature.Sonar).Testing);
        Assert.True(ModSettings.Defaults.IsOn(SoundFeature.Sonar));
        Assert.Equal((int)SonarMode.Always, Sonar.ModeLimit.Default);
    }

    // The maintainer's decision on #1085 (2026-11-30): sound set 3, noise walls, two sonar sounds per kind.
    [Fact]
    public void TheNavigationSoundDefaultsAreSetThreeNoiseWallsAndTwoSonarSoundsPerKind()
    {
        Assert.Equal(3, NavSamples.SoundSet.Default);
        Assert.Equal(WallSound.Noise, WallNoise.From(ModSettings.Defaults));
        Assert.Equal(2, SonarLimits.PerKindSlider.Default);
    }

    [Fact]
    public void AFeatureIsOffInANormalInstallExactlyWhenItsKeyMarksItTesting()
    {
        Assert.All(Features.Features, feature =>
            Assert.Equal(!SettingKey.Of(feature).Testing, ModSettings.Defaults.IsOn(feature)));
        Assert.All(Enum.GetValues<Cue>().Where(cue => !SettingKey.Of(cue).OffByDefault),
            cue => Assert.Equal(new CueSetting(true, 100), ModSettings.Defaults.Sound(cue)));
    }

    // #2486: the noticed and gave-up sounds are off for a fresh player, whose enemy awareness (the spoken line) stays on;
    // a player who saved either one on keeps it.
    [Fact]
    public void AFreshPlayerHearsNeitherEnemyAwarenessSoundButStillGetsTheSpokenLine()
    {
        var fresh = ModSettings.Defaults;
        var kept = ModSettings.Parse(
            """{ "sounds": { "enemyNoticed": { "on": true }, "enemyGaveUp": { "on": true } } }""", Features, logged.Add);

        Assert.True(fresh.IsOn(FieldFeature.EnemyAwareness));
        Assert.All([Cue.EnemyNoticed, Cue.EnemyGaveUp], cue =>
        {
            Assert.Equal(0, CuePlayer.VolumeOf(fresh, cue));
            Assert.True(CuePlayer.VolumeOf(kept, cue) > 0);
        });
        Assert.Empty(logged);
    }

    // #2501: the strike in reach sound is off for a fresh player, as the enemy pulse is enough up close, while the
    // Squad Battle one still plays; a saved "on" plays it, and a saved "off" or volume is kept.
    [Theory]
    [InlineData("{}", false, 100)]
    [InlineData("""{ "sounds": { "strikeInReach": { "on": true } } }""", true, 100)]
    [InlineData("""{ "sounds": { "strikeInReach": { "on": true, "volume": 40 } } }""", true, 40)]
    [InlineData("""{ "sounds": { "strikeInReach": { "on": false } } }""", false, 100)]
    [InlineData("""{ "sounds": { "strikeInReach": { "volume": 40 } } }""", false, 40)]
    public void TheStrikeInReachSoundIsOffUntilTheFileTurnsItOn(string file, bool on, int volume)
    {
        var settings = ModSettings.Parse(file, Features, logged.Add);

        Assert.Equal(new CueSetting(on, volume), settings.Sound(Cue.StrikeInReach));
        Assert.Equal(on, CuePlayer.VolumeOf(settings, Cue.StrikeInReach) > 0);
        Assert.True(CuePlayer.VolumeOf(settings, Cue.SquadBattleInReach) > 0);
        Assert.Empty(logged);
    }

    // #2502: on for everyone, since a player who needs it can't hear why; its own switch turns it off.
    [Theory]
    [InlineData("{}", true)]
    [InlineData("""{ "sounds": { "linesNotSpoken": { "on": false } } }""", false)]
    [InlineData("""{ "soundCues": false }""", false)]
    public void TheLinesNotSpokenWarningIsOnUnlessTheFileTurnsItOff(string file, bool heard)
    {
        var settings = ModSettings.Parse(file, Features, logged.Add);

        Assert.Equal(heard, CuePlayer.VolumeOf(settings, Cue.LinesNotSpoken) > 0);
        Assert.Empty(logged);
    }

    public static TheoryData<string, Enum> OneOff => new()
    {
        { """{ "speech": { "dialogue": false } }""", DialogueFeature.Dialogue },
        { """{ "speech": { "menus": false } }""", MenusFeature.Menus },
        { """{ "speech": { "nameEntry": false } }""", MenusFeature.NameEntry },
        { """{ "speech": { "travelMap": false } }""", CampMenusFeature.TravelMap },
        { """{ "speech": { "placeNames": false } }""", MenusFeature.PlaceNames },
        { """{ "speech": { "updateNotice": false } }""", UpdatesFeature.UpdateNotice },
        { """{ "field": { "nearby": false } }""", FieldFeature.Nearby },
        { """{ "field": { "whereAmI": false } }""", FieldFeature.WhereAmI },
    };

    [Theory]
    [MemberData(nameof(OneOff))]
    public void AFeatureTurnsOffAloneFromItsKey(string json, Enum off)
    {
        var settings = ModSettings.Parse(json, Features, logged.Add);

        Assert.All(Features.Features.Where(feature => !SettingKey.Of(feature).Testing),
            feature => Assert.Equal(!feature.Equals(off), settings.IsOn(feature)));
        Assert.Empty(logged);
    }
}
