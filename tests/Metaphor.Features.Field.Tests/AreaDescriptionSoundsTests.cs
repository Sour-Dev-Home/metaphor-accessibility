using System.Text.Json;
using System.Text.RegularExpressions;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sound landmarks the area descriptions name (#2259) stand on what <c>data/fields/ambient/ambient.json</c>
/// proves: a description that says fire, water, a ship or a crowd is on a field with a placed looping emitter of that
/// kind, or a crowd volume. The repository's own files.</summary>
[Trait("Category", "Unit")]
public sealed class AreaDescriptionSoundsTests
{
    // A whole word in a description (so not "campfire", "waterway" or "warship") and the emitter kind, or "crowd" for a
    // crowd volume, that proves it.
    private static readonly (string Word, string Kind)[] Words =
        [("fires?", "fire"), ("water", "water"), ("ship", "ship"), ("crowd", "crowd"), ("chatter", "crowd")];

    [Fact]
    public void EverySoundADescriptionNamesIsInTheAmbientData()
    {
        var root = ObjectiveDataTests.RepositoryRoot();
        using var ambient = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "data", "fields", "ambient", "ambient.json")));
        var sounds = ambient.RootElement.GetProperty("fields").EnumerateArray().ToDictionary(
            f => f.GetProperty("field").GetString()!,
            f => f.GetProperty("emitters").EnumerateArray()
                .Where(e => e.GetProperty("loops").GetBoolean() && e.GetProperty("at").ValueKind != JsonValueKind.Null)
                .Select(e => e.GetProperty("kind").GetString()!)
                .Concat(f.GetProperty("crowds").GetArrayLength() > 0 ? ["crowd"] : Array.Empty<string>()).ToHashSet(),
            StringComparer.Ordinal);
        using var descriptions = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "data", "fields", "area-descriptions.json")));
        var named = 0;
        var unproven = new List<string>();
        foreach (var map in descriptions.RootElement.GetProperty("chapters").EnumerateArray()
            .SelectMany(c => c.GetProperty("maps").EnumerateArray())
            .Concat(descriptions.RootElement.GetProperty("side").EnumerateArray()))
        {
            var field = map.GetProperty("field").GetString()!;
            var text = map.GetProperty("description").GetString()!;
            foreach (var (word, kind) in Words.Where(w => Regex.IsMatch(text, $@"\b{w.Word}\b", RegexOptions.IgnoreCase)))
            {
                named++;
                if (!sounds.TryGetValue(field, out var kinds) || !kinds.Contains(kind))
                {
                    unproven.Add($"{field}: \"{word}\"");
                }
            }
        }

        Assert.True(named > 0, "no description names a sound");
        Assert.Empty(unproven);
    }
}
