using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>Every direction word the mod says relative to the player's facing (#2450): the four-way and stick scans,
/// the nearby list's rows, the area overview, the map cursor, the callouts and the guidance lines. With
/// <see cref="FieldFeature.ClockHours"/> on, a clock hour, 12 ahead, 3 right, 6 behind and 9 left, the maintainer's
/// decision of 2026-12-21 on #2450; off, the words "ahead", "ahead-left" and so on. Compass points
/// (<see cref="Nearby.Compass"/>, <see cref="FieldFeature.Compass"/>) are a separate setting. Bearings are in radians,
/// left positive, as <see cref="CameraFrame"/> gives them.</summary>
public static class Directions
{
    /// <summary>The clock hour, 1 to 12, of <paramref name="bearing"/>: each hour covers 30 degrees around it, and a
    /// bearing on the line between two hours goes to the later one clockwise.</summary>
    public static int Hour(double bearing)
    {
        var hours = -CameraFrame.Normalised(bearing) / (Math.PI / 6);
        var hour = (int)Math.Floor(hours + 0.5) % 12;
        return hour <= 0 ? hour + 12 : hour;
    }

    /// <summary>"2 o'clock", or with the words "ahead-left": one of eight, each 45 degrees around its own.</summary>
    public static string Word(double bearing, bool clock) => clock
        ? string.Create(CultureInfo.InvariantCulture, $"{Hour(bearing)} o'clock")
        : EightWords(bearing);

    /// <summary>A distance and direction, as a list row says them: "2 o'clock, 5 steps", or "5 steps ahead-left".
    /// </summary>
    public static string Steps(int steps, double bearing, bool clock)
    {
        var count = string.Create(CultureInfo.InvariantCulture, $"{steps} {(steps == 1 ? "step" : "steps")}");
        return clock ? Word(bearing, clock) + ", " + count : count + " " + EightWords(bearing);
    }

    /// <summary>Where a callout's place lies off the way walked: "at 2 o'clock", or "ahead", "on the left" or "on the
    /// right"; null past <paramref name="sideDegrees"/> off it, behind. With the words, within
    /// <paramref name="straightDegrees"/> is ahead.</summary>
    public static string? Side(double bearing, bool clock, double straightDegrees, double sideDegrees)
    {
        var degrees = Math.Abs(CameraFrame.Normalised(bearing)) * 180 / Math.PI;
        return degrees > sideDegrees ? null
            : clock ? "at " + Word(bearing, clock)
            : degrees <= straightDegrees ? "ahead"
            : bearing > 0 ? "on the left" : "on the right";
    }

    /// <summary>Straight ahead, as a callout says it: "at 12 o'clock" or "ahead".</summary>
    public static string Ahead(bool clock) => clock ? "at 12 o'clock" : "ahead";

    private static string EightWords(double bearing)
    {
        var sector = (int)Math.Round(CameraFrame.Normalised(bearing) / (Math.PI / 4));
        return sector switch
        {
            0 => "ahead",
            1 => "ahead-left",
            2 => "left",
            3 => "behind-left",
            -1 => "ahead-right",
            -2 => "right",
            -3 => "behind-right",
            _ => "behind",
        };
    }
}
