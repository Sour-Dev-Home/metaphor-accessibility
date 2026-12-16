namespace Metaphor.Features.Field;

/// <summary>A place the dev-mode map jump may go (#2055, ADR 0036).</summary>
/// <param name="Id">Its name in the log, which doesn't change, so a program can look for it.</param>
/// <param name="Name">What is said.</param>
/// <param name="Map">The map id.</param>
/// <param name="Position">The arrival position, one the game's own scripts use for the map.</param>
/// <param name="Expects">The story state the map expects, as said.</param>
/// <param name="Risk">What may go wrong when the save doesn't match it, as said.</param>
public sealed record MapJumpTarget(string Id, string Name, int Map, int Position, string Expects, string Risk);

/// <summary>The only places the dev-mode map jump goes (ADR 0036): a short list in code, never read from a file, so
/// nothing else can be asked for. Each map and position pair is an exit of another map's own script, as the world model
/// has it (<c>data/fields/maps/*.json</c>, docs/findings/field-geometry-script-exits-static.md): 1/3 and 2/1 are the ways
/// out of <c>f_0001_003</c> and <c>f_0001_001</c>, 3/3 of <c>f_0001_002</c>, 143/0 to 146/0 each the way on from the map
/// before, and 499/0 the way into the rest area from <c>f_0151_006</c>. The story states are the objective rows and
/// dungeon flags the notes give for those maps (docs/findings/objective-draft-waypoints-chapter-1-static.md,
/// docs/findings/dungeon-stage-volumes-static.md, docs/findings/timed-run-map-146-static.md). Game build 548ddc95…, Steam
/// 18330018. What happens on a save in another state is [NEEDS VERIFICATION].</summary>
public static class MapJumpTargets
{
    private const string InTown = "objective row 2 or later, with the capital reached.";
    private const string TownRisk = "another row's scene may start.";
    private const string InMine = "objective row 7, inside the mine, dungeon flag 3 C 12.";
    private const string MineRisk = "the way on may be shut, or a scene may start.";

    /// <summary>Every target, in the order the next-target key goes through them.</summary>
    public static IReadOnlyList<MapJumpTarget> All { get; } =
    [
        new("town-1", "Sunlumeo Street", 1, 3, InTown, TownRisk),
        new("town-2", "Sunshade Row", 2, 1, InTown, TownRisk),
        new("town-3", "Grand Cathedral", 3, 3, InTown, TownRisk),
        new("rest-499", "Mine rest area", 499, 0, InMine, "the rest menu may not open. Its first row saves."),
        new("mine-143", "Mine", 143, 0, InMine, MineRisk),
        new("mine-144", "Mine", 144, 0, InMine, MineRisk),
        new("mine-145", "Mine", 145, 0, InMine, MineRisk),
        new("run-146", "Timed run", 146, 0, "objective row 7, dungeon flag 3 C 14.",
            "the run starts at once, and the map saves by itself too."),
    ];
}
