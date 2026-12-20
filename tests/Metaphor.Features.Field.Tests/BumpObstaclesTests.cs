using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The blocked-bump log (#2198): what is recorded and when, the spots it confirms, clearing, the file and its
/// backup, and the setting off. Made-up fields, positions and walk cells; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class BumpObstaclesTests
{
    private const string Field = "f_0151_007";
    private const int Size = 8;

    private readonly List<string> saved = [];

    private static double Degrees(double degrees) => degrees * Math.PI / 180;

    private static Bump Bump(float x, float z, double headingDegrees, long at = 0) => new(x, 0, z, Degrees(headingDegrees), at);

    private BumpObstacles Store() => new(null, saved.Add);

    private BumpObstacles Confirmed()
    {
        var store = Store();
        store.Add(Field, Bump(100, 100, 0));
        store.Add(Field, Bump(110, 100, 90));
        return store;
    }

    [Fact]
    public void ASpotIsConfirmedOnlyOnceBumpedFromTwoSidesAndEachChangeIsSaved()
    {
        var store = Store();

        store.Add(Field, Bump(100, 100, 0));
        store.Add(Field, Bump(105, 100, 10));
        Assert.Empty(store.Confirmed(Field));

        store.Add(Field, Bump(110, 100, 90));

        Assert.Equal([new Vector3(105, 0, 100)], store.Confirmed(Field));
        Assert.Empty(store.Confirmed("f_0001_001"));
        Assert.Equal(3, saved.Count);
    }

    [Fact]
    public void WhatIsSavedReadsBack()
    {
        var store = Confirmed();

        var read = new BumpObstacles(saved[^1], _ => { });

        Assert.Equal(store.Bumps(Field), read.Bumps(Field));
        Assert.Equal(store.Confirmed(Field), read.Confirmed(Field));
    }

    [Fact]
    public void TheSavedFileHoldsPositionsFacingsAndTimesOnly()
    {
        Confirmed();

        var keys = System.Text.Json.JsonDocument.Parse(saved[^1]).RootElement.GetProperty("fields")
            .GetProperty(Field)[0].EnumerateObject().Select(p => p.Name);

        Assert.Equal(["x", "y", "z", "heading", "at"], keys);
    }

    [Fact]
    public void AFieldKeepsOnlyItsNewestBumps()
    {
        var store = Store();
        for (var i = 0; i < BumpObstacles.MaxPerField + 5; i++)
        {
            store.Add(Field, Bump(i * 1000, 0, 0, at: i));
        }

        var bumps = store.Bumps(Field);

        Assert.Equal(BumpObstacles.MaxPerField, bumps.Count);
        Assert.Equal(5, bumps[0].At);
    }

    [Fact]
    public void ClearingForgetsTheSpotsNearThePlayerAndKeepsTheOthers()
    {
        var store = Confirmed();
        store.Add(Field, Bump(900, 900, 0));
        store.Add(Field, Bump(900, 900, 180));
        var before = store.Confirmed(Field);
        Assert.Equal(2, before.Count);

        var cleared = store.Clear(Field, 150, 0, 100);

        Assert.Equal(1, cleared);
        Assert.Equal([new Vector3(900, 0, 900)], store.Confirmed(Field));
        Assert.Equal(2, store.Bumps(Field).Count);
        Assert.Equal(0, store.Clear(Field, 150, 0, 100));
        Assert.Equal(0, store.Clear("f_0001_001", 150, 0, 100));
        var reread = new BumpObstacles(saved[^1], _ => { });
        Assert.Equal(store.Confirmed(Field), reread.Confirmed(Field));
    }

    [Fact]
    public void ClearingAlsoForgetsASpotNotYetConfirmedButNotOneOnAnotherFloor()
    {
        var store = Store();
        store.Add(Field, Bump(100, 100, 0));
        store.Add(Field, new Bump(100, 800, 100, 0, 0));

        Assert.Equal(1, store.Clear(Field, 100, 0, 100));
        Assert.Single(store.Bumps(Field));
    }

    [Fact]
    public void WithTheSettingOffTheSpotsAreNone()
    {
        var store = Confirmed();
        var on = false;
        var spots = store.SpotsWhen(() => on);

        Assert.Empty(spots(151, 7));

        on = true;
        Assert.Single(spots(151, 7));
        Assert.Empty(spots(1, 1));
    }

    [Fact]
    public void AFileOfAnotherShapeIsLeftUnreadAndSaid()
    {
        var problems = new List<string>();

        var store = new BumpObstacles("{\"fields\": 3}", saved.Add, problems.Add);

        Assert.True(store.LeftUnread);
        Assert.Single(problems);
        Assert.Empty(store.Bumps(Field));
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("TOO BIG")]
    public async Task AnUnreadableFileIsKeptAsBadBeforeTheFirstSave(string content)
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = Path.Combine(folder, BumpObstacles.FileName);
            var old = content == "TOO BIG" ? new string('x', BumpLogFile.MaxSize + 1) : content;
            File.WriteAllText(path, old);
            File.WriteAllText(path + ".bad", "an older bad file");
            var problems = new List<string>();
            var store = BumpObstacles.Load(folder, problems.Add);

            store.Add(Field, Bump(1, 2, 0));
            store.Add(Field, Bump(3, 4, 0));
            await store.WhenSaved();

            Assert.Equal(old, File.ReadAllText(path + ".bad"));
            Assert.Equal(2, new BumpObstacles(File.ReadAllText(path), _ => { }).Bumps(Field).Count);
            Assert.All(problems, problem => Assert.DoesNotContain(folder, problem, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task AReadableFileIsKeptAcrossSessionsAndNotMovedAside()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var first = BumpObstacles.Load(folder, _ => { });
            first.Add(Field, Bump(100, 100, 0));
            await first.WhenSaved();

            var second = BumpObstacles.Load(folder, _ => { });
            second.Add(Field, Bump(110, 100, 90));
            await second.WhenSaved();

            Assert.Single(second.Confirmed(Field));
            Assert.False(File.Exists(Path.Combine(folder, BumpObstacles.FileName + ".bad")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static WalkGraph Graph() => new(NavMeshFile.Parse(NavBytes.File(
        [NavBytes.Layer.Open(0, 0, Size, floor: 0).Blocked(0, 0).Entry()], tileCells: Size, climb: 2))!);

    private bool Record(FieldPose pose, bool devMode = true, bool loaded = true, int? map = 5,
        IReadOnlyList<GroundBox>? footprints = null, IReadOnlyList<FieldUnit>? units = null, bool viewRead = true)
    {
        var store = Store();
        var recorder = new BumpRecorder(
            store, id => id == 5 ? (151, 7) : null,
            (_, _) => loaded ? Task.FromResult<WalkGraph?>(Graph()) : new TaskCompletionSource<WalkGraph?>().Task,
            (_, _) => footprints ?? [], () => devMode, () => 1234,
            () => viewRead ? new FieldView(pose.X, pose.Y, pose.Z, pose.Heading, units ?? [], MapId: 5) : null);
        var recorded = recorder.Record(map, pose);
        Assert.Equal(recorded, store.Bumps(Field).Count == 1);
        Assert.All(store.Bumps(Field), bump => Assert.Equal(1234, bump.At));
        return recorded;
    }

    [Fact]
    public void ABumpOnWalkableFloorNoFootprintCoversIsRecorded() => Assert.True(Record(new(45, 0, 45, 1.5)));

    [Fact]
    public void NothingIsRecordedOutsideDevMode() => Assert.False(Record(new(45, 0, 45, 0), devMode: false));

    [Fact]
    public void ABumpWhereTheWalkingMapHasNoFloorIsNotRecorded() =>
        Assert.False(Record(new(5, 0, 5, 0)) | Record(new(500, 0, 500, 0)));

    [Fact]
    public void ABumpAgainstAKnownPropIsNotRecorded() =>
        Assert.False(Record(new(45, 0, 45, 0), footprints: [new GroundBox(new(45, 55), new(5, 5), 0, 0)]));

    [Fact]
    public void AFootprintOnAnotherFloorDoesNotHideABump() =>
        Assert.True(Record(new(45, 0, 45, 0), footprints: [new GroundBox(new(45, 55), new(5, 5), 0, 900)]));

    private static FieldUnit At(FieldKind kind, float x, float z) => new(kind, x, 0, z);

    // The rule (#2365): no bump within BumpRecorder.DoorReach of a door is kept, so a shut door is never learned as a
    // wall. Our own choice, the simpler of the issue's two.
    [Fact]
    public void ABumpAtAShutDoorIsNotKeptAsAnObstacle()
    {
        var shut = new[] { At(FieldKind.Door, 45, 60) };
        Assert.False(Record(new(45, 0, 45, 0), units: shut));
        Assert.False(Record(new(45, 0, 45, 1.5), units: shut));
    }

    [Fact]
    public void ABumpFarFromEveryDoorOrNextToAPersonIsStillKept()
    {
        Assert.True(Record(new(45, 0, 45, 0), units:
            [At(FieldKind.Door, 45 + (BumpRecorder.DoorReach * 2), 45), At(FieldKind.Person, 45, 50)]));
    }

    [Fact]
    public void ADoorOnAnotherFloorDoesNotHideABump() =>
        Assert.True(Record(new(45, 0, 45, 0), units: [new FieldUnit(FieldKind.Door, 45, 900, 50)]));

    [Fact]
    public void AViewThatCannotBeReadKeepsNothingSoADoorIsNeverMissed() =>
        Assert.False(Record(new(45, 0, 45, 0), viewRead: false));

    [Fact]
    public void NothingIsRecordedWhileTheMapsGraphIsStillLoadingOrItsFileUnknown()
    {
        Assert.False(Record(new(45, 0, 45, 0), loaded: false));
        Assert.False(Record(new(45, 0, 45, 0), map: 6));
        Assert.False(Record(new(45, 0, 45, 0), map: null));
    }

    private sealed class Rig
    {
        public readonly NavField Field = new() { Map = 5, Pose = new(100, 0, 100, 0) };
        public readonly RecordingAnnouncer Said = new();
        public readonly BumpObstacles Store;
        public bool On = true;
        public readonly BumpClearControl Control;

        public Rig()
        {
            Store = new BumpObstacles(null, _ => { });
            Store.Add(BumpLogFile.FieldName(151, 7), Bump(100, 100, 0));
            Store.Add(BumpLogFile.FieldName(151, 7), Bump(110, 100, 90));
            Control = new BumpClearControl(Store, Field, id => id == 5 ? (151, 7) : null, Said, () => On);
        }

        public string[] Lines => [.. Said.Said.Select(said => said.Text)];

        public int Spots => Store.Confirmed(BumpLogFile.FieldName(151, 7)).Count;
    }

    [Fact]
    public void TheKeyClearsTheSpotsNearThePlayerSaysSoAndIsHiddenFromTheGame()
    {
        var rig = new Rig();

        var shown = rig.Control.Keys([BumpClearControl.Key, 0x41]);
        rig.Control.Keys([]);

        Assert.Equal([0x41], shown);
        Assert.Equal(0, rig.Spots);
        Assert.Equal(["Cleared 1 bump spot."], rig.Lines);

        rig.Control.Keys([BumpClearControl.Key]);
        Assert.Equal(["Cleared 1 bump spot.", "No bump spots near."], rig.Lines);
    }

    [Fact]
    public void TheChordClearsThemTooOnlyWithExactlyTheChordHeld()
    {
        var rig = new Rig();

        Assert.Equal(0x4800 | 0x0100, rig.Control.Pad(0, 0x4800 | 0x0100, made: true));
        Assert.Equal(1, rig.Spots);

        Assert.Equal(0x0800, rig.Control.Pad(0, BumpClearControl.Chord, made: true));
        Assert.Equal(0, rig.Spots);
        rig.Control.Pad(0, BumpClearControl.Chord, made: true);
        Assert.Single(rig.Lines);
    }

    [Fact]
    public void WithTheSettingOffNothingIsClearedOrHidden()
    {
        var rig = new Rig { On = false };

        Assert.Equal([BumpClearControl.Key], rig.Control.Keys([BumpClearControl.Key]));
        Assert.Equal(BumpClearControl.Chord, rig.Control.Pad(0, BumpClearControl.Chord, made: true));
        Assert.Equal(1, rig.Spots);
        Assert.Empty(rig.Lines);
    }

    [Fact]
    public void OutsideFreeRoamItSaysItCannotAndClearsNothing()
    {
        var rig = new Rig();
        rig.Field.Roaming = false;

        rig.Control.Keys([BumpClearControl.Key]);

        Assert.Equal(1, rig.Spots);
        Assert.Equal(["Can't clear bump spots here."], rig.Lines);
    }
}
