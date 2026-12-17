using System.Reflection;
using System.Text.Json;
using Metaphor.Composition;
using Metaphor.Core.Menus;
using Metaphor.Core.Recording;
using Metaphor.Features.Menus;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>The recording's port seam (#1872, ADR 0035): every port the hooks call into a module through is decorated,
/// every call on it is recorded where it enters and raised again on replay, or is one of the few listed below.
/// HookPortsRuleTests checks the hooks reach the modules only through these ports.</summary>
[Trait("Category", "Unit")]
public sealed class RecordedPortsTests
{
    // The hooks' questions about the mod's own state, not calls into it: forwarded, not recorded.
    private static readonly HashSet<string> Questions = new(StringComparer.Ordinal)
    {
        "BattleRounds.get_Wanted", "Layouts.get_Any", "Layouts.Wants", "MoviePause.get_Any", "MoviePause.Observe",
        "MoviePauseCalls.get_Any", "GameCues.get_Any", "FieldPlace.Name", "MovieCuePause.get_Wanted",
        "SaveSlotRows.Place", "CornerAdvice.get_Wanted", "StoryFlagWrites.Take", "MapJumps.Take",
        "MapJumps.get_Wanted", "FieldPause.CrowdStepSeconds",
    };

    // #1483: the question's answer comes back through the recording, so a dev-mode run holds the crowd too.
    [Theory]
    [InlineData(true, 0.0)]
    [InlineData(false, 1.0)]
    public void TheCrowdStepsTimeComesBackThroughTheRecording(bool paused, double expected)
    {
        var pause = new SettingsFieldPause(() => paused);
        pause.FieldFrame((_, _) => { });
        var recorded = RecordedPorts.Over(Fakes() with { FieldPause = pause }, new RollingRecorder(() => 0, window: null));

        Assert.Equal(expected, recorded.FieldPause!.CrowdStepSeconds(1.0));
    }

    [Fact]
    public void EveryMemberOfEveryPortIsForwardedNotLeftToItsDefault()
    {
        var decorators = typeof(RecordedPorts).GetNestedTypes(BindingFlags.NonPublic);

        Assert.NotEmpty(decorators);
        foreach (var decorator in decorators)
        {
            foreach (var face in decorator.GetInterfaces())
            {
                var map = decorator.GetInterfaceMap(face);
                Assert.All(map.TargetMethods, method => Assert.Equal(decorator, method.DeclaringType));
            }
        }
    }

    [Fact]
    public void EveryPortIsRecorded()
    {
        var ports = Fakes();

        var recorded = RecordedPorts.Over(ports, new RollingRecorder(() => 0, window: null));

        foreach (var property in typeof(ModPorts).GetProperties())
        {
            Assert.True(!ReferenceEquals(property.GetValue(ports), property.GetValue(recorded)), $"{property.Name} is not recorded");
        }
    }

    // Every member of every port: a call is recorded before the port hears it and a replay raises it again with the
    // same arguments (a view handed in is answered from the recording's reads); a question is forwarded unrecorded. A
    // new member that does neither fails, and none is written as unrecordable (#1872).
    [Fact]
    public void EachCallIsRecordedThenRaisedAgainOnReplayOrIsListed()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var recorded = RecordedPorts.Over(Fakes(), recorder);
        var replayed = Fakes();
        foreach (var property in typeof(ModPorts).GetProperties())
        {
            foreach (var method in Members(property.PropertyType).Where(method => !HasSpan(method)))
            {
                var key = $"{property.Name}.{method.Name}";
                var before = recorder.Snapshot().Count;
                var args = method.GetParameters().Select(parameter => Sample(parameter.ParameterType)).ToArray();

                method.Invoke(property.GetValue(recorded), args);

                var entries = recorder.Snapshot().Skip(before).ToList();
                if (Questions.Contains(key))
                {
                    Assert.True(entries.Count == 0, $"{key} is a question but was recorded");
                    continue;
                }
                var entry = Assert.Single(entries);
                Assert.Equal(RecordedPorts.Prefix + key, entry.Name);
                Assert.Equal(RecordKind.Event, entry.Kind);
                var heard = (IHeard)property.GetValue(replayed)!;
                heard.Calls.Clear();
                PortCalls.Raise(replayed, entry, new ReplayBoundary());
                var call = Assert.Single(heard.Calls);
                Assert.Equal(method.Name, call.Method.Name);
                Assert.Equal(Json(method, args), Json(call.Method, call.Args));
            }
        }
    }

    // A row record holds more of the save than the list reads: only its file and place are written, and a replay hands
    // the rows the same place (#1872; it was unrecordable, and every replay through a save list stopped on it).
    [Fact]
    public void ASaveSlotRowIsRecordedAsItsFileAndPlaceNeverItsBytes()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var recorded = RecordedPorts.Over(Fakes() with { SaveSlotRows = new SaveSlotRows() }, recorder);
        var row = new byte[SaveSlotRows.RowSize];
        row[0] = 3;
        "Gate".Select((c, i) => (c, i)).ToList().ForEach(x => row[0x68 + (x.i * 4)] = (byte)x.c);
        // Bytes the rows don't read, as a save's other text would be.
        "Hero".Select((c, i) => (c, i)).ToList().ForEach(x => row[0x30 + (x.i * 4)] = (byte)x.c);

        recorded.SaveSlotRows!.Built(row);

        var entry = Assert.Single(recorder.Snapshot());
        Assert.Equal(new RecordEntry(0, RecordKind.Event, "Port.SaveSlotRows.Built", """[{"File":3,"Place":"Gate"}]""", null), entry);
        var replayed = Fakes() with { SaveSlotRows = new SaveSlotRows() };
        PortCalls.Raise(replayed, entry);
        Assert.Equal("Gate", replayed.SaveSlotRows!.Place(3));
        Assert.Equal("Gate", recorded.SaveSlotRows.Place(3));
    }

    [Fact]
    public void ARowRecordOfAnotherSizeIsNotRecorded()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var recorded = RecordedPorts.Over(Fakes(), recorder);

        recorded.SaveSlotRows!.Built([0x4c, 0x65, 0x6f]);

        Assert.Empty(recorder.Snapshot());
    }

    // The typed text is the player's name (#585): the port hears it, the recording a stand-in of its length.
    [Fact]
    public void ANameEntryFramesTextIsRecordedAsAStandInOfItsLength()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var ports = Fakes();
        var recorded = RecordedPorts.Over(ports, recorder);

        recorded.NameEntry!.Observe(new NameEntryFrame(5, true, "Leon"));

        var entry = Assert.Single(recorder.Snapshot());
        Assert.DoesNotContain("Leon", entry.Args, StringComparison.Ordinal);
        Assert.Contains("\"xxxx\"", entry.Args, StringComparison.Ordinal);
        var heard = Assert.Single(((Fake)ports.NameEntry!).Calls);
        Assert.Equal("Leon", ((NameEntryFrame)heard.Args[0]!).Text);
    }

    [Fact]
    public void WithoutARecorderTheHooksGetTheModulesOwnPorts()
    {
        var composed = ModCompositionTests.Compose(new Core.Announcements.SilentAnnouncer());

        Assert.Same(composed.Context.Layouts, composed.Ports.Layouts);
        Assert.Same(composed.Context.GameCues, composed.Ports.GameCues);
    }

    [Fact]
    public void ARecordedPortCallReplaysAndAViewStopsTheReplay()
    {
        var recording = ReplayTests.Record(composed =>
        {
            composed.Ports.GameCues.Played(3);
            composed.Ports.Layouts.Played(new LayoutAnimation("camp_menu", 2));
        });
        Assert.Contains(recording, entry => entry.Name == "Port.Layouts.Played");

        Assert.Null(Replayer.Run(recording).StoppedOn);

        var viewed = recording.Append(new(1, RecordKind.Unrecordable, "Port.TravelMapList.Frame", null, null)).ToList();
        Assert.Equal("Port.TravelMapList.Frame (not recorded)", Replayer.Run(viewed).StoppedOn);
    }

    // The tree's and the travel map's frames hand in live views of game memory: each read the list makes of the view
    // is recorded after the call, and a replay answers the view from them (#1872; the calls were unrecordable, and a
    // replay through the Archetype Tree stopped on its first frame).
    [Fact]
    public void AViewsFrameIsRecordedWithTheViewsReadsAndReplays()
    {
        var tree = new TreeView();
        var map = new MapView();
        var now = 1000L;
        var recording = ReplayTests.Record(
            composed =>
            {
                for (var frame = 0; frame < 4; frame++)
                {
                    composed.Ports.ArchetypeTreeList!.Frame(tree);
                    composed.Ports.TravelMapList!.Frame(map);
                    // The map closed and opened again, by the mod's clock: the list says where the pin is again.
                    now += frame == 1 ? 10_000 : 16;
                }
            },
            clock: () => now);

        Assert.Contains(recording, entry => entry is { Kind: RecordKind.Event, Name: "Port.ArchetypeTreeList.Frame" });
        Assert.Contains(recording, entry => entry is { Kind: RecordKind.Read } && entry.Name.StartsWith("TravelMapView.", StringComparison.Ordinal));
        var result = Replayer.Run(recording);
        Assert.Null(result.StoppedOn);
        Assert.True(DeterminismReport.Of(result).Passed, DeterminismReport.Of(result).Summary);
        Assert.Equal(2, result.Said.Count);
    }

    // Every member of the tree's view, read through a recording, then answered from it with no live view.
    [Fact]
    public void ATreeViewsReadsAnswerAReplayWithoutTheGame()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var live = RecordedViews.Tree(new TreeView(), new RecordingBoundary(recorder));
        object[] read = [live.TakesInput, live.InputNote, live.Focused!, live.Character!, live.Nodes, live.MoveTo(4), live.Position(4)!, live.StudyCost(4)!, live.Unnamed!, live.Unlock!];
        var replay = new ReplayBoundary();
        foreach (var entry in recorder.Snapshot())
        {
            replay.Set(entry);
        }

        var view = RecordedViews.Tree(null, replay);

        object[] answered = [view.TakesInput, view.InputNote, view.Focused!, view.Character!, view.Nodes, view.MoveTo(4), view.Position(4)!, view.StudyCost(4)!, view.Unnamed!, view.Unlock!];
        Assert.Equal(JsonSerializer.Serialize(read, RecordJson.Options), JsonSerializer.Serialize(answered, RecordJson.Options));
        Assert.Empty(replay.TakeMissing());
    }

    private sealed class TreeView : IArchetypeTreeView
    {
        public bool TakesInput => true;

        public string InputNote => "takes input";

        public int? Focused => 3;

        public int? Character => 2;

        public IReadOnlyList<ArchetypeTreeNode> Nodes => [new(3, 1), new(4, 1)];

        public bool MoveTo(int id) => true;

        public (float X, float Y)? Position(int id) => (id * 10f, 5f);

        public int? StudyCost(int id) => id * 1000;

        public IReadOnlyList<int>? Unnamed => [4];

        public ArchetypeUnlock? Unlock => new("Maria", 5);
    }

    private sealed class MapView : ITravelMapView
    {
        public (int Kind, int Id)? Pin => (0, 2);

        public bool TakesInput => true;

        public IReadOnlyList<TravelMapPlace> Places(int kind) => [new(kind, 2, 1f, 2f, new(3, 4), 1, true)];

        public void Jump(TravelMapPlace place)
        {
        }
    }

    private static ModPorts Fakes()
    {
        var ports = new ModPorts
        {
            Layouts = Make<ILayoutAnimations>(),
            MoviePause = Make<IMoviePauseRequests>(),
            MoviePauseCalls = Make<IMoviePauseCalls>(),
            GameCues = Make<Core.Cues.IGameCues>(),
            ItemGetWindows = Make<IItemGetWindows>(),
            FieldRewardGrants = Make<Core.IFieldRewardGrants>(),
        };
        foreach (var property in typeof(ModPorts).GetProperties().Where(property => property.GetValue(ports) is null))
        {
            property.SetValue(ports, property.PropertyType == typeof(ISaveSlotRows)
                ? new Rows()
                : DispatchProxy.Create(property.PropertyType, typeof(Fake)));
        }
        return ports;
    }

    private static T Make<T>()
        where T : class => DispatchProxy.Create<T, Fake>();

    private static IEnumerable<MethodInfo> Members(Type face) =>
        face.GetMethods().Concat(face.GetInterfaces().SelectMany(inner => inner.GetMethods()));

    private static bool HasSpan(MethodInfo method) => method.GetParameters().Any(parameter => parameter.ParameterType.IsByRefLike);

    // A value for a parameter: a number, text, a list, a delegate that does nothing, or a type's default.
    private static object? Sample(Type type)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        return plain switch
        {
            _ when plain == typeof(int) => 7,
            _ when plain == typeof(long) => 9L,
            _ when plain == typeof(bool) => true,
            _ when plain == typeof(double) => 1.5,
            _ when plain == typeof(string) => "MES_x",
            _ when plain == typeof(IReadOnlyList<long>) => new List<long> { 1, 2 },
            _ when plain == typeof(IReadOnlyList<int>) => new List<int> { 3 },
            _ when plain == typeof(NameEntryFrame) => new NameEntryFrame(5, false, "xx"),
            _ when plain == typeof(LayoutAnimation) => new LayoutAnimation("camp_menu", 2),
            _ when plain == typeof(Action<double, bool>) => new Action<double, bool>((_, _) => { }),
            // The records the battle and field ports take, with values, so each goes through the JSON and back.
            _ when plain == typeof(Core.Battle.BattleHit) => new Core.Battle.BattleHit(
                11, -30, 70, 2, Core.Battle.BattleSide.Unknown, 1, 100, 4, 1)
            { Inflicted = 8, Removed = 2 },
            _ when plain == typeof(Core.Battle.BattleRound) => new Core.Battle.BattleRound(3, 2, false),
            _ when plain == typeof(Core.Battle.BattleResultNumbers) => new Core.Battle.BattleResultNumbers(10, 20, 30, 40),
            _ when plain == typeof(IReadOnlyList<Core.Battle.BattleSpoil>) =>
                new List<Core.Battle.BattleSpoil> { new(5, 2) },
            _ when plain == typeof(Core.Battle.BannerName) => new Core.Battle.BannerName(12, "BTL_X"),
            _ when plain == typeof(Core.FieldRewardGrant) => new Core.FieldRewardGrant([new(7, 1)]),
            _ when plain == typeof(Core.Messages.MessageReference) => new Core.Messages.MessageReference(3, 4),
            _ when plain == typeof(SaveSlotRow) => new SaveSlotRow(2, "Region: Area"),
            _ when plain.IsValueType => Activator.CreateInstance(plain),
            _ => null,
        };
    }

    // The arguments as a recording writes them, delegates and views left out.
    private static string Json(MethodInfo method, object?[] args) =>
        JsonSerializer.Serialize(
            args.Where((_, i) => method.GetParameters()[i].ParameterType is var type && !typeof(Delegate).IsAssignableFrom(type)
                && type != typeof(IArchetypeTreeView) && type != typeof(ITravelMapView)).ToArray(),
            RecordJson.Options);

    /// <summary>A port that keeps each call it hears.</summary>
    public interface IHeard
    {
        List<(MethodInfo Method, object?[] Args)> Calls { get; }
    }

    /// <summary>A port that keeps each call it hears.</summary>
    public class Fake : DispatchProxy, IHeard
    {
        public List<(MethodInfo Method, object?[] Args)> Calls { get; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            Calls.Add((targetMethod, args ?? []));
            var returns = targetMethod.ReturnType;
            return returns.IsValueType && returns != typeof(void) ? Activator.CreateInstance(returns) : null;
        }
    }

    // A DispatchProxy can't take the hooks' span, so the save rows' fake is written out.
    private sealed class Rows : ISaveSlotRows, IHeard
    {
        public List<(MethodInfo Method, object?[] Args)> Calls { get; } = [];

        public int Bytes { get; private set; }

        void ISaveSlotRows.Built(ReadOnlySpan<byte> row) => Bytes++;

        void ISaveSlotRows.Built(SaveSlotRow row) =>
            Calls.Add((typeof(ISaveSlotRows).GetMethod(nameof(ISaveSlotRows.Built), [typeof(SaveSlotRow)])!, [row]));

        public string? Place(int file) => null;
    }
}
