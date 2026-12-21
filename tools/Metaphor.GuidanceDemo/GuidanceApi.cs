using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Announcements;
using Metaphor.Features.Field;

namespace Metaphor.GuidanceDemo;

/// <summary>The guidance demo's API (#2408) as the browser calls it: numbers and strings in, JSON text out, so the
/// WebAssembly exports only forward here and the .NET tests call the same code. Written with
/// <see cref="Utf8JsonWriter"/>, not reflection, so a trimmed bundle keeps it whole. Positions are in game units,
/// <c>X</c> and <c>Z</c> across the ground and <c>Y</c> up; a heading is in radians, 0 facing +Z and growing toward +X.
/// Every call returns <c>{"error": "..."}</c> instead of throwing, a number that isn't finite included.</summary>
public sealed class GuidanceApi
{
    private GuidanceSession? session;

    /// <summary>Loads the level in <paramref name="levelJson"/> (as <see cref="DemoLevel.Parse"/>), in place of any
    /// before. Gives the map, the start and the things:
    /// <c>{"map":1,"start":{"at":[x,y,z],"heading":h},"things":[{"id":"","kind":"Door","name":"","at":[x,y,z]}]}</c>.
    /// </summary>
    public string Load(string levelJson)
    {
        try
        {
            session = new GuidanceSession(DemoLevel.Parse(levelJson));
        }
        catch (Exception e) when (e is FormatException or JsonException or InvalidOperationException)
        {
            session = null;
            return Error(e.Message);
        }
        var level = session.Level;
        return Json(w =>
        {
            w.WriteNumber("map", level.Map);
            w.WriteStartObject("start");
            Point(w, "at", new(level.Start.X, level.Start.Y, level.Start.Z));
            w.WriteNumber("heading", level.Start.Heading);
            w.WriteEndObject();
            w.WriteStartArray("things");
            foreach (var thing in level.Things)
            {
                w.WriteStartObject();
                w.WriteString("id", thing.Id);
                w.WriteString("kind", thing.Unit.Kind.ToString());
                w.WriteString("name", thing.Unit.Name);
                Point(w, "at", new(thing.Unit.X, thing.Unit.Y, thing.Unit.Z));
                w.WriteEndObject();
            }
            w.WriteEndArray();
        });
    }

    /// <summary>The route from (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) to the thing
    /// <paramref name="id"/>: <c>{"outcome":"Found","corners":[[x,y,z],...],"crossings":[{"corner":0,"reach":r,
    /// "kind":"Ladder"}],"edge":[x,y,z]|null}</c>, each crossing's landing the corner after it.</summary>
    public string Plan(double x, double y, double z, string id)
    {
        if (session is null)
        {
            return Error("no level loaded");
        }
        if (!Finite(x, y, z))
        {
            return Error(NotFinite);
        }
        if (session.Plan(new((float)x, (float)y, (float)z), id) is not { } plan)
        {
            return Error($"no thing {id}");
        }
        return Json(w =>
        {
            w.WriteString("outcome", plan.Outcome.ToString());
            w.WriteStartArray("corners");
            foreach (var corner in plan.Corners)
            {
                Point(w, null, corner);
            }
            w.WriteEndArray();
            w.WriteStartArray("crossings");
            foreach (var crossing in plan.Crossings)
            {
                w.WriteStartObject();
                w.WriteNumber("corner", crossing.Corner);
                w.WriteNumber("reach", crossing.Reach);
                w.WriteString("kind", crossing.Kind.ToString());
                w.WriteEndObject();
            }
            w.WriteEndArray();
            if (plan.Edge is { } edge)
            {
                Point(w, "edge", edge);
            }
            else
            {
                w.WriteNull("edge");
            }
        });
    }

    /// <summary>Starts guiding to the thing <paramref name="id"/> at <paramref name="milliseconds"/> (the page's clock):
    /// <c>{"lines":[{"text":"Guiding to ...","interrupt":true}]}</c>.</summary>
    public string Guide(string id, double milliseconds)
    {
        if (session is null)
        {
            return Error("no level loaded");
        }
        if (!Finite(milliseconds))
        {
            return Error(NotFinite);
        }
        return session.Guide(id, (long)milliseconds, out var lines)
            ? Json(w => Lines(w, lines))
            : Error($"no thing {id}");
    }

    /// <summary>One tick at <paramref name="milliseconds"/>, the visitor at (<paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/>) facing <paramref name="heading"/>: <c>{"active":true,"pulse":{"hertz":h,"pan":p,
    /// "volume":v,"muffled":false,"hrtf":false,"bearing":b,"elevation":e}|null,"silenced":false,"bearing":b|null,
    /// "distance":d|null,"intervalMs":i|null,"lines":[...]}</c>. A pulse sounds until the next tick that says
    /// silenced.</summary>
    public string Tick(double milliseconds, double x, double y, double z, double heading)
    {
        if (session is null)
        {
            return Error("no level loaded");
        }
        if (!Finite(milliseconds, x, y, z, heading))
        {
            return Error(NotFinite);
        }
        var frame = session.Tick((long)milliseconds, new FieldPose((float)x, (float)y, (float)z, heading));
        return Json(w =>
        {
            w.WriteBoolean("active", frame.Active);
            if (frame.Pulse is { } tone)
            {
                w.WriteStartObject("pulse");
                w.WriteNumber("hertz", tone.Hertz);
                w.WriteNumber("pan", tone.Pan);
                w.WriteNumber("volume", tone.Volume);
                w.WriteBoolean("muffled", tone.Muffled);
                w.WriteBoolean("hrtf", tone.Hrtf);
                w.WriteNumber("bearing", tone.Bearing);
                w.WriteNumber("elevation", tone.Elevation);
                w.WriteEndObject();
            }
            else
            {
                w.WriteNull("pulse");
            }
            w.WriteBoolean("silenced", frame.Silenced);
            Number(w, "bearing", frame.Bearing);
            Number(w, "distance", frame.Distance);
            Number(w, "intervalMs", frame.IntervalMilliseconds);
            Lines(w, frame.Lines);
        });
    }

    /// <summary>Stops guiding at <paramref name="milliseconds"/>: <c>{"lines":[...]}</c>.</summary>
    public string Stop(double milliseconds) =>
        session is null ? Error("no level loaded")
        : !Finite(milliseconds) ? Error(NotFinite)
        : Json(w => Lines(w, session.Stop((long)milliseconds)));

    private const string NotFinite = "every number must be finite";

    // Single precision too: a position is a float in the game's units.
    private static bool Finite(params ReadOnlySpan<double> values)
    {
        foreach (var value in values)
        {
            if (!float.IsFinite((float)value))
            {
                return false;
            }
        }
        return true;
    }

    private static void Lines(Utf8JsonWriter w, IReadOnlyList<Announcement> lines)
    {
        w.WriteStartArray("lines");
        foreach (var line in lines)
        {
            w.WriteStartObject();
            w.WriteString("text", line.Text);
            w.WriteBoolean("interrupt", line.Interrupt);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    private static void Number(Utf8JsonWriter w, string name, double? value)
    {
        if (value is { } v)
        {
            w.WriteNumber(name, v);
        }
        else
        {
            w.WriteNull(name);
        }
    }

    private static void Point(Utf8JsonWriter w, string? name, Vector3 at)
    {
        if (name is null)
        {
            w.WriteStartArray();
        }
        else
        {
            w.WriteStartArray(name);
        }
        w.WriteNumberValue(at.X);
        w.WriteNumberValue(at.Y);
        w.WriteNumberValue(at.Z);
        w.WriteEndArray();
    }

    private static string Error(string message) => Json(w => w.WriteString("error", message));

    private static string Json(Action<Utf8JsonWriter> body)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            body(w);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
