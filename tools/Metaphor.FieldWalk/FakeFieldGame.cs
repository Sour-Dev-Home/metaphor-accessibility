using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Metaphor.Core;
using Metaphor.Core.Messages;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A field objective row of the fake game's mission table: the story flag that makes it current, and its
/// text.</summary>
public sealed record ObjectiveRow(int Flag, string Text);

/// <summary>The field game a virtual walk plays (#1871), in place of Metaphor: where the player stands and faces, the
/// current map, the story flags, and the state of the things placed on the maps, over a <see cref="IWorldModel"/> and
/// a <see cref="IFlagGraph"/>. It gives the composed mod what the hook layer would: the field reads
/// (<see cref="Reads"/>), the story flags (<see cref="StoryFlag"/>), the archive's map and objective tables
/// (<see cref="OpenArchive"/>) and the message text the game compiles (<see cref="MessageFiles"/>). Made-up maps only;
/// no game data, and none of the game's behaviour beyond what a test map needs: no enemies, no scenes, no time of
/// day.</summary>
public sealed class FakeFieldGame
{
    /// <summary>How fast the player walks, in game units a second: the fake's own choice, not the game's.</summary>
    public const float WalkSpeed = 300;

    /// <summary>How far up or down the player steps from one frame to the next; a bigger rise is a wall.</summary>
    public const float Climb = 30;

    /// <summary>How near the player must be to confirm on a door: the doors' reach the mod assumes (150).</summary>
    public const float DoorReach = 150;

    /// <summary>How near a closed door lets the player's centre come (#2037): less than
    /// <see cref="DoorReach"/>, so it can be opened, and enough to shut the openings of the chapter 1 doors, up to 300
    /// units wide for a body of radius <see cref="BodyRadius"/>. The game's own door shape is [NEEDS VERIFICATION].
    /// </summary>
    public const float ClosedDoor = 100;

    /// <summary>How near the player must be to talk to a person (#1871 row 23). The game's talk distance isn't pinned
    /// (docs/findings/field-npc-talk-prompt-flag-static.md) [NEEDS VERIFICATION]: 300 assumes it reaches across a
    /// counter, as both barracks clerks stand 262 and 263 units past the walkable ground's end
    /// (docs/findings/objective-row-23-bounty-clerk-static.md).</summary>
    public const float TalkReach = 300;

    /// <summary>Where the fake game's map names are compiled from: <c>MapName.msg</c>, the file "where am I" reads.
    /// </summary>
    public const string MapNamePath = "EN/message/MapName.msg";

    /// <summary>Where the fake game's objective texts are compiled from; made up.</summary>
    public const string ObjectivesMessagePath = "EN/message/FieldWalkMission.msg";

    // The movement keys (VK_* in WinUser.h): W, A, S, D, then the arrows' up, left, down, right.
    private const int W = 0x57;
    private const int A = 0x41;
    private const int S = 0x53;
    private const int D = 0x44;
    private const int Up = 0x26;
    private const int Left = 0x25;
    private const int Down = 0x28;
    private const int Right = 0x27;

    // The game's confirm key on the keyboard (Enter).
    private const int Confirm = 0x0D;

    /// <summary>How far the player's body reaches round its centre, for a trigger's box and a wall's nearness
    /// (<see cref="NavSurface"/>): the smaller of the two common agent radii of the navmeshes (the <c>radius</c> of the
    /// per-field files' <c>nav</c> is 50 in 161 of them and 100 in 186). The player's real radius, and that the
    /// game's volumes test the body, not the centre, are [NEEDS VERIFICATION].</summary>
    public const float BodyRadius = 50;

    /// <summary>How long the player is out of free roam when a way on lands them somewhere, which ends the mod's guidance
    /// as the game's map change does (the session logs of #1871's 2026-12-16 comment, on map 151). How long the game
    /// takes is [NEEDS VERIFICATION].</summary>
    public const int MapChangeMilliseconds = 1500;

    /// <summary>How long using an action spot (#2054) keeps the player out of free roam: ours. How long the game's jumps
    /// take, and whether it ends free roam for them, is [NEEDS VERIFICATION].</summary>
    public const int CrossingMilliseconds = 1200;

    /// <summary>The thing id a map's entry effects are read under (<see cref="TriggerKind.Entry"/>).</summary>
    public const string EntryThing = "entry";

    // How far above or below a spot the player lands on the ground when arriving.
    private const float ArrivalSnap = 200;

    private readonly IFlagGraph graph;
    private readonly HashSet<int> flags;
    private readonly HashSet<(int Map, string Thing)> inside = [];
    private readonly HashSet<(int Map, string Door)> opened = [];
    private readonly List<(int Map, PlacedThing Spot)> crossed = [];
    private readonly Func<Stream>? archive;
    private bool confirmHeld;

    // Whether the player walked into the hole they are over by its From edge: one they back out of isn't crossed.
    private bool enteredAtFrom;
    private int changing;

    /// <summary>A fake game over <paramref name="world"/>; its archive is the made-up tables, or
    /// <paramref name="archive"/> when given: the game's own, for a walk over real maps.</summary>
    public FakeFieldGame(
        IWorldModel world, IFlagGraph graph, Arrival start, IReadOnlyList<ObjectiveRow>? objectives = null,
        Func<Stream>? archive = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(start);
        World = world;
        this.graph = graph;
        this.archive = archive;
        flags = [.. graph.Start];
        Objectives = objectives ?? [];
        Arrive(start);
        Reads = new GameField(this);
    }

    /// <summary>How many times the player has arrived on a map, the start included.</summary>
    public int Arrived { get; private set; }

    /// <summary>Each action spot the player used (#2054) and each hole in the floor they walked over (#1580,
    /// <see cref="ThingKind.Hole"/>), in order: where the walk takes the game to let them over a break in the floor, which
    /// no walk has seen it do. A menu they left a map by (<see cref="ThingKind.Menu"/>)
    /// a door whose scene put them past it, and a prompt they confirmed in, taken as answered yes, are in it too.</summary>
    public IReadOnlyList<(int Map, PlacedThing Spot)> Crossed => crossed;

    /// <summary>The maps.</summary>
    public IWorldModel World { get; }

    /// <summary>The mission table's field objective rows, in table order.</summary>
    public IReadOnlyList<ObjectiveRow> Objectives { get; }

    /// <summary>The current map.</summary>
    public WorldMap Map { get; private set; } = null!;

    public float X { get; private set; }

    public float Y { get; private set; }

    public float Z { get; private set; }

    /// <summary>The way the player faces, as <see cref="FieldPose.Heading"/>.</summary>
    public double Heading { get; private set; }

    /// <summary>Whether the player roams freely; a test sets it false for a scene.</summary>
    public bool Roaming { get; set; } = true;

    /// <summary>The field reads the hook layer would hand the mod.</summary>
    public IFieldReads Reads { get; }

    /// <summary>A story flag, as the game's flag bank holds it.</summary>
    public bool? StoryFlag(int flag) => flags.Contains(flag);

    /// <summary>The closed door (<see cref="IsClosed"/>) in the player's reach that opens for good, or null: not one that
    /// leads away.</summary>
    public PlacedThing? ClosedDoorInReach =>
        Map.Things.FirstOrDefault(thing => thing.Leads is null && IsClosed(thing) && Ground(thing.X, thing.Z) <= DoorReach);

    /// <summary>Whether a door in the player's reach that leads away stands over (<paramref name="x"/>,
    /// <paramref name="z"/>), so that the player can't get there.</summary>
    public bool DoorLeadingAwayHolds(float x, float z) => Map.Things.Any(thing =>
        thing.Leads is not null && IsClosed(thing) && Ground(thing.X, thing.Z) <= DoorReach &&
        Math.Sqrt(((x - thing.X) * (x - thing.X)) + ((z - thing.Z) * (z - thing.Z))) < ClosedDoor);

    /// <summary>Whether <paramref name="thing"/> is a door on the player's floor that the player can't walk through. One that
    /// leads to another spot never lets them: confirming takes them there. Any other opens when they confirm on it, or
    /// stands open when its story effects came before the walk (<see cref="IFlagGraph.Used"/>).</summary>
    public bool IsClosed(PlacedThing thing)
    {
        ArgumentNullException.ThrowIfNull(thing);
        return thing.Kind == ThingKind.Door && thing.OnFloor(Y) && Shut(thing);
    }

    /// <summary>What the mod reads of door <paramref name="thing"/> (#2056, #2098): the motion it plays, 0 while it can
    /// still be opened and 1 once open, on any floor, and the game's lock state, 0 as the fake game locks no door. Whether
    /// the prompt is on it stays unread.</summary>
    public DoorState StateOf(PlacedThing thing)
    {
        ArgumentNullException.ThrowIfNull(thing);
        return new(Motion: Shut(thing) ? 0 : 1, Lock: 0, Prompt: null);
    }

    private bool Shut(PlacedThing door) => door.Leads is not null ||
        (!opened.Contains((Map.Id, door.Id)) && !graph.Used(Map.Id, door.Id, flags.Contains));

    /// <summary>Whether <paramref name="flag"/> is set.</summary>
    public bool Has(int flag) => flags.Contains(flag);

    /// <summary>The story flags set now: where the next leg of a stage's walk starts from (#2397).</summary>
    public IReadOnlyCollection<int> Flags => [.. flags];

    /// <summary>One frame of <paramref name="milliseconds"/> with <paramref name="keys"/> reaching the game: the movement
    /// keys walk the player along the camera's heading (W or Up ahead, A or Left to the left), stopped by any spot
    /// with no ground in step; a new press of confirm acts on the person or door in reach, or the action spot stood in. Walking into a trigger or onto a door
    /// sets off its story effects.</summary>
    public void Frame(IReadOnlyList<int> keys, int milliseconds)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var free = Roaming && changing <= 0;
        changing -= milliseconds;
        var confirm = keys.Contains(Confirm);
        if (confirm && !confirmHeld && free)
        {
            ConfirmOnDoor();
        }
        confirmHeld = confirm;
        if (free && changing <= 0 && Direction(keys) is { } bearing)
        {
            Walk(bearing, WalkSpeed * milliseconds / 1000f);
        }
    }

    /// <summary>The archive the mod reads its tables from: <c>MapData.bin</c> with each map's file numbers and name,
    /// and <c>Mission_Field_Data.bin</c> with the objectives' flags and labels, in the layouts
    /// <see cref="FieldTables"/> reads, and the maps' navmeshes (<see cref="WorldMap.Nav"/>). Nothing else: the mod's
    /// other archive reads find no file.</summary>
    public Stream OpenArchive() => archive?.Invoke() ?? TestCpk.Archive([
        Stored(FieldTables.MapDataPath, MapData()), Stored(FieldTables.ObjectivesPath, ObjectiveTable()),
        .. World.Maps.Where(map => map.Nav is not null).Select(map =>
            Stored($"{NavMeshSource.Folder}/{MapIconPoints.FieldName(map.FileA, map.FileB)}.NAV", map.Nav!))]);

    /// <summary>The message files the game would compile, for <see cref="MessageEvents.Compiled"/>: <c>MapName.msg</c>
    /// with each map's name under <c>MapName_&lt;id&gt;</c>, and one with each objective's text under
    /// <c>MissionText_FieldWalk_&lt;row&gt;</c>.</summary>
    public IReadOnlyList<MessageFileCompiled> MessageFiles()
    {
        var maps = new StringBuilder();
        foreach (var map in World.Maps)
        {
            maps.Append(CultureInfo.InvariantCulture, $"@{MapLabel(map.Id)}\n{{\n{map.Name}\n}}\n\n");
        }
        var objectives = new StringBuilder();
        for (var row = 0; row < Objectives.Count; row++)
        {
            objectives.Append(CultureInfo.InvariantCulture, $"@{ObjectiveLabel(row)}\n{{\n{Objectives[row].Text}\n}}\n\n");
        }
        return [new(MapNamePath, 1, maps.ToString()), new(ObjectivesMessagePath, 2, objectives.ToString())];
    }

    /// <summary>The label of map <paramref name="map"/>'s name.</summary>
    public static string MapLabel(int map) => string.Create(CultureInfo.InvariantCulture, $"MapName_{map}");

    private static string ObjectiveLabel(int row) => string.Create(CultureInfo.InvariantCulture, $"MissionText_FieldWalk_{row}");

    // An entry script that loads a map moves the player on (#2377); a chain of them stops after this many.
    private const int MaxEntryMoves = 4;

    private void Arrive(Arrival at, int moves = 0)
    {
        Map = World.Map(at.Map) ?? throw new InvalidOperationException($"no map {at.Map}");
        // The entry script may set the party down elsewhere (map 215's upper deck once 0x2e04 is on: EntryPlacement), a
        // walk's own start too. The facing it sets isn't read: the arrival's is kept [NEEDS VERIFICATION].
        at = graph.PlacedOnEntry(Map.Id, flags.Contains) is { } placed ? placed with { Heading = at.Heading } : at;
        // A spot from the game's data stands near its floor, not on it: the player lands on the ground below or above.
        (X, Y, Z, Heading) = (at.X, Map.GroundAt(at.X, at.Z, at.Y, ArrivalSnap) ?? at.Y, at.Z, at.Heading);
        inside.Clear();
        changing = Arrived == 0 ? 0 : MapChangeMilliseconds;
        Arrived++;
        // Read before the entry's effects apply: the block that loads may set the flag that shuts it, as map 568's
        // post_fadein_init sets 0x3130 and loads map 566's position 0 (story-events.json, build 548ddc95).
        var moved = graph.MovedOnEntry(Map.Id, flags.Contains);
        Apply(graph.Effects(Map.Id, EntryThing, TriggerKind.Entry, flags.Contains));
        if (moved is { } load && moves < MaxEntryMoves && World.Arrivals(load.Map) is var arrivals &&
            load.Position >= 0 && load.Position < arrivals.Count)
        {
            Arrive(arrivals[load.Position], moves + 1);
            return;
        }
        Entered();
    }

    // The bearing the held movement keys ask for, or null with none: the camera's heading turned by them.
    private double? Direction(IReadOnlyList<int> keys)
    {
        var ahead = (keys.Contains(W) || keys.Contains(Up) ? 1 : 0) - (keys.Contains(S) || keys.Contains(Down) ? 1 : 0);
        var left = (keys.Contains(A) || keys.Contains(Left) ? 1 : 0) - (keys.Contains(D) || keys.Contains(Right) ? 1 : 0);
        return ahead == 0 && left == 0 ? null : Map.CameraHeading + Math.Atan2(left, ahead);
    }

    // Walks distance along bearing in small steps, stopping at the first without ground in step.
    private void Walk(double bearing, float distance)
    {
        Heading = bearing;
        const float StepSize = 5;
        for (var walked = 0f; walked < distance; walked += StepSize)
        {
            var step = Math.Min(StepSize, distance - walked);
            var x = X + (float)(Math.Sin(bearing) * step);
            var z = Z + (float)(Math.Cos(bearing) * step);
            if (Map.GroundAt(x, z, Y, Climb) is not { } y || IntoDoor(x, z, step))
            {
                return;
            }
            var (before, after) = (Map.HoleAt(X, Z, Y, Climb), Map.HoleAt(x, z, Y, Climb));
            if (before is null && after is { } ahead)
            {
                enteredAtFrom = Ground(ahead.From.X, ahead.From.Z) <= Ground(ahead.To.X, ahead.To.Z);
            }
            (X, Y, Z) = (x, y, z);
            if (before is { } hole && after is null &&
                Ground(hole.From.X, hole.From.Z) > Ground(hole.To.X, hole.To.Z) == enteredAtFrom)
            {
                var (near, far) = enteredAtFrom ? (hole.From, hole.To) : (hole.To, hole.From);
                crossed.Add((Map.Id, new PlacedThing("hole", ThingKind.Hole, near.X, near.Y, near.Z,
                    Lands: new Arrival(Map.Id, far.X, far.Y, far.Z))));
            }
            if (AutoCrossingHere() is { } jump)
            {
                Cross(jump);
                return;
            }
            if (Entered() is { } door)
            {
                Arrive(door);
                return;
            }
        }
    }

    // A spot that jumps the player by itself once their position is in its box, on its floor (kind 6, #2387,
    // docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md): no confirm, no facing, no flag. It is tested
    // before the triggers of the same step, which the jump leaves behind; whether the game's volume test allows for the
    // player's body, as the triggers here do, is [NEEDS VERIFICATION]. A stair or warp that moves the player on entry
    // (#2438) waits for its volume's story flag, as its trigger does.
    private PlacedThing? AutoCrossingHere() => Map.Things.FirstOrDefault(thing =>
        thing is { Kind: ThingKind.Crossing, Auto: true, Lands: not null } && thing.Holds(X, Z) && thing.OnFloor(Y) &&
        thing.Active(flags.Contains));

    // Whether a step to (x, z) goes nearer a closed door than it lets the player. One who starts nearer, as at an arrival
    // beside it, may walk away from it but not round it.
    private bool IntoDoor(float x, float z, float step) => Map.Things.Any(thing => IsClosed(thing) &&
        MathF.Sqrt(((x - thing.X) * (x - thing.X)) + ((z - thing.Z) * (z - thing.Z))) is var next &&
        next < ClosedDoor && next < Ground(thing.X, thing.Z) + (step / 2));

    // Sets off each trigger the player has just walked into, once until they leave it; an exit the player steps on
    // leads on, its arrival returned. A prompt volume's story waits for a confirm (ConfirmOnDoor); one that leads to
    // another map still leads on when walked into, as before (#1871 review: the runner's cabin and deck), and then runs
    // its story as a confirm would: that the game takes the player through only on a confirm, after any choice its
    // script asks, is [NEEDS VERIFICATION] (docs/findings/field-prompt-volumes-are-kind-2-rows.md; #2347 row 67).
    private Arrival? Entered()
    {
        Arrival? leads = null;
        foreach (var thing in Map.Things.Where(thing => thing.Kind is ThingKind.Trigger or ThingKind.Exit))
        {
            var key = (Map.Id, thing.Id);
            var near = thing.Holds(X, Z, BodyRadius) && thing.OnFloor(Y);
            if (near && inside.Add(key) && thing.Active(flags.Contains))
            {
                if (!thing.Prompt)
                {
                    Apply(graph.Effects(Map.Id, thing.Id, TriggerKind.WalkIn, flags.Contains));
                }
                else if (leads is null && thing.Leads is not null)
                {
                    Apply([.. graph.Effects(Map.Id, thing.Id, TriggerKind.Interact, flags.Contains),
                        .. graph.Effects(Map.Id, thing.Id, TriggerKind.WalkIn, flags.Contains)]);
                }
                leads ??= thing.Leads;
            }
            else if (!near)
            {
                inside.Remove(key);
            }
        }
        return leads;
    }

    // Acts on the prompt stood in, else the nearest door or person in reach, an opened door last: their story effects, then
    // a door's way on.
    private void ConfirmOnDoor()
    {
        // A volume the player confirms in, such as the camp's bed (docs/findings/field-prompt-volumes-are-kind-2-rows.md).
        // That the game takes it before someone within reach is [NEEDS VERIFICATION].
        // A prompt's script runs on the confirm whatever kind its story trigger lists: story-triggers.json lists every
        // volume as a walk-in collision, row 3's prompt Col_e02_003_001 too (#1871).
        if (Map.Things.Where(thing => thing.Kind == ThingKind.Trigger && thing.Holds(X, Z) && thing.OnFloor(Y) && thing.Active(flags.Contains))
            .Select(thing => (Thing: thing, Changes: thing.Prompt
                ? graph.Effects(Map.Id, thing.Id, TriggerKind.Interact, flags.Contains)
                    .Concat(graph.Effects(Map.Id, thing.Id, TriggerKind.WalkIn, flags.Contains)).ToList()
                : [.. graph.Effects(Map.Id, thing.Id, TriggerKind.Interact, flags.Contains)]))
            .FirstOrDefault(prompt => prompt.Changes.Count > 0) is { Thing: { } prompted } prompt)
        {
            crossed.Add((Map.Id, prompted));
            Apply(prompt.Changes);
            return;
        }
        // A door with no way on still runs its script (#1871: f_0153_004's door_0001 sets dungeon row 13's 0x3c19, per
        // data/objectives/story-triggers.json).
        if (Map.Things.Where(thing => (thing.Kind is ThingKind.Person or ThingKind.Door) && thing.OnFloor(Y))
                .Select(thing => (Thing: thing, Distance: Ground(thing.X, thing.Z)))
                .Where(near => near.Distance <= (near.Thing.Kind == ThingKind.Person ? TalkReach : DoorReach))
                .OrderBy(near => near.Thing.Kind == ThingKind.Door && !IsClosed(near.Thing)).ThenBy(near => near.Distance)
                .Select(near => near.Thing)
                .FirstOrDefault() is { } near)
        {
            var first = IsClosed(near);
            opened.Add((Map.Id, near.Id));
            Apply(graph.Effects(Map.Id, near.Id, TriggerKind.Interact, flags.Contains));
            if (near.Leads is { } leads)
            {
                Arrive(leads);
            }
            else if (first && near.Lands is not null)
            {
                Cross(near);
            }
            return;
        }
        // A gimmick with a story to run, or a stealth section's enemy to stun, after any door or person (#2397). It takes a
        // person's reach: it may stand on a wall or over water, off the ground the player walks; how near the game wants
        // the player is [NEEDS VERIFICATION].
        if (Map.Things.Where(thing => thing.Kind is ThingKind.Gimmick or ThingKind.Enemy && thing.OnFloor(Y) && Ground(thing.X, thing.Z) <= TalkReach)
            .OrderBy(thing => Ground(thing.X, thing.Z))
            .Select(thing => (Thing: thing, Changes: graph.Effects(Map.Id, thing.Id, TriggerKind.Interact, flags.Contains)))
            // One whose story has run already changes nothing, and leaves the confirm to a crossing or a menu.
            .FirstOrDefault(used => used.Changes.Any(change => change.Set != flags.Contains(change.Flag))) is { Thing: not null } gimmick)
        {
            Apply(gimmick.Changes);
            return;
        }
        if (CrossingInReach() is { } spot)
        {
            Cross(spot);
        }
        else if (Map.Things.FirstOrDefault(thing => thing is { Kind: ThingKind.Menu, Leads: not null }) is { } menu)
        {
            crossed.Add((Map.Id, menu));
            Arrive(menu.Leads!);
        }
    }

    // The action spot a confirm uses, after everyone and every door, as in the game: the player stands in its box, faces
    // within 90° of its landing, and its flag is set (docs/findings/field-action-spots-join-areas-static.md).
    private PlacedThing? CrossingInReach() => Map.Things.FirstOrDefault(thing =>
        thing is { Kind: ThingKind.Crossing, Auto: false, Lands: { } lands } && thing.Holds(X, Z) && thing.OnFloor(Y) &&
        thing.Active(flags.Contains) && Math.Cos(Math.Atan2(lands.X - thing.X, lands.Z - thing.Z) - Heading) >= 0);

    // Over the break to the spot's landing, out of free roam for a while; what the player lands in is set off.
    private void Cross(PlacedThing spot)
    {
        var lands = spot.Lands!;
        crossed.Add((Map.Id, spot));
        (X, Y, Z) = (lands.X, Map.GroundAt(lands.X, lands.Z, lands.Y, ArrivalSnap) ?? lands.Y, lands.Z);
        changing = CrossingMilliseconds;
        if (Entered() is { } door)
        {
            Arrive(door);
        }
    }

    private void Apply(IReadOnlyList<FlagChange> changes)
    {
        foreach (var change in changes)
        {
            _ = change.Set ? flags.Add(change.Flag) : flags.Remove(change.Flag);
        }
    }

    private float Ground(float x, float z) => MathF.Sqrt(((x - X) * (x - X)) + ((z - Z) * (z - Z)));

    // MapData.bin (docs/findings/field-navmesh-file-from-map-data.md, as NavMapFiles and FieldTables read it): "MAPD",
    // the row count at +0x8, then 0x2c-byte rows from 0x10, row n for map id n: the file numbers' u16s at +0x8 and
    // +0xa (0xffff for none) and the name label's MD5 at +0x1c.
    private byte[] MapData()
    {
        var count = World.Maps.Max(map => map.Id) + 1;
        var bytes = new byte[NavMapFiles.HeaderSize + (count * NavMapFiles.RowSize)];
        "MAPD"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), count);
        for (var id = 0; id < count; id++)
        {
            var row = bytes.AsSpan(NavMapFiles.HeaderSize + (id * NavMapFiles.RowSize), NavMapFiles.RowSize);
            var map = World.Map(id);
            BinaryPrimitives.WriteUInt16LittleEndian(row[0x8..], (ushort)(map?.FileA ?? 0xffff));
            BinaryPrimitives.WriteUInt16LittleEndian(row[0xa..], (ushort)(map?.FileB ?? 0xffff));
            Convert.FromHexString(MessageLibrary.LabelHash(map is null ? "" : MapLabel(id))).CopyTo(row[0x1c..]);
        }
        return bytes;
    }

    // Mission_Field_Data.bin (docs/findings/field-map-and-objective-tables-static.md, as FieldTables reads it):
    // "MSN_F", the row count at +0x8, then 0x24-byte rows from 0x10: the text label's MD5 at +0x0, the flag's u16 at
    // +0x20.
    private byte[] ObjectiveTable()
    {
        var bytes = new byte[0x10 + (Objectives.Count * FieldTables.ObjectiveRowSize)];
        "MSN_F"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), Objectives.Count);
        for (var i = 0; i < Objectives.Count; i++)
        {
            var row = bytes.AsSpan(0x10 + (i * FieldTables.ObjectiveRowSize), FieldTables.ObjectiveRowSize);
            Convert.FromHexString(MessageLibrary.LabelHash(ObjectiveLabel(i))).CopyTo(row);
            BinaryPrimitives.WriteUInt16LittleEndian(row[0x20..], (ushort)Objectives[i].Flag);
        }
        return bytes;
    }

    private static (string, string, byte[]) Stored(string path, byte[] data)
    {
        var slash = path.LastIndexOf('/');
        return (path[..slash], path[(slash + 1)..], data);
    }

    // The field reads over the fake game: the player's pose, the map, and the doors (exits among them) and objects to
    // examine on the current map, as the hook layer's reads give them.
    private sealed class GameField(FakeFieldGame game) : IFieldReads
    {
        public bool InFreeRoam() => game.Roaming && game.changing <= 0;

        public int? MapId() => game.Map.Id;

        public FieldPose? ReadPose() =>
            new(game.X, game.Y, game.Z, game.Heading, CameraHeading: game.Map.CameraHeading, CameraPitch: 0);

        public FieldView? Read() => new(
            game.X, game.Y, game.Z, game.Heading,
            [.. game.Map.Things.Where(thing => thing.Kind is ThingKind.Door or ThingKind.Exit).Select(Unit)],
            MapId: game.Map.Id, CameraHeading: game.Map.CameraHeading, CameraPitch: 0);

        public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) =>
            lists.HasFlag(OptInLists.Objects)
                ? [.. game.Map.Things.Where(thing => thing.Kind == ThingKind.Examine).Select(Unit)]
                : [];

        // A door is named by the label of the map it leads to; the names table names the rest.
        private FieldUnit Unit(PlacedThing thing) => new(
            thing.Kind == ThingKind.Examine ? FieldKind.Examinable : FieldKind.Door, thing.X, thing.Y, thing.Z,
            Id: thing.Id,
            NameKey: thing is { Kind: ThingKind.Door, Leads: { } leads } ? MessageLibrary.LabelHash(MapLabel(leads.Map)) : null,
            Door: thing.Kind == ThingKind.Door ? game.StateOf(thing) : null);
    }
}
