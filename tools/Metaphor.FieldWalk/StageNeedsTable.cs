using System.Globalization;
using System.Text;

namespace Metaphor.FieldWalk;

/// <summary>A thing a stage needs done (#2410): the flag it sets and where the walk stands to use it, in world
/// units.</summary>
public sealed record NeedThing(int Flag, float X, float Y, float Z);

/// <summary>The things map <paramref name="Map"/> needs done (#2410) while every <paramref name="On"/> flag is set and no
/// <paramref name="Off"/> flag is: levers to use, people to talk to, or sneak enemies to stun.</summary>
public sealed record StageNeed(int Map, string Kind, IReadOnlyList<int> On, IReadOnlyList<int> Off, IReadOnlyList<NeedThing> Things);

/// <summary>The table the objective key reads (<c>data/fields/stage-needs.json</c>, #2410), from what the walk already
/// derives: the legs of each dungeon stage (<see cref="StageWalks"/>, #2397) for levers and talks, and each stealth
/// section's enemies (<see cref="SneakSections"/>) for sneaking. Game build 548ddc95
/// (docs/findings/dungeon-stages-ended-by-gimmicks-and-battles-static.md).</summary>
public static class StageNeedsTable
{
    /// <summary>A lever or another gimmick.</summary>
    public const string Lever = "lever";

    /// <summary>A person to talk to.</summary>
    public const string Talk = "talk";

    /// <summary>A sneak enemy to stun.</summary>
    public const string Sneak = "sneak";

    /// <summary>The levers and talks of <paramref name="plans"/>: per plan and map, its legs and its ending thing that are
    /// gimmicks or people, while the plan's dungeon flag is set and the next clear. A sneak enemy's leg is left to
    /// <see cref="FromSections"/>, whose bounds don't rest on the dungeon stages' order.</summary>
    public static IEnumerable<StageNeed> FromPlans(IEnumerable<StagePlan> plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        return plans.Where(plan => plan.Goal is not null && plan.Legs is not null).SelectMany(plan =>
            plan.Legs!.Concat(plan.Ending is { } ending ? [ending] : [])
                .Where(leg => leg.Kind is ThingKind.Gimmick or ThingKind.Person)
                .GroupBy(leg => (leg.Goal.Map, Kind: leg.Kind == ThingKind.Gimmick ? Lever : Talk))
                .Select(group => new StageNeed(group.Key.Map, group.Key.Kind, [plan.Flag], [plan.Next],
                    [.. group.OrderBy(leg => leg.Goal.Flag).Select(Thing)])));
    }

    // A person is led to where they stand, as the game's own marker on a person is; a gimmick to where the walk used it.
    private static NeedThing Thing(StageLeg leg) => leg.Kind == ThingKind.Person
        ? new(leg.Goal.Flag, leg.Place.X, leg.Place.Y, leg.Place.Z)
        : new(leg.Goal.Flag, leg.Goal.X, leg.Goal.Y ?? 0, leg.Goal.Z);

    /// <summary>Each section's enemies, on each map <paramref name="place"/> puts them on, while the section is under
    /// way.</summary>
    public static IEnumerable<StageNeed> FromSections(
        IEnumerable<SneakSection> sections, Func<SneakSection, IEnumerable<(int Map, NeedThing Thing)>> place)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(place);
        return sections.SelectMany(section => place(section).GroupBy(placed => placed.Map).Select(group => new StageNeed(
            group.Key, Sneak, section.On, section.Off, [.. group.Select(placed => placed.Thing).OrderBy(thing => thing.Flag)])));
    }

    /// <summary>The whole table over <paramref name="walks"/>: the walked dungeons' stages and the stealth sections of the
    /// <c>data/fields</c> folder <paramref name="fields"/>, ordered by map.</summary>
    public static IReadOnlyList<StageNeed> Of(RealWalks walks, string fields)
    {
        ArgumentNullException.ThrowIfNull(walks);
        var plans = Dungeon.Walked.SelectMany(dungeon => new StageWalks(walks, dungeon).Plans);
        var sections = FromSections(SneakSections.Load(fields), section => walks.World.MapsOf(section.Field)
            .Select(map => walks.World.Map(map)!)
            .SelectMany(map => map.Things.Where(thing => thing.Kind == ThingKind.Enemy)
                .SelectMany(thing => section.Enemies.Where(enemy => enemy.Name == thing.Id).Select(enemy =>
                {
                    var (x, y, z) = RealWalks.Approach(map, thing);
                    return (map.Id, new NeedThing(enemy.Flag, x, y, z));
                }))));
        return [.. FromPlans(plans).Concat(sections).OrderBy(need => need.Map).ThenBy(need => need.On[0])];
    }

    /// <summary>The file's JSON for <paramref name="needs"/>, found on game build <paramref name="build"/>.</summary>
    public static string Json(IReadOnlyList<StageNeed> needs, string build)
    {
        ArgumentNullException.ThrowIfNull(needs);
        var text = new StringBuilder()
            .Append("{\n  \"format\": 1,\n  \"build\": \"").Append(build)
            .Append("\",\n  \"source\": \"tools/Metaphor.FieldWalk needs, docs/findings/dungeon-stages-ended-by-gimmicks-and-battles-static.md\",\n  \"needs\": [");
        for (var i = 0; i < needs.Count; i++)
        {
            var need = needs[i];
            text.Append(i == 0 ? "\n" : ",\n").Append(CultureInfo.InvariantCulture,
                    $"    {{\"map\": {need.Map}, \"kind\": \"{need.Kind}\", \"on\": {Flags(need.On)}, \"off\": {Flags(need.Off)}, \"things\": [")
                .AppendJoin(", ", need.Things.Select(thing => string.Create(CultureInfo.InvariantCulture,
                    $"{{\"flag\": \"0x{thing.Flag:x}\", \"at\": [{thing.X:0}, {thing.Y:0}, {thing.Z:0}]}}")))
                .Append("]}");
        }
        return text.Append(needs.Count == 0 ? "]" : "\n  ]").Append("\n}\n").ToString();
    }

    private static string Flags(IReadOnlyList<int> flags) =>
        "[" + string.Join(", ", flags.Select(flag => string.Create(CultureInfo.InvariantCulture, $"\"0x{flag:x}\""))) + "]";
}
