using System.Globalization;
using System.Text.Json;

namespace Metaphor.FieldWalk;

/// <summary>An enemy of a stealth section the player stuns (#2397): its spawn's name and place in the section's field
/// (<c>data/fields/field-enemies.json</c>), and the flag its stun sets.</summary>
public sealed record SneakEnemy(string Name, float X, float Y, float Z, int Flag);

/// <summary>A stealth section that ends once every enemy its start registers is stunned (#2397, dungeon 7's maps 212,
/// 215 and 217): under way while <paramref name="On"/> is set and <paramref name="Off"/> clear, ended by setting
/// <paramref name="Off"/>.</summary>
public sealed record SneakSection(string Field, IReadOnlyList<int> On, IReadOnlyList<int> Off, IReadOnlyList<SneakEnemy> Enemies);

/// <summary>Reads the sections of <c>data/fields/stealth-sections.json</c> that list their enemies (<c>--stealth</c>,
/// #2397) and makes them things and story records for a walk. A stun is a confirm within a person's reach of the enemy's
/// spawn while the section is under way; it sets the enemy's flag, and the one that makes the count the start set ends the
/// section, as <c>DNG_G_EnemyBreak_Sneak</c> counts counter <c>0xeb</c> down to zero and then calls the section's
/// <c>EN_END</c> (docs/findings/stealth-section-discover-script-static.md, build 548ddc95). That the enemy stands at its
/// spawn, and is stunned from any side, is [NEEDS VERIFICATION]: the game has the player stun it from behind as it
/// patrols.</summary>
public static class SneakSections
{
    /// <summary>The record kind a stun is.</summary>
    public const string Stun = "stun";

    /// <summary>The sections of the <c>data/fields</c> folder <paramref name="fields"/>: each one whose every enemy has a
    /// spawn and a flag and whose count is their number; none when either file is missing.</summary>
    public static IReadOnlyList<SneakSection> Load(string fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var sectionsFile = Path.Combine(fields, "stealth-sections.json");
        var enemiesFile = Path.Combine(fields, "field-enemies.json");
        if (!File.Exists(sectionsFile) || !File.Exists(enemiesFile))
        {
            return [];
        }
        using var spawnsJson = JsonDocument.Parse(File.ReadAllText(enemiesFile));
        var spawns = spawnsJson.RootElement.GetProperty("fields").EnumerateArray()
            .SelectMany(field => field.GetProperty("spawns").EnumerateArray().Select(spawn => (
                Key: (field.GetProperty("field").GetString()!, spawn.GetProperty("id").GetInt32()),
                Name: spawn.GetProperty("name").GetString()!,
                At: spawn.GetProperty("at").EnumerateArray().Select(value => value.GetSingle()).ToArray())))
            .ToDictionary(spawn => spawn.Key, spawn => (spawn.Name, spawn.At));
        using var sectionsJson = JsonDocument.Parse(File.ReadAllText(sectionsFile));
        var sections = new List<SneakSection>();
        foreach (var section in sectionsJson.RootElement.GetProperty("sections").EnumerateArray())
        {
            if (!section.TryGetProperty("enemies", out var listed) || section.GetProperty("count").ValueKind != JsonValueKind.Number)
            {
                continue;
            }
            var field = section.GetProperty("field").GetString()!;
            var enemies = listed.EnumerateArray()
                .Select(enemy => enemy.GetProperty("spawn").ValueKind == JsonValueKind.Number &&
                    enemy.GetProperty("flag").GetString() is { } flag &&
                    spawns.TryGetValue((field, enemy.GetProperty("spawn").GetInt32()), out var spawn)
                        ? new SneakEnemy(spawn.Name, spawn.At[0], spawn.At[1], spawn.At[2], Flag(flag))
                        : null)
                .ToList();
            if (enemies.Count == section.GetProperty("count").GetInt32() && enemies.All(enemy => enemy is not null))
            {
                sections.Add(new(field, Flags(section, "on"), Flags(section, "off"), [.. enemies.OfType<SneakEnemy>()]));
            }
        }
        return sections;
    }

    /// <summary>Each enemy of <paramref name="sections"/> as a thing of its field's maps.</summary>
    public static IEnumerable<(string Field, PlacedThing Thing)> Things(IEnumerable<SneakSection> sections) =>
        sections.SelectMany(section => section.Enemies.Select(enemy =>
            (section.Field, new PlacedThing(enemy.Name, ThingKind.Enemy, enemy.X, enemy.Y, enemy.Z, Rise: FieldFilesWorld.OneFloor))));

    /// <summary>The story records of <paramref name="sections"/>: per enemy a stun that sets its flag while the section is
    /// under way, and the count, run after it, that ends the section once every enemy's flag is set.</summary>
    public static IEnumerable<StoryTriggerRecord> Records(IEnumerable<SneakSection> sections) =>
        sections.SelectMany(section => section.Enemies.SelectMany(enemy => new StoryTriggerRecord[]
        {
            new(section.Field, Stun, enemy.Name, section.On, [.. section.Off, enemy.Flag], [enemy.Flag]),
            new(section.Field, Stun, enemy.Name, [.. section.On, .. section.Enemies.Select(other => other.Flag)], section.Off, section.Off)
            {
                After = true,
            },
        }));

    private static int Flag(string text) => int.Parse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static int[] Flags(JsonElement owner, string name) => [.. owner.GetProperty(name).EnumerateArray().Select(flag => Flag(flag.GetString()!))];
}
