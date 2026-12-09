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
        "SaveSlotRows.Place", "CornerAdvice.get_Wanted",
    };

    // Calls whose arguments are live views of game memory or a save's bytes: written as unrecordable.
    private static readonly HashSet<string> Unrecordable = new(StringComparer.Ordinal)
    {
        "TravelMapList.Frame", "ArchetypeTreeList.Frame", "SaveSlotRows.Built",
    };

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
    // same arguments; a question is forwarded unrecorded; an unrecordable call is written as one. A new member that
    // does none of these fails.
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
                if (Unrecordable.Contains(key))
                {
                    Assert.Equal(RecordKind.Unrecordable, entry.Kind);
                    continue;
                }
                Assert.Equal(RecordKind.Event, entry.Kind);
                var heard = (Fake)property.GetValue(replayed)!;
                heard.Calls.Clear();
                PortCalls.Raise(replayed, entry);
                var call = Assert.Single(heard.Calls);
                Assert.Equal(method.Name, call.Method.Name);
                Assert.Equal(Json(args), Json(call.Args));
            }
        }
    }

    [Fact]
    public void ASaveSlotRowsBytesAreNeverWritten()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var rows = new Rows();
        var recorded = RecordedPorts.Over(Fakes() with { SaveSlotRows = rows }, recorder);

        recorded.SaveSlotRows!.Built([0x4c, 0x65, 0x6f]);

        var entry = Assert.Single(recorder.Snapshot());
        Assert.Equal(new RecordEntry(0, RecordKind.Unrecordable, "Port.SaveSlotRows.Built", null, null), entry);
        Assert.Equal(1, rows.Built);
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
            _ when plain.IsValueType => Activator.CreateInstance(plain),
            _ => null,
        };
    }

    // The arguments as a recording writes them, delegates left out.
    private static string Json(object?[] args) =>
        JsonSerializer.Serialize(args.Where(arg => arg is not Delegate).ToArray(), RecordJson.Options);

    /// <summary>A port that keeps each call it hears.</summary>
    public class Fake : DispatchProxy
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

    private sealed class Rows : ISaveSlotRows
    {
        public int Built { get; private set; }

        void ISaveSlotRows.Built(ReadOnlySpan<byte> row) => Built++;

        public string? Place(int file) => null;
    }
}
