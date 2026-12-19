using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>"Where am I" (#181, #658, #828, #724): the place's name, then the current mission when there is one, and the
/// camera tilt's line apart while <see cref="FieldFeature.CameraTilt"/> is on. The date follows as its own line while
/// <see cref="FieldFeature.HudDate"/> is on (#192): the mission and the weekday ran together by ear on 2026-12-04, so
/// the line ends with a full stop whenever another follows it. With a log it writes the press's record: the main-mission flags when
/// <c>storyFlag</c> is given, and the objective's marker walk. <see cref="FieldControls"/> takes the reads and speaks
/// the lines.</summary>
internal sealed class WhereAmIControl(
    IFieldReads field, FieldPlace place, Func<FieldFeature, bool> isOn, Action<string>? log, MissionLine? mission,
    Func<int, bool?>? storyFlag, TiltWarning? tilt, ObjectiveGuide? objective, HudDate? date = null)
{
    /// <summary>The line to say, then in <paramref name="dateLine"/> the date's and in <paramref name="tiltLine"/> the
    /// tilt's, each said after it as its own line, or null.</summary>
    public string Line(out string? dateLine, out string? tiltLine)
    {
        var map = field.MapId();
        var name = place.Name(map);
        var current = mission?.Current;
        if (log is not null)
        {
            // #658: the flags the game's main-mission read scans, to pair with the box on screen next session.
            var flags = storyFlag is null
                ? ""
                : " mainFlags=" + MainMissionFlags.Describe(MainMissionFlags.Highest(storyFlag, 4));
            log(string.Create(CultureInfo.InvariantCulture,
                $"place map={NearbyListControl.Number(map)} known={name is not null} mission={current is not null}{flags}"));
            // #652: the marker walk's record, so "where am I" on a marker fits the map-to-world conversion.
            if (objective is not null)
            {
                log(objective.Describe("place", map, field.ReadPose()));
            }
        }
        var said = name ?? "Place not known yet";
        var line = current is null ? said : $"{said}. {MissionLine.Spoken(current)}";
        dateLine = date is not null && isOn(FieldFeature.HudDate) ? date.Line() : null;
        tiltLine = tilt is not null && isOn(FieldFeature.CameraTilt) ? tilt.Line() : null;
        // #192 (2026-12-04): a full stop before the line that follows, so the reader pauses.
        return dateLine is null && tiltLine is null ? line : Sentence(line);
    }

    private static string Sentence(string text) => text.Length > 0 && text[^1] is '.' or '?' or '!' ? text : text + ".";
}
