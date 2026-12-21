using System.Globalization;
using System.Text.Json;
using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A hand-built test map (#1871): the world, its story effects, where the walk starts, the objective rows
/// and the mod's waypoints for them.</summary>
/// <param name="World">The maps.</param>
/// <param name="Flags">The story flags at the start, and what each thing sets.</param>
/// <param name="Start">Where the walk starts.</param>
/// <param name="Objectives">The mission table's field objective rows.</param>
/// <param name="Waypoints">The <c>waypoints.json</c> rows the mod ships for these maps: the map, the objective row and
/// the spot, a row's spots in route order.</param>
/// <param name="Goal">The target a walk of the starting row must reach, for the players; none on a map that is only
/// walked by hand.</param>
/// <param name="Archive">The game's archive, for a walk over real maps: the mod reads its tables from it in place of
/// the made-up ones.</param>
/// <param name="ModData">The repository's <c>data</c> folder, for a walk over real maps: the mod gets its objectives'
/// and fields' files from it in place of <paramref name="Waypoints"/>.</param>
/// <param name="QuestStates">The quests' states the mod reads, by quest (#2424: a quest loop's way in and floor walk
/// with their quest accepted); any other quest's reads as unread.</param>
/// <param name="Followed">The quest the player chose on the quest list (#2240), which O follows from the start; none
/// when null.</param>
public sealed record FieldFixture(
    IWorldModel World, IFlagGraph Flags, Arrival Start, IReadOnlyList<ObjectiveRow>? Objectives = null,
    IReadOnlyList<(int Map, int Row, float X, float Z)>? Waypoints = null, WalkGoal? Goal = null,
    Func<Stream>? Archive = null, string? ModData = null, IReadOnlyDictionary<int, int>? QuestStates = null,
    int? Followed = null);

/// <summary>What reaching a row's target means on a test map (#1871): story flag <paramref name="Flag"/> set, by walking
/// into a trigger or confirming on a door at (<paramref name="X"/>, <paramref name="Z"/>) on map
/// <paramref name="Map"/>. The walk's judge reads it; the follow-the-mod player never does, and the scripted route
/// player only to plan its route.</summary>
/// <param name="Flag">The flag the target sets.</param>
/// <param name="Map">The map the target is on.</param>
/// <param name="X">Its position.</param>
/// <param name="Z">Its other ground axis.</param>
/// <param name="Confirm">Whether the target is a door the player confirms on, rather than a spot to walk into.</param>
/// <param name="Y">Its height, when known: the floor the route must end on.</param>
public sealed record WalkGoal(int Flag, int Map, float X, float Z, bool Confirm = false, float? Y = null);

/// <summary>The whole mod composed over a <see cref="FakeFieldGame"/> (#1871): the composition the hook layer makes
/// (ADR 0026), fed the fake's reads, its archive and its message text, with a clock that moves only as the walk does.
/// Each <see cref="Hold"/> runs input frames through the mod's own <see cref="InputFrame"/> and hands the game what the
/// mod hands on. What the mod says is in <see cref="Said"/>, its sounds in <see cref="Cues"/>. The mod's background
/// reads run on a <see cref="FrameScheduler"/> before each frame, so none races a key press.</summary>
public sealed class VirtualField : IDisposable
{
    /// <summary>One input frame's length: the walk's own choice, not a measure of the game's input rate.</summary>
    public const int FrameMilliseconds = 20;

    private readonly RecordingAnnouncer announcer = new();
    private readonly FrameScheduler background = new();
    private readonly InputFrame frame;
    private readonly string modFolder;
    private long now = 100_000;

    private VirtualField(FieldFixture fixture, string settingsFile)
    {
        Game = new FakeFieldGame(fixture.World, fixture.Flags, fixture.Start, fixture.Objectives, fixture.Archive);
        modFolder = Directory.CreateTempSubdirectory("metaphor-field-walk-").FullName;
        WriteModData(fixture);
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        Composed = ModComposition.Compose(
            modules,
            FakeReads.Make(field: Game.Reads) with
            {
                StoryFlag = Game.StoryFlag,
                OpenArchive = Game.OpenArchive,
                QuestState = quest => fixture.QuestStates is { } states && states.TryGetValue(quest, out var state) ? state : null,
                Clock = () => now,
                Background = background,
            },
            new StoppableAnnouncer(announcer, () => { }), Cues, settings, report: null, log: null, modFolder,
            store: new SettingsText(settingsFile));
        // As the hook layer does once its hooks are in: the field tables load from the archive (ModEntryPoint), and the
        // game compiles its message files as it goes.
        var tables = Composed.Context.Find<FieldTablesSource>() ?? throw new InvalidOperationException("no field tables");
        tables.LoadInBackground(Game.OpenArchive, _ => { }).Wait();
        foreach (var file in Game.MessageFiles())
        {
            Composed.Events.Compiled(file);
        }
        background.RunPending();
        // The quest chosen on the quest list, as the follow key there would (#2240): the menu isn't walked.
        if (fixture.Followed is { } quest)
        {
            Composed.Context.Find<FollowedQuest>()?.Toggle(quest, null);
        }
        Fixture = fixture;
        frame = new InputFrame(
            new NoWindow(), Composed.Screens, Composed.Context.Controls, watcher: null, padWatcher: null,
            Composed.LastDevice, block: Composed.Context.Find<IInputBlock>());
    }

    // The settings file, in memory: the mod writes to it (a first-time tip said), and with no store at all that write
    // fails and puts every setting back to its default, mid-walk.
    private sealed class SettingsText(string text) : ISettingsStore
    {
        private string text = text;

        public string? Read() => text;

        public void Write(string text) => this.text = text;
    }

    /// <summary>Where the mod's background reads run, between frames.</summary>
    public FrameScheduler Background => background;

    /// <summary>The test map walked.</summary>
    public FieldFixture Fixture { get; }

    /// <summary>The fake game.</summary>
    public FakeFieldGame Game { get; }

    /// <summary>The composed mod.</summary>
    public ComposedMod Composed { get; }

    /// <summary>Every line the mod said, in order.</summary>
    public IReadOnlyList<Announcement> Said => announcer.Said;

    /// <summary>Every sound the mod played or held, in order.</summary>
    public RecordedCues Cues { get; } = new();

    /// <summary>The milliseconds the walk has run.</summary>
    public long Now => now;

    /// <summary>The mod over <paramref name="fixture"/>, its settings <paramref name="settingsFile"/> (the defaults
    /// unless given).</summary>
    public static VirtualField Start(FieldFixture fixture, string settingsFile = "{}") => new(fixture, settingsFile);

    /// <summary>Holds <paramref name="keys"/> for <paramref name="milliseconds"/>, frame by frame: the mod's controls
    /// take each read, and the game gets the keys they hand on.</summary>
    public void Hold(int milliseconds, params int[] keys)
    {
        for (var left = milliseconds; left > 0; left -= FrameMilliseconds)
        {
            now += FrameMilliseconds;
            background.RunPending();
            var handed = frame.Keys(keys).Keys;
            Game.Frame(handed, FrameMilliseconds);
        }
    }

    /// <summary>Presses <paramref name="key"/> once: a frame with it held, then one with it let go.</summary>
    public void Press(int key)
    {
        Hold(FrameMilliseconds, key);
        Hold(FrameMilliseconds);
    }

    /// <summary>Lets <paramref name="milliseconds"/> pass with no key held.</summary>
    public void Wait(int milliseconds) => Hold(milliseconds);

    /// <summary>The lines said from line <paramref name="from"/> on, as text.</summary>
    public IReadOnlyList<string> SaidSince(int from) => [.. Said.Skip(from).Select(line => line.Text)];

    public void Dispose()
    {
        Composed.SpeechTiming.Dispose();
        Directory.Delete(modFolder, recursive: true);
    }

    // The mod's own data for the fixture: a names-table file per map for its exits and things to examine
    // (data/names/<map>.json, docs/contributors/how-to/name-a-nearby-thing.md), and the waypoints
    // (data/objectives/waypoints.json).
    private void WriteModData(FieldFixture fixture)
    {
        var names = Directory.CreateDirectory(Path.Combine(modFolder, "data", "names")).FullName;
        foreach (var map in fixture.World.Maps)
        {
            var rows = map.Things
                .Where(thing => thing is { Kind: ThingKind.Exit or ThingKind.Examine, Name: not null })
                .ToDictionary(
                    thing => thing.Id,
                    thing => new { name = thing.Name, kind = thing.Kind == ThingKind.Exit ? "exit" : "examine" });
            if (rows.Count > 0)
            {
                File.WriteAllText(
                    Path.Combine(names, map.Id.ToString(CultureInfo.InvariantCulture) + ".json"),
                    JsonSerializer.Serialize(new { map = map.Id, objects = rows }));
            }
        }
        var objectives = Directory.CreateDirectory(Path.Combine(modFolder, "data", "objectives")).FullName;
        if (fixture.ModData is { } data)
        {
            // The files the mod ships for the field: its objectives' (waypoints, story triggers and the rest) and the
            // fields' own, not the per-map world model.
            Copy(Path.Combine(data, "objectives"), objectives);
            Copy(Path.Combine(data, "fields"), Directory.CreateDirectory(Path.Combine(modFolder, "data", "fields")).FullName);
            return;
        }
        var waypoints = (fixture.Waypoints ?? []).Select(point =>
        {
            var map = fixture.World.Map(point.Map) ?? throw new InvalidOperationException($"no map {point.Map}");
            return new { field = MapIconPoints.FieldName(map.FileA, map.FileB), row = point.Row, x = point.X, z = point.Z };
        });
        File.WriteAllText(Path.Combine(objectives, "waypoints.json"), JsonSerializer.Serialize(new { waypoints }));
    }

    // Copies the JSON files directly in folder `from` to folder `to`.
    private static void Copy(string from, string to)
    {
        foreach (var file in Directory.Exists(from) ? Directory.GetFiles(from, "*.json") : [])
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
        }
    }

    // No dialogue window and no menu: the field's idle scene.
    private sealed class NoWindow : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }
}

/// <summary>One call the mod made on its sound player: a tone held on <paramref name="Channel"/>
/// (<paramref name="Tone"/>), a channel silenced (no tone), or a cue played (<paramref name="Played"/>, at
/// <paramref name="Pan"/>).</summary>
public sealed record CueCall(ToneChannel? Channel, HeldTone? Tone, Cue? Played, double Pan = 0);

/// <summary>The sounds the mod played and held, in order.</summary>
public sealed class RecordedCues : ICuePlayer
{
    private readonly Lock gate = new();
    private readonly List<CueCall> calls = [];

    /// <summary>Each tone held on <paramref name="channel"/>, in order.</summary>
    public IReadOnlyList<HeldTone> Held(ToneChannel channel)
    {
        lock (gate)
        {
            return [.. calls.Where(call => call.Channel == channel && call.Tone is not null).Select(call => call.Tone!.Value)];
        }
    }

    /// <summary>Every call from call <paramref name="from"/> on.</summary>
    public IReadOnlyList<CueCall> Since(int from)
    {
        lock (gate)
        {
            return [.. calls.Skip(from)];
        }
    }

    /// <summary>How many calls have been made, to look only at later ones.</summary>
    public int Count
    {
        get
        {
            lock (gate)
            {
                return calls.Count;
            }
        }
    }

    /// <summary>Each tone held on <paramref name="channel"/> from call <paramref name="from"/> on.</summary>
    public IReadOnlyList<HeldTone> HeldSince(int from, ToneChannel channel)
    {
        lock (gate)
        {
            return [.. calls.Skip(from).Where(call => call.Channel == channel && call.Tone is not null)
                .Select(call => call.Tone!.Value)];
        }
    }

    public void Play(Cue cue) => Add(new(null, null, cue));

    public void Play(Cue cue, double pan) => Add(new(null, null, cue, pan));

    public void Hold(ToneChannel channel, HeldTone tone) => Add(new(channel, tone, null));

    public void Silence(ToneChannel channel) => Add(new(channel, null, null));

    private void Add(CueCall call)
    {
        lock (gate)
        {
            calls.Add(call);
        }
    }
}
