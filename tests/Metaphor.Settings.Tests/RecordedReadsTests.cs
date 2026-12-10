using System.Reflection;
using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Core.Settings;

namespace Metaphor.Settings.Tests;

/// <summary>The recording's read seam (#1872, ADR 0035): every game read the composition gets passes the boundary,
/// none by a default interface member, and with dev mode off the reads are the hook layer's own.</summary>
[Trait("Category", "Unit")]
public sealed class RecordedReadsTests
{
    // Not reads of game state: the archive is a file, the motors an output, the background scheduler the mod's own
    // timing (#1871), the timers too, whose firings are events (#1872). The clock is read through the boundary (#1872).
    private static readonly string[] NotReads =
        [nameof(GameReads.OpenArchive), nameof(GameReads.PadMotors), nameof(GameReads.Background), nameof(GameReads.Timers)];

    [Fact]
    public void EveryMemberOfEveryReadInterfaceIsForwardedNotLeftToItsDefault()
    {
        var decorators = typeof(RecordedReads).GetNestedTypes(BindingFlags.NonPublic);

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
    public void EveryReadOfTheGameReadsPassesTheBoundary()
    {
        var reads = Stand(FakeReads.Make());

        var recorded = RecordedReads.Over(reads, new Counting());

        foreach (var property in typeof(GameReads).GetProperties().Where(property => !NotReads.Contains(property.Name)))
        {
            Assert.True(
                !ReferenceEquals(property.GetValue(reads), property.GetValue(recorded)),
                $"{property.Name} is not recorded");
        }
    }

    [Fact]
    public void WithoutARecorderTheCompositionGetsTheHookLayersOwnReads()
    {
        var field = new FieldStandIn();

        var composed = Compose(FakeReads.Make(field: field), recorder: null);

        Assert.Same(field, composed.Field);
    }

    [Fact]
    public void TheClockIsRecordedOnceAsAHeaderAtTheStart()
    {
        var recorder = new RollingRecorder(() => 40, window: null);

        Compose(FakeReads.Make() with { Clock = () => 5000 }, recorder);

        var clock = Assert.Single(recorder.Snapshot(), entry => entry.Name == RecordedReads.ClockHeader);
        Assert.Equal(new RecordEntry(40, RecordKind.Header, RecordedReads.ClockHeader, null, "5000"), clock);
    }

    [Fact]
    public void WithARecorderEachEventComesBeforeTheReadsItsHandlingMakes()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        // A module, registered before anything a test could add, that reads a story flag as it hears a line shown.
        var composed = Compose(FakeReads.Make() with { StoryFlag = _ => true }, recorder, new ReadsOnShown());

        composed.Events.Shown(new LineShown(0, "0123"));

        var entries = recorder.Snapshot().ToList();
        var shown = entries.FindIndex(entry => entry.Name == RecordedEvents.Shown);
        var read = entries.FindIndex(entry => entry is { Name: "StoryFlag", Args: "[5]" });
        Assert.True(shown >= 0 && read > shown, $"shown at {shown}, read at {read}");
    }

    [Fact]
    public void ATypedNameIsToldToTheScrubberAsItIsRead()
    {
        var name = new byte[TypedNameText.Size];
        "Avelyn"u8.ToArray().Select((b, i) => (b, i)).ToList().ForEach(pair => name[pair.i * 4] = pair.b);
        var scrubber = new LogScrubber([]);
        var reads = RecordedReads.Over(
            FakeReads.Make(names: new OneName(name)), new RecordingBoundary(new RollingRecorder(() => 0, null)),
            scrubber.AddName);

        reads.Names.TypedName(TypedName.Hero);

        Assert.Equal(LogScrubber.Name + " waits.", scrubber.Scrub("Avelyn waits."));
    }

    private sealed class ReadsOnShown : Core.Features.IFeatureModule, ILineShownObserver
    {
        private Func<int, bool?> flag = _ => null;

        public IEnumerable<Enum> Settings => [];

        public void Register(Core.Features.FeatureContext context)
        {
            flag = context.StoryFlag;
            context.Events.ObserveShownLines(this);
        }

        public void Observe(LineShown line) => flag(5);
    }

    [Fact]
    public void ATypedNameIsRecordedAsTheStandInWhileTheModGetsTheName()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var name = new byte[TypedNameText.Size];
        "Avelyn"u8.ToArray().Select((b, i) => (b, i)).ToList().ForEach(pair => name[pair.i * 4] = pair.b);
        var reads = RecordedReads.Over(FakeReads.Make(names: new OneName(name)), new RecordingBoundary(recorder));

        var got = reads.Names.TypedName(TypedName.Hero);

        Assert.Equal("Avelyn", TypedNameText.Decode(got));
        var kept = RecordJson.Read<byte[]>(Assert.Single(recorder.Snapshot()).Value!);
        Assert.Equal(LogScrubber.Name, TypedNameText.Decode(kept));
    }

    private static ComposedMod Compose(GameReads reads, IRecorder? recorder, Core.Features.IFeatureModule? first = null)
    {
        var announcer = new RecordingAnnouncer();
        var modules = first is null ? FeatureModules.Create() : [first, .. FeatureModules.Create()];
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load("{}");
        return ModComposition.Compose(
            modules, reads, new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null,
            log: null, modFolder: Path.Combine(Path.GetTempPath(), "metaphor-recording-test-no-such-folder"),
            recorder: recorder);
    }

    // Every optional read given a stand-in, so each can be seen wrapped.
    private static GameReads Stand(GameReads reads)
    {
        foreach (var property in typeof(GameReads).GetProperties())
        {
            if (property.PropertyType.IsInterface && property.GetValue(reads) is null)
            {
                var standIn = typeof(DispatchProxy).GetMethod(nameof(DispatchProxy.Create), 2, Type.EmptyTypes)!
                    .MakeGenericMethod(property.PropertyType, typeof(DefaultsProxy)).Invoke(null, null);
                property.SetValue(reads, standIn);
            }
        }
        return reads;
    }

    // A read interface's stand-in that answers every call with the type's default.
    public class DefaultsProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.ReturnType.IsValueType && targetMethod.ReturnType != typeof(void)
                ? Activator.CreateInstance(targetMethod.ReturnType)
                : null;
    }

    private sealed class Counting : IReadBoundary
    {
        public T Read<T>(string name, string? args, Func<T> live) => live();

        public T ReadPrivate<T>(string name, string? args, Func<T> live, Func<T, T> standIn) => live();
    }

    private sealed class FieldStandIn : Features.Field.IFieldReads
    {
        public bool InFreeRoam() => false;

        public Features.Field.FieldView? Read() => null;

        public int? MapId() => 7;

        public Features.Field.FieldPose? ReadPose() => null;
    }

    private sealed class OneName(byte[] name) : IGameNameMemory
    {
        public byte[]? CharacterEntry(int character) => null;

        public int? FollowerCharacter(int follower) => null;

        public bool? StoryFlag(int flag) => null;

        public byte[]? TypedName(TypedName which) => name;
    }
}
