using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Pairs = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<string, string>>;

namespace Metaphor.Features.Field;

/// <summary>Dev mode only (#652): where the maintainer goes while fitting objective markers, to map other areas,
/// secrets and items later. Writes one JSON line to <see cref="FileName"/> on each spot the player reaches in free roam
/// more than <see cref="Steps"/> from the last one or on a new map, and on each interaction the mod sees (a reach
/// callout, the item-get window, F9, a scene start). A scene starting, which a walked-on trigger does before F9 can be
/// pressed, also logs a <c>waypoint-candidate</c> line as F9's from the last free-roam spot before it. The signal is the
/// scene's <c>message/event/&lt;scene&gt;.msg</c> compiling (<see cref="EventStartHold.SceneOf"/>,
/// docs/findings/event-start-and-voice-end-signals.md); it isn't specific, and scenes with no <c>.msg</c> give none.
/// <see cref="Poll"/> runs on each keys read (<c>EveryKeysRead</c>), samples every <see cref="SampleMilliseconds"/> and
/// allocates only on a write; lines are buffered and flushed every <see cref="FlushMilliseconds"/>, an interaction's at
/// once. Events from other threads wait for the next keys read, so every game read is on its thread. Speaks nothing.
/// Playthrough events (#1586) are lines of their own: a map change names the map left and the last spot on it
/// (<c>from</c>, <c>exit</c>), a change in the objective's row, flag or dungeon flags is a <c>flags</c> line with the
/// old values, and each <see cref="PlaythroughEvent"/> another feature raises is a line with its <c>data</c>.
/// </summary>
public sealed class FieldTrail : IMessageFileObserver, IItemGetWindowObserver
{
    /// <summary>The trail's file, beside the message log.</summary>
    public const string FileName = "trail.txt";

    /// <summary>The least time between two reads of the player's spot.</summary>
    public const long SampleMilliseconds = 100;

    /// <summary>How long written spots wait in the buffer at most.</summary>
    public const long FlushMilliseconds = 5000;

    // Events waiting for an input read; past this many the newest are dropped, so no read for a while can't grow it.
    private const int PendingLimit = 64;

    // The screen event's name for the title menu's class (SessionProbes' "screen" lines).
    private const string TitleScreen = "TitleChoice";

    private readonly IFieldReads field;
    private readonly ObjectiveGuide objective;
    private readonly TextWriter writer;
    private readonly Action<string> note;
    private readonly Func<long> milliseconds;
    private readonly Func<double> step;
    private readonly Lock gate = new();
    // Marks wait in pending under their own lock, so a game thread never waits on a write; a read swaps them out.
    private readonly Lock queue = new();
    private List<(string Why, string? What, long At, Pairs? Data)> pending = new(PendingLimit);
    private List<(string Why, string? What, long At, Pairs? Data)> draining = new(PendingLimit);

    private bool polled;
    private long polledAt;
    private bool sampled;
    private long sampledAt;
    private int? sampledMap;
    private FieldPose sampledPose;
    private bool written;
    private int? writtenMap;
    private FieldPose writtenPose;
    // The distance read at the last written spot, so a sample reads no setting.
    private double writtenStep;
    private bool dirty;
    private long flushedAt;
    // The objective's terms at the last free-roam sample, so a change writes a flags line.
    private ObjectiveSpot? lastSpot;

    /// <summary>A trail that reads <paramref name="field"/>, names the objective's terms with
    /// <paramref name="objective"/>, writes to <paramref name="writer"/>, sends each candidate and F9 line to
    /// <paramref name="note"/>, keeps time by <paramref name="milliseconds"/> and writes a spot past
    /// <paramref name="step"/> game units from the last.</summary>
    public FieldTrail(
        IFieldReads field, ObjectiveGuide objective, TextWriter writer, Action<string> note, Func<long> milliseconds,
        Func<double> step)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(objective);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(step);
        this.field = field;
        this.objective = objective;
        this.writer = writer;
        this.note = note;
        this.milliseconds = milliseconds;
        this.step = step;
        pending.Add(("start", null, milliseconds(), null));
    }

    /// <summary>The distance between two written spots, in steps (<see cref="Nearby.UnitsPerStep"/>): the settings
    /// file's <c>limits.field.trailSteps</c>, 1 to 50, 3 by default. Not a menu slider: only dev mode reads it.
    /// </summary>
    public static SliderLimit Steps { get; } = new("field", "trailSteps", 3, 1, 50, 1);

    /// <summary>Opens <see cref="FileName"/> in <paramref name="folder"/> to add to, so each run's lines follow the last;
    /// <see cref="TextWriter.Null"/> when it can't be opened, said to <paramref name="problem"/>.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode log must never stop the mod.")]
    [SuppressMessage("Reliability", "CA2000", Justification = "Lives as long as the game process.")]
    public static TextWriter Open(string folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        try
        {
            var stream = new FileStream(
                Path.Combine(folder, FileName), FileMode.Append, FileAccess.Write, FileShare.Read);
            return new StreamWriter(stream, new UTF8Encoding(false));
        }
        catch (Exception)
        {
            problem("trail: " + FileName + " can't be opened");
            return TextWriter.Null;
        }
    }

    /// <summary>A message file compiled: an event scene's logs a candidate and marks the trail on the next read.
    /// </summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (EventStartHold.SceneOf(file.Path) is { } scene)
        {
            Mark("scene", scene);
        }
    }

    /// <summary>The item-get window opened: a chest's, a scripted event's or a won battle's items.</summary>
    public void ItemWindowOpened() => Mark("item");

    /// <summary>F9's line (#1097): sent on at once, and the trail marked.</summary>
    public void Waypoint(string line)
    {
        note(line);
        Mark("f9");
    }

    /// <summary>A playthrough event another feature raised (#1586): a line of its own on the next read.</summary>
    public void Heard(PlaythroughEvent happened)
    {
        ArgumentNullException.ThrowIfNull(happened);
        Mark(happened.Why, happened.What, happened.Data);
    }

    /// <summary>Marks the trail at the last spot with <paramref name="why"/>, <paramref name="what"/> and
    /// <paramref name="data"/> on the next read.</summary>
    public void Mark(string why, string? what = null, Pairs? data = null)
    {
        lock (queue)
        {
            if (pending.Count < PendingLimit)
            {
                pending.Add((why, what, milliseconds(), data));
            }
        }
    }

    /// <summary>Writes the waiting marks, then, when a read is due, the player's spot if it is far enough from the last
    /// or on a new map, and flushes what has waited long enough. Anything that throws writes nothing more.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode log must never reach the game.")]
    public void Poll()
    {
        lock (gate)
        {
            try
            {
                var now = milliseconds();
                lock (queue)
                {
                    (pending, draining) = (draining, pending);
                }
                if (draining.Count > 0)
                {
                    Drain(now);
                }
                if (!polled || now - polledAt >= SampleMilliseconds)
                {
                    polled = true;
                    polledAt = now;
                    Sample(now);
                }
                if (dirty && now - flushedAt >= FlushMilliseconds)
                {
                    Flush(now);
                }
            }
            catch (Exception)
            {
                draining.Clear();
            }
        }
    }

    private void Drain(long now)
    {
        foreach (var (why, what, at, data) in draining)
        {
            if (why == "screen" && what?.StartsWith(TitleScreen, StringComparison.Ordinal) == true)
            {
                // The title menu has no map: forget the last one, so its lines and the next game's carry none (#1870).
                (sampled, sampledMap, lastSpot, written, writtenMap) = (false, null, null, false, null);
            }
            if (why == "scene")
            {
                var age = sampled ? (at - sampledAt).ToString(CultureInfo.InvariantCulture) : "?";
                note(objective.Record(
                    sampled ? sampledMap : null, sampled ? sampledPose : null,
                    $"waypoint-candidate why=scene scene={what} age={age}").Line);
            }
            Write(why, what, now, at, data);
        }
        draining.Clear();
        Flush(now);
    }

    private void Sample(long now)
    {
        if (!field.InFreeRoam() || field.ReadPose() is not { } pose || !float.IsFinite(pose.X) ||
            !float.IsFinite(pose.Y) || !float.IsFinite(pose.Z))
        {
            return;
        }
        var map = field.MapId();
        // The last spot on the map being left: the sample before this one, or the last written spot.
        var exit = sampled && sampledMap == writtenMap ? sampledPose : writtenPose;
        sampled = true;
        sampledAt = now;
        sampledMap = map;
        sampledPose = pose;
        var spot = objective.Spot(map);
        var before = lastSpot;
        lastSpot = spot;
        if (!written || map != writtenMap)
        {
            Pairs? left = written
                ? [new("from", writtenMap?.ToString(CultureInfo.InvariantCulture) ?? ""), new("exit", Spot(exit))]
                : null;
            Write(written ? "map" : "move", null, now, null, left, spot);
        }
        else
        {
            var (dx, dy, dz) = (pose.X - writtenPose.X, pose.Y - writtenPose.Y, pose.Z - writtenPose.Z);
            var far = writtenStep;
            if (((double)dx * dx) + ((double)dy * dy) + ((double)dz * dz) > far * far)
            {
                Write("move", null, now, null, null, spot);
            }
        }
        // After the map line, so a flag set at a door doesn't come before the crossing. The field changes with the map,
        // which the map line says, and a count of unread flags is no flag: only the flags make a flags line.
        if (before is not null && (before.Row, before.Flag, Read(before.DungeonFlags)) !=
            (spot.Row, spot.Flag, Read(spot.DungeonFlags)))
        {
            Write("flags", null, now, now, [
                new("fromRow", before.Row?.ToString(CultureInfo.InvariantCulture) ?? ""),
                new("fromFlag", before.Flag),
                new("fromDungeonFlags", before.DungeonFlags)], spot);
        }
    }

    // DungeonMissionFlags.Top's flags without its " unread=n" count.
    private static string Read(string flags)
    {
        var unread = flags.IndexOf(" unread=", StringComparison.Ordinal);
        return unread < 0 ? flags : flags[..unread];
    }

    private void Write(
        string why, string? what, long now, long? markedAt = null, Pairs? data = null, ObjectiveSpot? known = null)
    {
        var map = sampled ? sampledMap : null;
        var spot = known ?? objective.Spot(map);
        var line = new StringBuilder(256)
            .Append(CultureInfo.InvariantCulture, $"{{\"ms\":{now},\"why\":{Text(why)}");
        if (what is not null)
        {
            line.Append(",\"what\":").Append(Text(what));
        }
        if (markedAt is { } at)
        {
            line.Append(",\"age\":").Append(sampled ? (at - sampledAt).ToString(CultureInfo.InvariantCulture) : "null");
        }
        if (data is { Count: > 0 })
        {
            line.Append(",\"data\":{");
            for (var i = 0; i < data.Count; i++)
            {
                line.Append(i == 0 ? "" : ",").Append(Text(data[i].Key)).Append(':').Append(Text(data[i].Value));
            }
            line.Append('}');
        }
        line.Append(",\"map\":").Append(map?.ToString(CultureInfo.InvariantCulture) ?? "null")
            .Append(",\"field\":").Append(Text(spot.Field))
            .Append(",\"row\":").Append(spot.Row?.ToString(CultureInfo.InvariantCulture) ?? "null")
            .Append(",\"flag\":").Append(Text(spot.Flag == "?" ? null : spot.Flag))
            .Append(",\"dungeonFlags\":").Append(Text(spot.DungeonFlags))
            .Append(",\"x\":").Append(Coordinate(sampled ? sampledPose.X : null))
            .Append(",\"y\":").Append(Coordinate(sampled ? sampledPose.Y : null))
            .Append(",\"z\":").Append(Coordinate(sampled ? sampledPose.Z : null))
            .Append('}');
        writer.WriteLine(line.ToString());
        dirty = true;
        if (markedAt is null && sampled)
        {
            written = true;
            writtenMap = map;
            writtenPose = sampledPose;
            writtenStep = step();
        }
    }

    private void Flush(long now)
    {
        writer.Flush();
        dirty = false;
        flushedAt = now;
    }

    private static string Text(string? text) =>
        text is null ? "null" : "\"" + JsonEncodedText.Encode(text) + "\"";

    private static string Spot(FieldPose pose) => string.Create(
        CultureInfo.InvariantCulture, $"{Coordinate(pose.X)},{Coordinate(pose.Y)},{Coordinate(pose.Z)}");

    private static string Coordinate(float? value) =>
        value?.ToString("0.#", CultureInfo.InvariantCulture) ?? "null";
}
