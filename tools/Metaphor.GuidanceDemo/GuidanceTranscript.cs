using System.Text;
using System.Text.Json;

namespace Metaphor.GuidanceDemo;

/// <summary>A scripted walk through <see cref="GuidanceApi"/> (#2408): the level loaded, the route from the start to the
/// walk's target planned, guidance started, then one tick per pose, each answer on its own line: the same calls made on
/// another build of the API (the WebAssembly one) give a transcript to compare with this one.</summary>
public static class GuidanceTranscript
{
    /// <summary>The transcript of <paramref name="walkJson"/> (<c>{"target":"id","poses":[[ms,x,y,z,heading],...]}</c>)
    /// on the level in <paramref name="levelJson"/>.</summary>
    public static string Run(string levelJson, string walkJson)
    {
        ArgumentNullException.ThrowIfNull(walkJson);
        using var walk = JsonDocument.Parse(walkJson);
        var target = walk.RootElement.GetProperty("target").GetString() ?? "";
        var poses = walk.RootElement.GetProperty("poses").EnumerateArray()
            .Select(p => p.EnumerateArray().Select(v => v.GetDouble()).ToArray())
            .ToList();
        var api = new GuidanceApi();
        var transcript = new StringBuilder();
        void Line(string json) => transcript.Append(json).Append('\n');
        Line(api.Load(levelJson));
        if (poses.Count == 0)
        {
            return transcript.ToString();
        }
        Line(api.Plan(poses[0][1], poses[0][2], poses[0][3], target));
        Line(api.Guide(target, poses[0][0]));
        foreach (var pose in poses)
        {
            Line(api.Tick(pose[0], pose[1], pose[2], pose[3], pose[4]));
        }
        return transcript.ToString();
    }
}
