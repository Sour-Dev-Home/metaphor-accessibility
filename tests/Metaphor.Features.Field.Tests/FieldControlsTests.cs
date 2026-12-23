using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The field controls (#181): N and L on the keyboard, LB with D-pad Right, Left and Up on the pad, acting and
/// hidden from the game only on the exact press in free roam. A stand-in field and made-up names only.</summary>
[Trait("Category", "Unit")]
public sealed class FieldControlsTests
{
    private const int KeyN = 0x4E;
    private const int KeyL = 0x4C;
    private const int KeyW = 0x57;
    private const int Lb = 0x0400;
    private const int Up = 0x0010;
    private const int Down = 0x0040;
    private const int Left = 0x0080;
    private const int Right = 0x0020;

    // With LB: the nearby list's next and previous, where am I and the guidance beep (#2456).
    private const int NextPad = Right;
    private const int PreviousPad = Left;
    private const int PlacePad = Up;
    private const int GuidePad = Down;
    private const int KeyG = 0x59;
    private const int KeyK = 0x4B;
    private const int KeyJ = 0x4A;
    private const int A = 0x4000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly RecordingCues cues = new();
    private readonly StandInField field = new();
    private readonly FieldPlace place = new(new TextCleaner(TextCleanerRules.None));
    private readonly List<string> log = [];
    private readonly FieldControls controls;
    private long now = 1000;

    public FieldControlsTests()
    {
        controls = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now, log.Add);
        field.View = new FieldView(0, 0, 0, 0,
        [
            new(FieldKind.Door, 0, 0, 900),
            new(FieldKind.Chest, 0, 0, 200),
            new(FieldKind.Person, 500, 0, 0, "Testa"),
        ]);
    }

    private sealed class StandInField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public FieldView? View { get; set; }

        public int? Map { get; set; } = 3;

        public int FreeRoamReads { get; private set; }

        public bool InFreeRoam()
        {
            FreeRoamReads++;
            return Roaming;
        }

        public FieldView? Read() => View;

        public int? MapId() => Map;

        public double? Pitch { get; set; }

        public FieldPose? ReadPose() => View is { } view ? new FieldPose(view.X, view.Y, view.Z, view.Heading, CameraPitch: Pitch) : null;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private void Tap(int buttons)
    {
        controls.Pad(0, buttons, made: true);
        controls.Pad(0, Lb, made: true);
    }

    [Fact]
    public void EachKeyboardReadChecksReachWithNoKeyHeld()
    {
        var reach = new ReachCallouts(field, announcer, () => now);
        var withReach = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now, reach: reach);

        withReach.Keys([]);

        Assert.Equal(
            new Announcement("Chest, in reach", Interrupt: true) { Kind = SpeechKind.Callout }, announcer.Said.Single());
    }

    [Fact]
    public void EachKeyboardReadChecksStunsWithNoKeyHeld()
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Enemy, 0, 0, 400, Stunned: true)]);
        var stuns = new StunCallouts(field, announcer, () => now);
        var withStuns = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now, stuns: stuns);

        withStuns.Keys([]);

        Assert.Equal(new Announcement("Enemy stunned", Interrupt: false), announcer.Said.Single());
    }

    [Fact]
    public void NSpeaksTheWholeListAndIsHidden()
    {
        var handed = controls.Keys([KeyW, KeyN]);

        Assert.Equal([KeyW], handed);
        Assert.Equal(
            new Announcement("3 nearby. Chest, 2 steps ahead, in reach. Testa, 5 steps left. Door, 9 steps ahead", Interrupt: true),
            announcer.Said.Single());
    }

    [Fact]
    public void HoldingNSpeaksOnceUntilItIsLetGo()
    {
        controls.Keys([KeyN]);
        controls.Keys([KeyN]);
        controls.Keys([]);
        controls.Keys([KeyN]);

        Assert.Equal(2, announcer.Said.Count);
    }

    // Characterization (#722): when a field binding is pressed, pinned before the shared key press.

    [Fact]
    public void ASecondPadMirroringAStepChordStepsOnce()
    {
        controls.Pad(0, Lb | NextPad, made: true);
        controls.Pad(1, Lb | NextPad, made: true);
        controls.Pad(0, Lb | NextPad, made: true);

        Assert.Equal(["1 of 3. Chest, 2 steps ahead, in reach"], Said());
    }

    [Fact]
    public void TheStepChordAndTheStepKeyHeldTogetherAreOneStep()
    {
        controls.Pad(0, Lb | NextPad, made: true);
        controls.Keys([KeyK]);
        controls.Pad(0, Lb, made: true);
        controls.Keys([KeyK]);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void AZeroSlotInTheKeysHoldsAnUnboundNearbyKeyAndReachesTheGame()
    {
        var unbound = new FieldControls(
            FieldBindings.Default with { NearbyKey = 0 }, field, place, announcer, cues, () => now, log.Add);

        Assert.Equal([0], unbound.Keys([0]));
        Assert.StartsWith("3 nearby.", announcer.Said.Single().Text, StringComparison.Ordinal);
    }

    [Fact]
    public void LbWithRightStepsThroughTheListAndWraps()
    {
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        Tap(Lb | PreviousPad);

        Assert.Equal(
        [
            "1 of 3. Chest, 2 steps ahead, in reach",
            "2 of 3. Testa, 5 steps left",
            "3 of 3. Door, 9 steps ahead",
            "1 of 3. Chest, 2 steps ahead, in reach",
            "3 of 3. Door, 9 steps ahead",
        ], Said());
    }

    [Fact]
    public void AStepAfterAPauseStartsAgainAtTheNearest()
    {
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        now += FieldControls.StepMemoryMilliseconds + 1;
        Tap(Lb | NextPad);

        Assert.StartsWith("1 of 3.", Said().Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void PreviousWithNoListStartsAtTheFarthest()
    {
        Tap(Lb | PreviousPad);

        Assert.Equal("3 of 3. Door, 9 steps ahead", Said().Single());
    }

    [Fact]
    public void OnlyTheChordsDpadButtonIsHidden()
    {
        Assert.Equal(Lb | A, controls.Pad(0, Lb | NextPad | A, made: true));
        Assert.Equal(Down, controls.Pad(0, Down, made: true));
        Assert.Equal(Lb, controls.Pad(0, Lb, made: true));
    }

    [Fact]
    public void OutsideFreeRoamEverythingReachesTheGameAndNothingIsSaid()
    {
        field.Roaming = false;

        Assert.Equal(Lb | NextPad, controls.Pad(0, Lb | NextPad, made: true));
        Assert.Equal([KeyN, KeyL], controls.Keys([KeyN, KeyL]));
        Assert.Empty(announcer.Said);
    }

    // #1539: just after a map loads the input lock closes the field gate while the game's camera still reads L, so the
    // first press reached the game. In the field's idle scene the held key is kept back, and it acts once the gate opens.
    [Fact]
    public void AHeldKeyIsKeptFromTheGameInTheFieldWhileTheGateIsShut()
    {
        var fieldIdle = true;
        var gated = new FieldControls(
            FieldBindings.Default, field, place, announcer, cues, () => now, fieldIdle: () => fieldIdle);
        field.Roaming = false;

        Assert.Equal([KeyW], gated.Keys([KeyL, KeyW]));
        Assert.Empty(announcer.Said);

        fieldIdle = false;
        Assert.Equal([KeyL, KeyW], gated.Keys([KeyL, KeyW]));

        fieldIdle = true;
        field.Roaming = true;
        Assert.Equal([KeyW], gated.Keys([KeyL, KeyW]));
        Assert.Single(announcer.Said);
    }

    [Fact]
    public void ThePressFiresWhenFreeRoamComesWhileHeldOnlyAfterALetGo()
    {
        field.Roaming = false;
        controls.Keys([KeyN]);
        field.Roaming = true;
        controls.Keys([KeyN]);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void FreeRoamIsReadOnlyWhileABindingIsHeld()
    {
        controls.Pad(0, Lb | A, made: true);
        controls.Keys([KeyW]);
        controls.Pad(0, Lb | NextPad, made: false);

        Assert.Equal(0, field.FreeRoamReads);
    }

    [Fact]
    public void LAndLbWithUpSayThePlace()
    {
        place.Observe(new MessageFileCompiled("EN/message/MapName.msg", 4, "@Map_00\n{\nTestshire\n}\n"));
        place.LookedUp(FieldPlace.MapNameEntry, 0, mapId: 3);

        Assert.Equal([], controls.Keys([KeyL]));
        controls.Keys([]);
        Assert.Equal(Lb, controls.Pad(0, Lb | PlacePad, made: true));

        Assert.Equal(["Testshire", "Testshire"], Said());
    }

    [Fact]
    public void WhereAmIAddsTheCurrentMission()
    {
        var started = false;
        var withMission = new FieldControls(
            FieldBindings.Default, field, place, announcer, cues, () => now, mission: Mission(() => started));
        place.Observe(new MessageFileCompiled("EN/message/MapName.msg", 4, "@Map_00\n{\nTestshire\n}\n"));

        withMission.Keys([KeyL]);
        withMission.Keys([]);
        place.LookedUp(FieldPlace.MapNameEntry, 0, mapId: 3);
        started = true;
        withMission.Keys([KeyL]);

        Assert.Equal(["Place not known yet. Mission: Rest", "Testshire. Mission: Reach mock harbour"], Said());
    }

    [Fact]
    public void EachKeyAndPadReadLooksForANewMission()
    {
        var started = false;
        var withMission = new FieldControls(
            FieldBindings.Default, field, place, announcer, cues, () => now, mission: Mission(() => started));

        withMission.Keys([]);
        started = true;
        now += 1000;
        withMission.Pad(0, 0, made: true);
        withMission.Pad(0, 0, made: true);

        Assert.Equal(["Mission: Reach mock harbour"], Said());
    }

    // A mission line whose one made-up mission starts when started says so.
    private MissionLine Mission(Func<bool> started)
    {
        var library = new MessageLibrary();
        library.Compiled("@MissionText_Test_01\n{\nReach mock harbour\n}\n@MissionText_Test_02\n{\nRest\n}\n");
        MainMissionRow[] rows =
        [
            new(0x1165, MessageLibrary.LabelHash("MissionText_Test_02")),
            new(0x1166, MessageLibrary.LabelHash("MissionText_Test_01")),
        ];
        return new MissionLine(
            flag => flag == 0x1165 || (flag == 0x1166 && started()), () => rows, library,
            new TextCleaner(TextCleanerRules.None), announcer, () => now, new FreeRoamGate(field));
    }

    [Fact]
    public void WhereAmILogsTheMainMissionFlagsWhenItCanReadThem()
    {
        HashSet<int> set = [0x1170, 0x1190];
        var withFlags = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now, log.Add,
            storyFlag: flag => set.Contains(flag));

        withFlags.Keys([KeyL]);
        controls.Keys([]);
        controls.Keys([KeyL]);

        Assert.EndsWith(" mainFlags=0x1190,0x1170", log[0], StringComparison.Ordinal);
        Assert.DoesNotContain("mainFlags", log[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownPlaceOrUnreadableFieldSaysSo()
    {
        field.View = null;

        controls.Keys([KeyL]);
        controls.Keys([KeyN]);

        Assert.Equal(["Place not known yet", "Can't read the field"], Said());
    }

    // #2450: with clock hours on, N's rows say each thing's hour before its steps.
    [Fact]
    public void WithClockHoursNSaysEachHour()
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Chest, 0, 0, 400), new(FieldKind.Door, 300, 0, 0)]);
        var clocked = new FieldControls(
            () => FieldBindings.Default, feature => feature is not FieldFeature.Compass, field, place, announcer, cues,
            () => now);

        clocked.Keys([KeyN]);

        Assert.Equal("2 nearby. Door, 9 o'clock, 3 steps. Chest, 12 o'clock, 4 steps", Said().Single());
    }

    [Fact]
    public void NothingNearbySaysSo()
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Enemy, 0, 0, (float)Nearby.Radius * 2)]);

        controls.Keys([KeyN]);

        Assert.Equal("Nothing nearby", Said().Single());
    }

    [Fact]
    public void TheNearbyRadiusSettingChangesTheList()
    {
        // #931: a thing 40 steps away is out of the default 30-step list, in a 50-step one, and a 10-step one drops a
        // thing 20 steps away. The limit comes from the settings file, as the module reads it.
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Chest, 0, 0, 4000), new(FieldKind.Door, 0, 0, 2000)]);
        FieldControls WithRadius(string json) => new(
            () => FieldBindings.Default, _ => true, field, place, announcer, cues, () => now,
            nearbyRadius: () => Nearby.RadiusFrom(Parse(json)));

        var wide = Parse("""{ "limits": { "field": { "nearbyRadius": 50 } } }""");
        var narrow = Parse("""{ "limits": { "field": { "nearbyRadius": 10 } } }""");

        Assert.Equal(Nearby.Radius, Nearby.RadiusFrom(Parse("{}")));
        Assert.Equal(Nearby.MaxRadius, Nearby.RadiusFrom(Parse("""{ "limits": { "field": { "nearbyRadius": 999 } } }""")));
        Assert.Single(Nearby.List(field.View, radius: Nearby.RadiusFrom(Parse("{}"))));
        Assert.Equal(2, Nearby.List(field.View, radius: Nearby.RadiusFrom(wide)).Count);

        WithRadius("{}").Keys([KeyN]);
        var defaultSaid = Said().Single();
        WithRadius("""{ "limits": { "field": { "nearbyRadius": 50 } } }""").Keys([KeyN]);
        Assert.NotEqual(defaultSaid, Said().ElementAt(1));
        WithRadius("""{ "limits": { "field": { "nearbyRadius": 5 } } }""").Keys([KeyN]);
        Assert.Equal("Nothing nearby", Said().ElementAt(2));
        Assert.Empty(Nearby.List(field.View, radius: Nearby.RadiusFrom(narrow)));
    }

    // Each half of the field controls has its own setting (#661): one off leaves its keys to the game, says nothing,
    // and leaves the other working.
    private static ModSettings Parse(string json) =>
        ModSettings.Parse(json, SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });

    // Field controls whose settings are read from the file text, as the field module reads them (#784).
    private FieldControls Gated(string json)
    {
        var settings = Parse(json);
        return new FieldControls(
            () => FieldBindings.Default, feature => settings.IsOn(feature), field, place, announcer, cues, () => now);
    }

    // The camera-tilt line (#828) ends "where am I" only while its testing setting is on. Its warnings speak through
    // their own announcer here (the module gates them by the setting).
    private FieldControls Tilted(string json, IAnnouncer? warnings = null)
    {
        var settings = Parse(json);
        field.Pitch = -Math.PI / 4;
        var tilt = new TiltWarning(field, warnings ?? new RecordingAnnouncer(), () => now, () => TiltLimits.Default);
        return new FieldControls(
            () => FieldBindings.Default, feature => settings.IsOn(feature), field, place, announcer, cues, () => now,
            tilt: tilt);
    }

    [Fact]
    public void WhereAmIEndsWithTheCameraTiltWhenItIsOn()
    {
        Tilted("""{ "field": { "cameraTilt": true } }""").Keys([KeyL]);

        // #856: the tilt is its own queued line, so the reader pauses between it and the place and mission line, which
        // ends with a full stop (#192).
        Assert.Equal(
            [
                new Announcement("Place not known yet.", Interrupt: true),
                new Announcement("Camera looking down, 45 degrees", Interrupt: false),
            ],
            announcer.Said);
    }

    private sealed class FixedCalendar : Metaphor.Core.IGameCalendar
    {
        public Metaphor.Core.GameDate? Today() => Metaphor.Core.GameDate.From(1, 1, 3);

        public int? DaysLeft() => null;

        public int? Weather() => null;
    }

    // The HUD date (#192) ends "where am I" only while its testing setting is on.
    private FieldControls Dated(string json)
    {
        var settings = Parse(json);
        var library = new MessageLibrary();
        library.Compiled("@System_General_Week_02\n{\nWatersday\n}\n@System_General_Time_04\n{\nAfternoon\n}\n");
        var date = new HudDate(
            new FixedCalendar(), library, new TextCleaner(TextCleanerRules.None), new RecordingAnnouncer(),
            new FreeRoamGate(field), () => now);
        return new FieldControls(
            () => FieldBindings.Default, feature => settings.IsOn(feature), field, place, announcer, cues, () => now,
            date: date);
    }

    [Fact]
    public void WhereAmIEndsWithTheDateWhileTheHudDateIsOn()
    {
        Dated("""{ "field": { "hudDate": true } }""").Keys([KeyL]);

        // #192 (2026-12-04): the mission and the weekday ran together, so the date is its own queued line, as the tilt
        // is (#856), and the line before it ends with a full stop, as the maintainer asked.
        Assert.Equal(
            [
                new Announcement("Place not known yet.", Interrupt: true),
                new Announcement("Watersday, month 6, day 2, Afternoon", Interrupt: false),
            ],
            announcer.Said);
    }

    // #2308: a name that already ends a sentence gets no full stop of its own before the date.
    [Theory]
    [InlineData("Testshire?")]
    [InlineData("Testshire!")]
    [InlineData("Testshire.")]
    public void WhereAmIAddsNoFullStopToALineThatAlreadyEndsASentence(string name)
    {
        place.Observe(new MessageFileCompiled("EN/message/MapName.msg", 4, $"@Map_00\n{{\n{name}\n}}\n"));
        place.LookedUp(FieldPlace.MapNameEntry, 0, mapId: 3);

        Dated("""{ "field": { "hudDate": true } }""").Keys([KeyL]);

        Assert.Equal([name, "Watersday, month 6, day 2, Afternoon"], Said());
    }

    // #2308: an empty place name is no name, so the line before the date is never empty.
    [Fact]
    public void WhereAmIWithAnEmptyPlaceNameSaysThePlaceIsNotKnownBeforeTheDate()
    {
        place.Observe(new MessageFileCompiled("EN/message/MapName.msg", 4, "@Map_00\n{\n\n}\n"));
        place.LookedUp(FieldPlace.MapNameEntry, 0, mapId: 3);

        Dated("""{ "field": { "hudDate": true } }""").Keys([KeyL]);

        Assert.Equal(["Place not known yet.", "Watersday, month 6, day 2, Afternoon"], Said());
    }

    [Fact]
    public void WhereAmIEndsWithTheDatesCountdown()
    {
        var settings = Parse("""{ "field": { "hudDate": true } }""");
        var library = new MessageLibrary();
        var date = new HudDate(
            new FixedCalendar(), library, new TextCleaner(TextCleanerRules.None), new RecordingAnnouncer(),
            new FreeRoamGate(field), () => now, countdown: _ => "8 days left");
        new FieldControls(
            () => FieldBindings.Default, feature => settings.IsOn(feature), field, place, announcer, cues, () => now,
            date: date).Keys([KeyL]);

        Assert.Equal(["Place not known yet.", "month 6, day 2. 8 days left"], Said());
    }

    [Fact]
    public void WhereAmILeavesOutTheDateWhileTheHudDateIsOff()
    {
        Dated("""{ "field": { "hudDate": false } }""").Keys([KeyL]);

        Assert.Equal(["Place not known yet"], Said());
    }

    [Fact]
    public void WhereAmILeavesOutTheCameraTiltWhileItIsOff()
    {
        Tilted("""{ "field": { "cameraTilt": false } }""").Keys([KeyL]);

        Assert.Equal(["Place not known yet"], Said());
    }

    [Fact]
    public void EachKeyboardReadChecksTheCameraTilt()
    {
        Tilted("""{ "field": { "cameraTilt": true } }""", announcer).Keys([]);

        Assert.Equal(new Announcement("Camera looking down", Interrupt: false), announcer.Said.Single());
    }

    // #650: the list says "above" and "below" only while its testing setting is on.
    [Theory]
    [InlineData(true, "1 nearby. Door, 5 steps ahead, above")]
    [InlineData(false, "1 nearby. Door, 5 steps ahead")]
    public void TheListSaysHeightOnlyWhileItsSettingIsOn(bool on, string said)
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Door, 0, 500, 500)]);

        Gated($$"""{ "field": { "nearbyHeight": {{(on ? "true" : "false")}}, "compass": false } }""").Keys([KeyN]);

        Assert.Equal([said], Said());
    }

    // #700: compass points only while their testing setting is on; the list and the step both use them.
    [Theory]
    [InlineData(true, "1 nearby. Door, 5 steps west")]
    [InlineData(false, "1 nearby. Door, 5 steps ahead")]
    public void TheListSaysCompassPointsOnlyWhileTheirSettingIsOn(bool on, string said)
    {
        field.View = new FieldView(0, 0, 0, Math.PI / 2, [new(FieldKind.Door, 500, 0, 0)]);

        Gated($$"""{ "field": { "compass": {{(on ? "true" : "false")}} } }""").Keys([KeyN]);

        Assert.Equal([said], Said());
    }

    [Fact]
    public void LbWithRightSaysCompassPointsWhileTheirSettingIsOn()
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Door, -500, 0, 0)]);
        var gated = Gated("""{ "field": { "compass": true } }""");

        gated.Pad(0, Lb | NextPad, made: true);

        Assert.Equal(["1 of 1. Door, 5 steps east"], Said());
    }

    [Fact]
    public void LbWithRightSaysHeightWhileItsSettingIsOn()
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Door, 0, -500, 500)]);
        var gated = Gated("""{ "field": { "nearbyHeight": true, "compass": false } }""");

        gated.Pad(0, Lb | NextPad, made: true);

        Assert.Equal(["1 of 1. Door, 5 steps ahead, below"], Said());
    }

    [Fact]
    public void EachKeyboardReadMovesTheSonarOn()
    {
        var pings = new List<HeldTone>();
        var sonarCues = new PingCues(pings);
        var sonar = new Sonar(field, sonarCues, () => now, () => true);
        var withSonar = new FieldControls(
            FieldBindings.Default, field, place, announcer, cues, () => now, sonar: sonar);

        withSonar.Keys([]);

        Assert.NotEmpty(pings);
        Assert.All(pings, p => Assert.True(p.Loops));
    }

    [Fact]
    public void AStepInTheListPingsTheRouteToThePlaceAndReadsMoveTheWallsOn()
    {
        var routeCues = new ChannelCues();
        var routePings = new RoutePings(field, routeCues, () => now, () => true, () => RoutePingLimits.Default);
        var walls = new WallTones(field, routeCues, announcer, () => now, () => true, () => WallLimits.Default,
            _ => Task.FromResult<NavEdges?>(new((_, _, _) => 10, _ => null)));
        var withPings = new FieldControls(
            FieldBindings.Default, field, place, announcer, cues, () => now, walls: walls, routePings: routePings);

        withPings.Keys([]);
        Assert.Empty(routeCues.Held(ToneChannel.Route));
        Assert.NotNull(routeCues.Now(ToneChannel.Wall));
        withPings.Keys([KeyK]);

        // The first step is the nearest thing, the chest straight ahead.
        var ping = Assert.Single(routeCues.Held(ToneChannel.Route));
        Assert.Equal(0, ping.Pan, 6);
    }

    private sealed class PingCues(List<HeldTone> pings) : ICuePlayer
    {
        public void Play(Cue cue)
        {
        }

        public void Play(Cue cue, double pan)
        {
        }

        public void Hold(ToneChannel channel, HeldTone tone) => pings.Add(tone);

        public void Silence(ToneChannel channel)
        {
        }
    }

    [Fact]
    public void TheNearbyListTurnedOffLeavesItsKeysToTheGameAndWhereAmIWorking()
    {
        var gated = Gated("""{ "field": { "nearby": false } }""");

        Assert.Equal([KeyN], gated.Keys([KeyN]));
        Assert.Equal(Lb | NextPad, gated.Pad(0, Lb | NextPad, made: true));
        Assert.Equal(Lb, gated.Pad(0, Lb | PlacePad, made: true));

        Assert.Equal(["Place not known yet"], Said());
    }

    [Fact]
    public void TheCategoriesTurnedOffLeaveTheirKeysToTheGameAndTheListWorking()
    {
        var gated = Gated("""{ "field": { "nearbyCategories": false } }""");

        Assert.Equal([KeyCloseBracket], gated.Keys([KeyCloseBracket]));
        Assert.Empty(Said());
        gated.Keys([KeyN]);
        Assert.StartsWith("3 nearby.", Said().Single(), StringComparison.Ordinal);
    }

    [Fact]
    public void GuidanceTurnedOffLeavesItsKeysToTheGameAndStartsNoBeacon()
    {
        var gated = Gated("""{ "field": { "guidance": false } }""");

        Assert.Equal([KeyG], gated.Keys([KeyG]));
        Assert.Equal(Lb | GuidePad, gated.Pad(0, Lb | GuidePad, made: true));

        Assert.False(gated.Guiding);
        Assert.Empty(Said());
    }

    [Fact]
    public void WhereAmITurnedOffLeavesItsKeysToTheGameAndTheListWorking()
    {
        var gated = Gated("""{ "field": { "whereAmI": false } }""");

        Assert.Equal([KeyL], gated.Keys([KeyN, KeyL]));
        Assert.Equal(Lb | PlacePad, gated.Pad(0, Lb | PlacePad, made: true));

        Assert.Single(Said());
        Assert.StartsWith("3 nearby.", Said().Single(), StringComparison.Ordinal);
    }

    [Fact]
    public void KeysReboundInTheFileApplyOnTheNextRead()
    {
        var bindings = FieldBindings.Default;
        var rebound = new FieldControls(() => bindings, _ => true, field, place, announcer, cues, () => now);
        bindings = FieldBindings.From(Parse("""{ "keys": { "field": { "nearbyKey": "M" } } }"""));

        Assert.Equal([KeyN], rebound.Keys([KeyN]));
        Assert.Empty(rebound.Keys([0x4D]));
        Assert.StartsWith("3 nearby.", Said().Single(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheFileNamesEveryFieldBinding()
    {
        var settings = ModSettings.Parse(
            """
            { "keys": { "field": { "nearbyKey": "F1", "placeKey": "F2", "holdButtons": "RB",
              "nextButton": "A", "previousButton": "B", "placeButton": "Y",
              "guideKey": "F3", "guideButton": "X", "nextKey": "F4", "previousKey": "F5",
              "categoryNextKey": "F6", "categoryPreviousKey": "F7", "categoryHoldButtons": "LB",
              "categoryButton": "DpadRight", "identifyKey": "F8" } } }
            """, SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });

        Assert.Equal(
            new FieldBindings(
                0x70, 0x71, 0x0800, 0x4000, 0x2000, 0x1000, 0x72, 0x8000, 0x73, 0x74, 0x75, 0x76, 0x0400, 0x0020, 0x77),
            FieldBindings.From(settings));
        Assert.Equal(FieldBindings.Default, FieldBindings.From(ModSettings.Defaults));
    }

    [Fact]
    public void EachPressLogsItsNumbersWithoutNames()
    {
        field.View = field.View! with { CameraHeading = 1.5 };

        controls.Keys([KeyN]);

        Assert.StartsWith("nearby player=(0,0,0) heading=0 camera=1.5 pitch=? map=? doorValue=? units=Person:1,Door:1,Chest:1,Enemy:0", log[0], StringComparison.Ordinal);
        Assert.Equal(4, log.Count);
        Assert.Contains("kind=Chest at=(0,0,200) distance=200 bearing=-1.5 reach=True named=False", log[1], StringComparison.Ordinal);
        Assert.DoesNotContain(log, line => line.Contains("Testa", StringComparison.Ordinal));
    }

    [Fact]
    public void GWithNothingSteppedGuidesToTheNearestNotInReachAndIsHidden()
    {
        var handed = controls.Keys([KeyW, KeyG]);

        Assert.Equal([KeyW], handed);
        // The chest is nearer but already in reach (#183, by ear 2026-11-22: "Reached" at once).
        Assert.Equal(["Guiding to Testa"], Said());
        Assert.True(controls.Guiding);
    }

    // #1581: an event scene's message file compiling ends guiding; another message file leaves it.
    [Fact]
    public void AnEventScenesFileEndsGuidingAndOtherFilesDoNot()
    {
        controls.Keys([KeyG]);
        controls.Observe(new MessageFileCompiled("EN/message/field/f00_000.msg", 1, "src"));
        Assert.True(controls.Guiding);

        controls.Observe(new MessageFileCompiled("EN/message/event/e00_000_001.msg", 2, "src"));

        Assert.False(controls.Guiding);
    }

    [Fact]
    public void GSkipsAPersonAlreadyWithinTheArrivalDistance()
    {
        // People have no reach test, so the arrival distance is what makes one already reached.
        field.View = new FieldView(0, 0, 0, 0,
        [
            new(FieldKind.Person, 0, 0, (float)(Beacon.ArrivalDistance - 30), "Testa"),
            new(FieldKind.Door, 0, 0, 900),
        ]);

        controls.Keys([KeyG]);

        Assert.Equal(["Guiding to Door"], Said());
    }

    [Fact]
    public void GWithEverythingNearAlreadyInReachSaysSo()
    {
        field.View = new FieldView(0, 0, 0, 0,
        [
            new(FieldKind.Person, 0, 0, 100, "Testa"),
            new(FieldKind.Chest, 0, 0, 200),
        ]);

        controls.Keys([KeyG]);

        Assert.Equal(["Already next to Testa"], Said());
        Assert.False(controls.Guiding);
        Assert.Empty(cues.Held);
    }

    [Fact]
    public void GuidingToASteppedThingAlreadyInReachSaysSo()
    {
        Tap(Lb | NextPad);
        Tap(Lb | GuidePad);

        Assert.Equal("Already next to Chest", Said().Last());
        Assert.False(controls.Guiding);
    }

    [Fact]
    public void KAndJStepThroughTheListLikeTheChordsAndAreHidden()
    {
        Assert.Equal([KeyW], controls.Keys([KeyW, KeyK]));
        controls.Keys([]);
        controls.Keys([KeyK]);
        controls.Keys([]);
        controls.Keys([KeyJ]);
        controls.Keys([]);
        Tap(Lb | NextPad);

        Assert.Equal(
        [
            "1 of 3. Chest, 2 steps ahead, in reach",
            "2 of 3. Testa, 5 steps left",
            "1 of 3. Chest, 2 steps ahead, in reach",
            "2 of 3. Testa, 5 steps left",
        ], Said());
    }

    [Fact]
    public void KThenGGuidesToTheThingSteppedTo()
    {
        controls.Keys([KeyK]);
        controls.Keys([]);
        controls.Keys([KeyK]);
        controls.Keys([]);
        controls.Keys([KeyK]);
        controls.Keys([]);
        controls.Keys([KeyG]);

        Assert.Equal("Guiding to Door", Said().Last());
    }

    [Fact]
    public void OutsideFreeRoamTheStepKeysReachTheGame()
    {
        field.Roaming = false;

        Assert.Equal([KeyK, KeyJ], controls.Keys([KeyK, KeyJ]));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void LbWithDownGuidesToTheThingSteppedTo()
    {
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        var handed = controls.Pad(0, Lb | GuidePad, made: true);

        Assert.Equal(Lb, handed);
        Assert.Equal("Guiding to Testa", Said().Last());
        Assert.Equal(-1, Assert.Single(cues.Held).Pan, 6);
    }

    [Fact]
    public void AStepTooLongAgoGuidesToTheNearestInstead()
    {
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        now += FieldControls.StepMemoryMilliseconds + 1;
        Tap(Lb | GuidePad);

        Assert.Equal("Guiding to Testa", Said().Last());
    }

    [Fact]
    public void ASecondGuidePressCancels()
    {
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        Tap(Lb | GuidePad);
        controls.Keys([KeyG]);

        Assert.Equal("Guidance off", Said().Last());
        Assert.Equal(1, cues.Silenced);
    }

    [Fact]
    public void GuidanceTicksOnEveryReadEvenUnmade()
    {
        Tap(Lb | NextPad);
        Tap(Lb | NextPad);
        Tap(Lb | GuidePad);
        now += Beacon.IntervalMilliseconds(500);
        controls.Pad(1, 0, made: false);

        Assert.Equal(2, cues.Held.Count);
    }

    [Fact]
    public void OutsideFreeRoamTheGuideKeysReachTheGameAndGuideNothing()
    {
        field.Roaming = false;

        Assert.Equal([KeyG], controls.Keys([KeyG]));
        Assert.Equal(Lb | GuidePad, controls.Pad(0, Lb | GuidePad, made: true));
        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void GuidingWithNothingNearbySaysSo()
    {
        field.View = new FieldView(0, 0, 0, 0, []);

        controls.Keys([KeyG]);

        Assert.Equal(["Nothing nearby"], Said());
    }

    private const int KeyOpenBracket = 0xDB;
    private const int KeyCloseBracket = 0xDD;
    private const int KeyI = 0x49;
    private const int Rb = 0x0800;
    private const int Y = 0x1000;

    private void Press(int key)
    {
        controls.Keys([key]);
        controls.Keys([]);
    }

    private static FieldView Mixed() => new(0, 0, 0, 0,
    [
        new(FieldKind.Door, 0, 0, 900),
        new(FieldKind.Chest, 0, 0, 200),
        new(FieldKind.Person, 500, 0, 0, "Testa"),
        new(FieldKind.Door, 0, 0, 300),
        new(FieldKind.Enemy, -700, 0, 0),
    ]);

    [Fact]
    public void CloseBracketCyclesThroughTheCategoriesAndIsHidden()
    {
        field.View = Mixed();

        Assert.Equal([KeyW], controls.Keys([KeyW, KeyCloseBracket]));
        controls.Keys([]);
        for (var i = 0; i < 5; i++)
        {
            Press(KeyCloseBracket);
        }

        Assert.Equal(
        [
            "People, 1 nearby",
            "Doors and exits, 2 nearby",
            "Chests and items, 1 nearby",
            "Enemies, 1 nearby",
            "Examine, none nearby",
            "Everything, 4 nearby",
        ], Said());
    }

    [Fact]
    public void OpenBracketCyclesBackAndWraps()
    {
        field.View = Mixed();

        Press(KeyOpenBracket);
        Press(KeyOpenBracket);

        Assert.Equal(["Examine, none nearby", "Enemies, 1 nearby"], Said());
    }

    [Fact]
    public void InDoorsNListsOnlyDoorsNearestFirst()
    {
        field.View = Mixed();
        Press(KeyCloseBracket);
        Press(KeyCloseBracket);

        Press(KeyN);

        Assert.Equal("Doors and exits, 2 nearby. Door, 3 steps ahead. Door, 9 steps ahead", Said().Last());
    }

    // #2460: Everything leaves enemies out; they stay in Enemies. The guide key's nearest follows the list.
    [Fact]
    public void EverythingListsTheChestButNoEnemy()
    {
        field.View = new FieldView(0, 0, 0, 0,
            [new(FieldKind.Enemy, 0, 0, 100), new(FieldKind.Chest, 0, 0, 400), new(FieldKind.Enemy, 0, 0, 700)]);

        Press(KeyN);

        Assert.Equal("1 nearby. Chest, 4 steps ahead", Said().Single());
    }

    [Fact]
    public void EnemiesStillListsTheEnemies()
    {
        field.View = new FieldView(0, 0, 0, 0,
            [new(FieldKind.Enemy, 0, 0, 100), new(FieldKind.Chest, 0, 0, 400), new(FieldKind.Enemy, 0, 0, 700)]);
        Press(KeyOpenBracket);
        Press(KeyOpenBracket);

        Press(KeyN);

        Assert.Equal("Enemies, 2 nearby. Enemy, 1 step ahead. Enemy, 7 steps ahead", Said().Last());
    }

    [Fact]
    public void SteppingInEverythingNeverLandsOnAnEnemy()
    {
        field.View = new FieldView(0, 0, 0, 0,
        [
            new(FieldKind.Enemy, 0, 0, 100), new(FieldKind.Chest, 0, 0, 400), new(FieldKind.Enemy, 0, 0, 500),
            new(FieldKind.Door, 0, 0, 900),
        ]);

        for (var i = 0; i < 4; i++)
        {
            Press(KeyK);
        }

        Assert.Equal(
            ["1 of 2. Chest, 4 steps ahead", "2 of 2. Door, 9 steps ahead", "1 of 2. Chest, 4 steps ahead",
                "2 of 2. Door, 9 steps ahead"], Said());
    }

    [Fact]
    public void TheGuideKeyInEverythingSkipsANearerEnemy()
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Enemy, 0, 0, 300), new(FieldKind.Chest, 0, 0, 800)]);

        Press(KeyG);

        Assert.Equal("Guiding to Chest", Said().First());
    }

    [Fact]
    public void TheGuideKeyInEverythingWithOnlyAnEnemySaysNothingNearby()
    {
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Enemy, 0, 0, 300)]);

        Press(KeyG);

        Assert.Equal("Nothing nearby", Said().Single());
    }

    [Fact]
    public void TheStepKeysMoveWithinTheCategory()
    {
        field.View = Mixed();
        Press(KeyCloseBracket);
        Press(KeyCloseBracket);

        Press(KeyK);
        Press(KeyK);
        Press(KeyK);

        Assert.Equal(["1 of 2. Door, 3 steps ahead", "2 of 2. Door, 9 steps ahead", "1 of 2. Door, 3 steps ahead"],
            Said().Skip(2));
    }

    [Fact]
    public void ACategoryChangeStartsTheStepsAgain()
    {
        field.View = Mixed();
        Press(KeyK);
        Press(KeyK);
        Press(KeyCloseBracket);

        Press(KeyK);

        Assert.Equal("1 of 1. Testa, 5 steps left", Said().Last());
    }

    [Fact]
    public void GGuidesToTheNearestInTheCategory()
    {
        field.View = Mixed();
        Press(KeyOpenBracket);
        Press(KeyOpenBracket);

        Press(KeyG);

        // Everything's nearest not reached is the door 3 steps ahead.
        Assert.Equal("Guiding to Enemy", Said().Last());
    }

    [Fact]
    public void TheCategoryKeysReachTheGameOutsideFreeRoam()
    {
        field.Roaming = false;

        Assert.Equal([KeyOpenBracket, KeyCloseBracket], controls.Keys([KeyOpenBracket, KeyCloseBracket]));
        Assert.Empty(announcer.Said);
    }

    // #1787: RB with D-pad Down and Up step the categories as ] and [ do, each D-pad button hidden while held.
    [Fact]
    public void RbWithDpadDownAndUpStepTheCategoriesAsTheBracketKeysDo()
    {
        field.View = Mixed();
        var keyed = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now);
        keyed.Keys([KeyCloseBracket]);
        keyed.Keys([]);
        keyed.Keys([KeyOpenBracket]);
        keyed.Keys([]);
        var fromKeys = Said().ToList();
        controls.Pad(0, Rb, made: true);

        Assert.Equal(Rb, controls.Pad(0, Rb | Down, made: true));
        controls.Pad(0, Rb, made: true);
        Assert.Equal(Rb, controls.Pad(0, Rb | Up, made: true));

        Assert.Equal([.. fromKeys, .. fromKeys], Said());
    }

    [Fact]
    public void TheDpadAloneIsNoCategoryChord()
    {
        field.View = Mixed();

        Assert.Equal(Down, controls.Pad(0, Down, made: true));
        Assert.Empty(announcer.Said);
    }

    // #1787: LB with L3 says the whole nearby list, as N does, L3 hidden while held.
    [Fact]
    public void LbWithLeftThumbSaysTheWholeListAsNDoes()
    {
        field.View = Mixed();
        var keyed = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now);
        keyed.Keys([KeyN]);
        var fromKey = Assert.Single(Said());
        controls.Pad(0, Lb, made: true);

        Assert.Equal(Lb, controls.Pad(0, Lb | LeftThumb, made: true));

        Assert.Equal([fromKey, fromKey], Said());
    }

    private const int LeftThumb = 0x0002;

    [Fact]
    public void ABoundCategoryChordCyclesForwardAndHidesItsButton()
    {
        var bound = new FieldControls(FieldBindings.Default with { CategoryHoldButtons = Rb, CategoryButton = Y },
            field, place, announcer, cues, () => now);
        field.View = Mixed();

        Assert.Equal(Rb, bound.Pad(0, Rb | Y, made: true));
        bound.Pad(0, Rb, made: true);

        Assert.Equal(["People, 1 nearby"], Said());
    }

    [Fact]
    public void ANamesTableRowNamesTheThingAndMovesItToItsCategory()
    {
        var table = NamesTable.From([NamesTable.Parse(
            """{ "map": 3, "objects": { "npc-2-17": { "name": "Display case", "kind": "examine" } } }""", "3.json")]);
        var named = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now, names: table);
        field.View = new FieldView(0, 0, 0, 0, [new(FieldKind.Person, 0, 0, 200, Id: "npc-2-17")], MapId: 3);

        named.Keys([KeyOpenBracket]);
        named.Keys([]);
        named.Keys([KeyN]);

        Assert.Equal(["Examine, 1 nearby", "Examine, 1 nearby. Display case, 2 steps ahead"], Said());
    }

    [Fact]
    public void IInADebugBuildLogsTheNearestThingsMapIdKindAndPosition()
    {
        field.View = new FieldView(0, 0, 0, 0,
            [new(FieldKind.Person, 30, 5, 200, "Testa", "npcKind=2 model=401", "npc-2-17")], MapId: 3);

        Assert.Equal([], controls.Keys([KeyI]));

        var line = Assert.Single(log, line => line.StartsWith("identify ", StringComparison.Ordinal));
        Assert.Equal("identify map=3 id=npc-2-17 list=Person kind=Person at=(30,5,200) npcKind=2 model=401", line);
        Assert.Equal("Logged npc-2-17, Testa, 2 steps ahead", Said().Single());
    }

    [Fact]
    public void IWithNothingNearbySaysSo()
    {
        field.View = new FieldView(0, 0, 0, 0, [], MapId: 3);

        controls.Keys([KeyI]);

        Assert.Equal(["Nothing nearby"], Said());
    }

    [Fact]
    public void IOutsideADebugBuildReachesTheGame()
    {
        var release = new FieldControls(FieldBindings.Default, field, place, announcer, cues, () => now);

        Assert.Equal([KeyI], release.Keys([KeyI]));
        Assert.Empty(announcer.Said);
    }

    private const int KeyO = 0x4F;

    // #652: map 3 is field f_0001_001; flag 0x1166 is set, so the objective is row 1.
    private static ObjectiveGuide Objective(IReadOnlyList<ObjectiveWaypoint> waypoints, byte[]? points = null) => new(
        flag => flag == 0x1166, () => [new(0x1165, "A0"), new(0x1166, "A1")], map => map == 3 ? (1, 1) : null,
        new MapIconPointSource(path => path.EndsWith("_000.dat", StringComparison.Ordinal) ? points : null, _ => { },
            MapIconPointsTests.Inline),
        FittedMapToWorld.Empty, waypoints);

    private FieldControls WithObjective(ObjectiveGuide objective, bool on = true) => new(
        () => FieldBindings.Default, feature => feature != FieldFeature.ObjectiveGuidance || on, field, place, announcer,
        cues, () => now, log.Add, objective: objective);

    [Fact]
    public void OStartsTheBeaconTowardTheObjectiveAndIsHiddenFromTheGame()
    {
        var guided = WithObjective(Objective([new("f_0001_001", 1, 0, 2000)]));

        Assert.Equal([], guided.Keys([KeyO]));

        Assert.True(guided.Guiding);
        Assert.Equal(["Guiding to the objective"], Said());
    }

    // #1787: the objective's pad chord is LB with Menu by default, Menu hidden while held.
    [Fact]
    public void LbWithMenuStartsTheBeaconTowardTheObjectiveAndHidesMenu()
    {
        var guided = WithObjective(Objective([new("f_0001_001", 1, 0, 2000)]));
        guided.Pad(0, Lb, made: true);

        Assert.Equal(Lb, guided.Pad(0, Lb | Menu, made: true));

        Assert.True(guided.Guiding);
        Assert.Equal(["Guiding to the objective"], Said());
    }

    private const int Menu = 0x0008;

    // #2066: the "next step" hint names the key to a keyboard player and the chord to a pad player.
    [Fact]
    public void TheNextStepHintNamesTheObjectiveKeyOrChordOfTheDeviceInUse()
    {
        Assert.Equal("O", FieldBindings.Default.ObjectiveName(InputDevice.Keyboard));
        Assert.Equal("LB with Menu", FieldBindings.Default.ObjectiveName(InputDevice.Controller));
        Assert.Null(FieldBindings.Default.ObjectiveName(device: null));
        Assert.Equal("P", (FieldBindings.Default with { ObjectiveKey = 0x50 }).ObjectiveName(InputDevice.Keyboard));
        Assert.Null((FieldBindings.Default with { ObjectiveButton = 0 }).ObjectiveName(InputDevice.Controller));
    }

    [Fact]
    public void OWhileGuidingStopsTheBeaconAndSaysGuidanceOff()
    {
        var guided = WithObjective(Objective([new("f_0001_001", 1, 0, 2000)]));
        guided.Keys([KeyO]);
        guided.Keys([]);


        Assert.Equal([], guided.Keys([KeyO]));

        Assert.False(guided.Guiding);
        Assert.Equal(["Guiding to the objective", "Guidance off"], Said());
        Assert.Equal(1, cues.Silenced);
    }

    [Fact]
    public void OAfterGuidanceWasStoppedStartsItAgain()
    {
        var guided = WithObjective(Objective([new("f_0001_001", 1, 0, 2000)]));
        guided.Keys([KeyO]);
        guided.Keys([]);
        guided.Keys([KeyO]);
        guided.Keys([]);


        guided.Keys([KeyO]);

        Assert.True(guided.Guiding);
        Assert.Equal("Guiding to the objective", Said().Last());
    }

    [Fact]
    public void OWithAMarkerButNoConversionSaysItIsntReady()
    {
        var guided = WithObjective(Objective([], MapIconPointsTests.File((100, 100, 4, 1))));

        guided.Keys([KeyO]);

        Assert.False(guided.Guiding);
        Assert.Equal([ObjectiveGuide.NotReadyText], Said());
    }

    [Fact]
    public void ObjectiveGuidanceTurnedOffLeavesOToTheGame()
    {
        var guided = WithObjective(Objective([new("f_0001_001", 1, 0, 2000)]), on: false);

        Assert.Equal([KeyO], guided.Keys([KeyO]));

        Assert.False(guided.Guiding);
        Assert.Empty(Said());
    }

    [Fact]
    public void WhereAmIAndOLogTheMarkerWalksRecord()
    {
        var guided = WithObjective(Objective([], MapIconPointsTests.File((1478, 1025, 4, 1))));

        guided.Keys([KeyL]);
        guided.Keys([]);
        guided.Keys([KeyO]);

        Assert.Contains(log, line => line.StartsWith(
            "objective place map=3 field=f_0001_001 player=(0,0,0) row=1 flag=0x1166 ", StringComparison.Ordinal) &&
            line.EndsWith("points=(1478,1025 k=4 i=1) world=(1478,1025)->none", StringComparison.Ordinal));
        Assert.Contains(log, line => line.StartsWith("objective key map=3 ", StringComparison.Ordinal));
    }

    private const int KeyF9 = 0x78;

    // #652, #1097: a Debug build passes the waypoint record's sink; a Release build passes none.
    private FieldControls Recording(ObjectiveGuide objective, Action<string>? record) => new(
        () => FieldBindings.Default, _ => true, field, place, announcer, cues, () => now, log.Add, objective: objective,
        recordWaypoint: record);

    [Fact]
    public void FNineInADebugBuildLogsAWaypointEntryForHereAndIsHiddenFromTheGame()
    {
        var recorded = new List<string>();
        field.View = new FieldView(120.5f, 7, -340.2f, 0, []);
        var recording = Recording(Objective([]), recorded.Add);

        Assert.Equal([], recording.Keys([KeyF9]));

        Assert.Equal(["waypoint map=3 field=f_0001_001 row=1 flag=0x1166 dungeonFlags=none player=(120.5,7,-340.2) " +
            "entry={ \"field\": \"f_0001_001\", \"row\": 1, \"x\": 120.5, \"z\": -340.2 }"], recorded);
        Assert.Equal([ObjectiveGuide.RecordedText], Said());
    }

    [Fact]
    public void FNineWithNoObjectiveRowSaysSoAndLogsTheLine()
    {
        var recorded = new List<string>();
        field.Map = 9;
        var recording = Recording(Objective([]), recorded.Add);

        recording.Keys([KeyF9]);

        Assert.EndsWith("entry=none", Assert.Single(recorded), StringComparison.Ordinal);
        Assert.Equal([ObjectiveGuide.NotRecordedText], Said());
    }

    [Fact]
    public void FNineInAReleaseBuildReachesTheGameAndLogsNothing()
    {
        var recording = Recording(Objective([]), null);

        Assert.Equal([KeyF9], recording.Keys([KeyF9]));

        Assert.Empty(Said());
        Assert.DoesNotContain(log, line => line.StartsWith("waypoint ", StringComparison.Ordinal));
    }

    private const int KeyH = 0x48;

    // #184, by ear run 6 (2026-12-07): the walk key after a step on the list said "Start the guidance beep first".
    private AutoWalk Walker(FieldControls guide) => new(
        field, () => guide.GuideBearing, announcer, () => true, () => new WalkBindings(KeyH, Lb, 0x1000),
        () => Environment.TickCount64, start: guide.WalkStart, guiding: () => guide.Guiding);

    // #1754, by ear 2026-12-08: LB then LB+Y moved the nearby list instead of starting auto-walk.
    [Fact]
    public void TheWalkChordOnThePadStartsAutoWalkAndDoesNotMoveTheList()
    {
        var walk = Walker(controls);
        StepTo(2);
        const int y = 0x1000;
        foreach (var buttons in new[] { 0, Lb, Lb | y })
        {
            walk.Pad(0, controls.Pad(0, buttons, made: true), made: true);
        }

        Assert.True(walk.Walking);
        Assert.Equal(["1 of 3. Chest, 2 steps ahead, in reach", "2 of 3. Testa, 5 steps left", "Guiding to Testa"], Said());
    }

    private void StepTo(int times)
    {
        for (var i = 0; i < times; i++)
        {
            controls.Keys([KeyK]);
            controls.Keys([]);
        }
    }

    [Fact]
    public void TheWalkKeyAfterAStepStartsGuidanceThereAndWalksSayingOnlyTheBeepsLine()
    {
        var walk = Walker(controls);
        StepTo(2);
        walk.Pad(0, 0, made: true);

        walk.Keys([KeyH]);

        Assert.True(controls.Guiding);
        Assert.True(walk.Walking);
        Assert.Equal(["1 of 3. Chest, 2 steps ahead, in reach", "2 of 3. Testa, 5 steps left", "Guiding to Testa"],
            Said());
        // The beep has no bearing before its first read: it stands still, still walking.
        Assert.Equal(PadSticks.Rest, walk.Sticks(0, 0, PadSticks.Rest));
        Assert.True(walk.Walking);
    }

    [Fact]
    public void AStepToAnotherThingWhileGuidingGuidesThereInstead()
    {
        controls.Keys([KeyG]);
        controls.Keys([]);
        StepTo(3);

        Assert.Equal(new WalkStart(true, null), controls.WalkStart());
        Assert.Equal("Guiding to Door", Said().Last());
    }

    [Fact]
    public void WhileGuidingWithNothingNewSteppedItWalksThereSayingSo()
    {
        controls.Keys([KeyG]);
        controls.Keys([]);

        Assert.Equal(new WalkStart(true, "Walking to Testa"), controls.WalkStart());
        Assert.Equal(["Guiding to Testa"], Said());
    }

    [Fact]
    public void AStepToWhatItAlreadyGuidesToWalksThereSayingSo()
    {
        StepTo(2);
        controls.Keys([KeyG]);
        controls.Keys([]);

        Assert.Equal(new WalkStart(true, "Walking to Testa"), controls.WalkStart());
    }

    [Fact]
    public void WithNothingSteppedNoGuidanceAndNoObjectiveItSaysWhatToDo()
    {
        Assert.Equal(new WalkStart(false, AutoWalk.NoTargetText), controls.WalkStart());
        Assert.False(controls.Guiding);
        Assert.Empty(Said());
    }

    [Fact]
    public void WithNothingSteppedAndNoGuidanceItGuidesToTheObjective()
    {
        var guided = WithObjective(Objective([new("f_0001_001", 1, 0, 2000)]));

        Assert.Equal(new WalkStart(true, null), guided.WalkStart());
        Assert.Equal(["Guiding to the objective"], Said());
    }

    [Fact]
    public void WithNoObjectiveFoundItSaysWhatToDoNotTheObjectivesLine()
    {
        var guided = WithObjective(Objective([]));

        Assert.Equal(new WalkStart(false, AutoWalk.NoTargetText), guided.WalkStart());
        Assert.Empty(Said());
    }

    [Fact]
    public void AStepToAThingAlreadyInReachSaysSoAndDoesNotWalk()
    {
        StepTo(1);

        Assert.Equal(new WalkStart(false, "Already next to Chest"), controls.WalkStart());
        Assert.False(controls.Guiding);
    }

    // The map cursor's walk (#1028) starts the beep on the same press: auto-walk walks there, after a step too, and
    // says nothing over "Guiding to".
    [Fact]
    public void RightAfterTheCursorsGuideToItWalksThereSilentlyOverAStep()
    {
        StepTo(2);
        controls.GuideTo(new BeaconTarget(new FieldUnit(FieldKind.Person, 0, 0, 900, "the map cursor"), null));

        Assert.Equal(new WalkStart(true, null), controls.WalkStart());
        Assert.Equal("Guiding to the map cursor", Said().Last());
        Assert.Equal(1, Said().Count(line => line.StartsWith("Guiding to", StringComparison.Ordinal)));
    }

    [Fact]
    public void LongAfterTheCursorsGuideToTheStepWins()
    {
        controls.GuideTo(new BeaconTarget(new FieldUnit(FieldKind.Person, 0, 0, 900, "the map cursor"), null));
        now += FieldControls.HandOverMilliseconds + 1;
        StepTo(2);

        Assert.Equal(new WalkStart(true, null), controls.WalkStart());
        Assert.Equal("Guiding to Testa", Said().Last());
    }

    [Fact]
    public void WithGuidanceOffItSaysSo()
    {
        var off = new FieldControls(
            () => FieldBindings.Default, feature => feature != FieldFeature.Guidance, field, place, announcer, cues,
            () => now, log.Add);

        Assert.Equal(new WalkStart(false, AutoWalk.GuidanceOffText), off.WalkStart());
    }
}
