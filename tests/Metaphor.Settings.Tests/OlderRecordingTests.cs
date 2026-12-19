using System.Text.Json.Nodes;
using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>A recording made before a member was added to a recorded type still replays (#2100): #2061 gave each field
/// unit its door's state, and since a read's arguments can hold the whole view, every <c>Field.ReadOptIn</c> of the
/// recordings made before stopped matching.</summary>
[Trait("Category", "Unit")]
public sealed class OlderRecordingTests
{
    private static readonly FieldView Around = new(1.5f, 0, -2, 0.25,
        [new(FieldKind.Door, 3, 0, 4, Raw: "row=1 \"é\""), new(FieldKind.Enemy, 5, 0, 6, Hp: 7)], MapId: 169);

    private static readonly FieldUnit[] Pickups = [new(FieldKind.Pickup, 8, 0, 9, Taken: true)];

    [Fact]
    public void AFieldReadRecordedBeforeAMemberWasAddedIsAnsweredWithItUnread()
    {
        var older = Recorded().Select(entry => Without(entry, "Door")).ToList();
        var boundary = Replaying(older);

        var (view, pickups) = Ask(boundary);

        Assert.Equal(Around.Units, view.Units);
        Assert.Equal(Pickups, pickups);
        Assert.Empty(boundary.TakeMissing());
        Assert.Equal(
            ["FieldUnit.Door in Field.Read", "FieldUnit.Door in Field.ReadOptIn", "[].Units[].Door in what Field.ReadOptIn asks"],
            boundary.TakeFilled().Order(StringComparer.Ordinal));
        Assert.Empty(boundary.TakeFilled());
    }

    // Whatever member comes next: each one that has a value for unread is taken out in turn. The view holds none of them,
    // since one that a computed member is made from (Spoken) would make that differ too.
    [Fact]
    public void AFieldReadIsAnsweredWithoutAnyMemberThatCanBeUnread()
    {
        var members = LackedMembers.Of(typeof(FieldUnit)).Concat(LackedMembers.Of(typeof(FieldView)))
            .Where(member => member.HasUnread).Select(member => member.Name[(member.Name.IndexOf('.', StringComparison.Ordinal) + 1)..]).ToList();

        Assert.Contains("ListenPrompt", members);
        Assert.Contains("CameraPitch", members);
        Assert.All(members, member =>
        {
            var boundary = Replaying([.. Recorded().Select(entry => Without(entry, member))]);

            Ask(boundary);

            Assert.Empty(boundary.TakeMissing());
            Assert.NotEmpty(boundary.TakeFilled());
        });
    }

    [Fact]
    public void ARecordingWithEveryMemberFillsNothingIn()
    {
        var boundary = Replaying(Recorded());

        Ask(boundary);

        Assert.Empty(boundary.TakeMissing());
        Assert.Empty(boundary.TakeFilled());
    }

    [Fact]
    public void AnotherAskIsStillOneTheRecordingLacks()
    {
        var reads = RecordedReads.Over(FakeReads.Make(), Replaying([.. Recorded().Select(entry => Without(entry, "Door"))]));

        Assert.Throws<UnrecordedReadException>(
            () => reads.Field(null!).ReadOptIn(Around with { X = 2 }, OptInLists.Pickups));
    }

    // Zero is a place on the map, not an unread one: such a member is never made up.
    [Fact]
    public void AValueLackingAMemberWithNoValueForUnreadIsARecordingsGap()
    {
        var boundary = Replaying([.. Recorded().Select(entry => Without(entry, "Z"))]);
        var reads = RecordedReads.Over(FakeReads.Make(), boundary);

        Assert.Throws<UnrecordedReadException>(() => reads.Field(null!).Read());

        Assert.Equal(["Field.Read (made before FieldView.Z was recorded)"], boundary.TakeMissing());
    }

    [Fact]
    public void AnInputRecordedBeforeAnArgumentWasAddedIsNotRaisedWithOneMadeUp()
    {
        var boundary = new ReplayBoundary();

        Assert.Throws<UnrecordedReadException>(() => boundary.ReadBack<(int, int, bool)>("""{"Item1":1,"Item2":2}""", "Pad input"));
        Assert.Equal((1, null), boundary.ReadBack<(int, bool?)>("""{"Item1":1}""", "Pad input"));
    }

    // The whole tool, not its parts: a feature that reads the field says the same on the older recording.
    [Fact]
    public void AReplayOfAnOlderRecordingSaysWhatItReadsFromTheField()
    {
        var options = new ReplayOptions { Modules = () => [new PickupReader(), .. FeatureModules.Create()] };
        var older = Played(options).Select(entry => Without(entry, "Door")).ToList();

        var result = Replayer.Run(older, options);

        Assert.Equal(["1 pickups near 2 units"], result.Said);
        Assert.Equal(result.Recorded, result.Said);
        Assert.DoesNotContain(result.Unmatched!, read => read.Read.StartsWith("Field.Read", StringComparison.Ordinal));
        Assert.Contains("[].Units[].Door in what Field.ReadOptIn asks", result.Filled!.Select(filled => filled.Member));
    }

    [Fact]
    public void AnInputOrPortCallShortOfAnArgumentIsCountedAndGonePast()
    {
        var recording = Played(new ReplayOptions()).ToList();
        recording.Add(new(1, RecordKind.Input, "Pad", "[0,0]", null));
        recording.Add(new(2, RecordKind.Event, "Port.GameCues.Played", "[]", null));
        recording.Add(new(3, RecordKind.Input, "Sticks", """[0,0,{"LeftX":128,"LeftY":128,"RightX":128},true]""", null));

        var result = Replayer.Run(recording);

        Assert.Null(result.StoppedOn);
        Assert.Subset(
            result.Unmatched!.Select(read => read.Read).ToHashSet(),
            new HashSet<string>
            {
                "Pad input (made before ValueTuple`3.Item3 was recorded)",
                "Port.GameCues.Played call (recorded with only 0 arguments)",
                "Sticks input (made before PadSticks.RightY was recorded)",
            });
    }

    [Fact]
    public void AReplayWithAMemberFilledInNamesItAndIsNotProven()
    {
        var result = new ReplayResult(["A"], ["A"], null, 5, Filled: [new("FieldUnit.Door in Field.Read", 3)]);

        var report = DeterminismReport.Of(result);

        Assert.False(report.Passed);
        Assert.Equal("determinism: not proven, 1 lines matched; 1 members or reads newer than the recording taken as unread", report.Summary);
        Assert.Contains(
            "newer than the recording, taken as unread: FieldUnit.Door in Field.Read, first at entry 3",
            ReplayPrinting.Lines(result, report, LogScrubber.None(), said: false));
    }

    // What dev mode writes for the two field reads, saved and loaded.
    private static IReadOnlyList<RecordEntry> Recorded()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var reads = RecordedReads.Over(
            FakeReads.Make() with { Field = _ => new Fields() }, new RecordingBoundary(recorder));
        _ = reads.Field(null!).ReadOptIn(reads.Field(null!).Read()!, OptInLists.Pickups);
        using var stream = new MemoryStream();
        RecordingFile.Write(stream, recorder.Snapshot(), text => text);
        stream.Position = 0;
        return RecordingFile.Read(stream);
    }

    // One line shown to the composed mod as dev mode records it.
    private static IReadOnlyList<RecordEntry> Played(ReplayOptions options)
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var stoppable = new StoppableAnnouncer(new RecordedAnnouncer(new SilentAnnouncer(), recorder), () => { });
        var modules = options.Modules();
        var settings = new SettingsReloader(stoppable, SettingCatalogue.From(modules), _ => { })
        {
            Applied = (how, text) => recorder.Note(RecordKind.Settings, how, text),
        };
        settings.Load("{}");
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(field: new Fields()) with { Clock = () => 1000 }, stoppable, new SilentCuePlayer(),
            settings, report: null, log: null, modFolder: options.ModFolder, recorder: recorder);
        composed.Events.Shown(new LineShown(0, "0123"));
        return recorder.Snapshot();
    }

    private static ReplayBoundary Replaying(IReadOnlyList<RecordEntry> entries)
    {
        var boundary = new ReplayBoundary { Asks = new RecordedAsks(entries) };
        foreach (var entry in entries)
        {
            boundary.Set(entry);
        }
        return boundary;
    }

    private static (FieldView View, IReadOnlyList<FieldUnit> Pickups) Ask(ReplayBoundary boundary)
    {
        var field = RecordedReads.Over(FakeReads.Make(), boundary).Field(null!);
        var view = field.Read()!;
        return (view, field.ReadOptIn(view, OptInLists.Pickups));
    }

    // The entry as a build without the member wrote it.
    private static RecordEntry Without(RecordEntry entry, string member) =>
        entry with { Args = Cut(entry.Args, member), Value = Cut(entry.Value, member) };

    private static string? Cut(string? json, string member)
    {
        if (json is null)
        {
            return null;
        }
        var node = JsonNode.Parse(json);
        Remove(node, member);
        return node?.ToJsonString(RecordJson.Options) ?? "null";
    }

    private static void Remove(JsonNode? node, string member)
    {
        if (node is JsonObject thing)
        {
            thing.Remove(member);
            foreach (var (_, inner) in thing)
            {
                Remove(inner, member);
            }
        }
        else if (node is JsonArray list)
        {
            foreach (var inner in list)
            {
                Remove(inner, member);
            }
        }
    }

    // On a line shown, says what is near, read as the field's opt-in lists are.
    private sealed class PickupReader : Core.Features.IFeatureModule, ILineShownObserver
    {
        private IFieldReads? field;
        private IAnnouncer say = new SilentAnnouncer();

        public IEnumerable<Enum> Settings => [];

        public void Register(Core.Features.FeatureContext context)
        {
            field = context.Find<IFieldReads>();
            say = context.Announcer;
            context.Events.ObserveShownLines(this);
        }

        public void Observe(LineShown line)
        {
            var view = field!.Read()!;
            var pickups = field.ReadOptIn(view, OptInLists.Pickups);
            say.Announce(new Announcement($"{pickups.Count} pickups near {view.Units.Count} units", false));
        }
    }

    private sealed class Fields : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => Around;

        public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => Pickups;

        public int? MapId() => Around.MapId;

        public FieldPose? ReadPose() => Around.Pose;
    }
}
