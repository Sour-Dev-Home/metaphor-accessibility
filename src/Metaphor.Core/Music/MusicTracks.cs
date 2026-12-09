using System.Text.Json;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Music;

/// <summary>A key a BGM cue moves into at <paramref name="AtS"/> seconds of its own time: its <paramref name="Tonic"/>
/// as a pitch class (0 is C, 11 is B), and whether it is <paramref name="Minor"/>.</summary>
public readonly record struct MusicKey(double AtS, int Tonic, bool Minor);

/// <summary>One BGM cue's beat grid (#1615): <paramref name="Bpm"/> beats a minute, <paramref name="BeatsPerBar"/>,
/// the first beat at <paramref name="BeatStartS"/> seconds, and, when it loops, the jump from
/// <paramref name="LoopEndS"/> back to <paramref name="LoopStartS"/>. <paramref name="Sync"/> is false for a cue whose
/// loop isn't a whole number of bars, whose grid the mod doesn't trust. <paramref name="Keys"/> are its keys in order,
/// none when unknown.</summary>
public sealed record MusicTrack(
    int Cue, double Bpm, int BeatsPerBar, double BeatStartS, double? LoopStartS, double? LoopEndS, bool Sync,
    IReadOnlyList<MusicKey> Keys);

/// <summary>The playing BGM as the hook layer reads it (#1615), for the features that follow the music; null when
/// unread.</summary>
public sealed record BgmNow(Func<BgmState?> Read);

/// <summary>The BGM cues' beat grids, from <c>data/music/bgm-tempo.json</c>: the 19 <c>bgm.acb</c> cues with a
/// <c>BeatSyncInfoTable</c> row, on game build 548ddc95… (Steam build 18330018; docs/findings/bgm-cue-beat-grid.md).
/// </summary>
public static class MusicTracks
{
    /// <summary>The embedded copy of the tempo table.</summary>
    public const string ResourceName = "Metaphor.Core.bgm-tempo.json";

    private static readonly Lazy<IReadOnlyDictionary<int, MusicTrack>> Table = new(() =>
    {
        using var stream = typeof(MusicTracks).Assembly.GetManifestResourceStream(ResourceName);
        return stream is null ? new Dictionary<int, MusicTrack>() : Parse(stream);
    });

    /// <summary>The shipped grids by cue id, read on first use.</summary>
    public static IReadOnlyDictionary<int, MusicTrack> Shipped => Table.Value;

    /// <summary>The grids a tempo table holds, by cue id. A row without an int <c>cue</c> or a positive <c>bpm</c> and
    /// <c>beatsPerBar</c> is left out, and so is a key without a number <c>atS</c> and an int <c>tonic</c> 0 to 11.
    /// </summary>
    public static IReadOnlyDictionary<int, MusicTrack> Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var tracks = new Dictionary<int, MusicTrack>();
        if (!document.RootElement.TryGetProperty("cues", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return tracks;
        }
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object || Int(row, "cue") is not { } cue ||
                Number(row, "bpm") is not { } bpm || bpm <= 0 || Int(row, "beatsPerBar") is not { } perBar ||
                perBar <= 0)
            {
                continue;
            }
            var sync = row.TryGetProperty("sync", out var s) && s.ValueKind == JsonValueKind.True;
            tracks[cue] = new(
                cue, bpm, perBar, Number(row, "beatStartS") ?? 0, Number(row, "loopStartS"), Number(row, "loopEndS"),
                sync, KeysOf(row));
        }
        return tracks;
    }

    private static List<MusicKey> KeysOf(JsonElement row)
    {
        var keys = new List<MusicKey>();
        if (row.TryGetProperty("keys", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var key in list.EnumerateArray())
            {
                if (key.ValueKind == JsonValueKind.Object && Number(key, "atS") is { } at &&
                    Int(key, "tonic") is >= 0 and < 12 and { } tonic)
                {
                    keys.Add(new(at, tonic, key.TryGetProperty("minor", out var m) && m.ValueKind == JsonValueKind.True));
                }
            }
        }
        return [.. keys.OrderBy(k => k.AtS)];
    }

    private static double? Number(JsonElement row, string property) =>
        row.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out var number) && double.IsFinite(number) ? number : null;

    private static int? Int(JsonElement row, string property) =>
        row.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var number) ? number : null;
}
