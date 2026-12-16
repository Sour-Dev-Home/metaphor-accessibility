namespace Metaphor.Features.Field;

/// <summary>A collision volume whose script sets a dungeon mission flag (#2022): the volume's name and world centre, the
/// flag (<see cref="DungeonMissionFlags"/>), and its row's two story flags (<see cref="HitRow"/>).</summary>
public readonly record struct DungeonStage(
    string Volume, float X, float Y, float Z, int Flag, int? Requires = null, int? Done = null);

/// <summary>Where the next stage of a dungeon starts, on a field with no marker for the current one (#2022). A kind-5
/// point shows only while its own flag is the top one, so nothing marks the volume that sets a field's first flag:
/// <c>f_0153_004</c> is entered with <c>0x3c16</c> on top, its points wait for <c>0x3c17</c> to <c>0x3c19</c>, and its
/// volume <c>e_2</c> sets <c>0x3c17</c>. Read from the field's collision script on game build 548ddc95… (Steam build
/// 18330018; docs/findings/dungeon-stage-volumes-static.md), not from play: that walking into the volume sets the flag
/// is [NEEDS VERIFICATION] by ear.</summary>
public static class DungeonStages
{
    private const byte LoadInt = 2;
    private const byte Call = 6;
    private const byte PrepCallK = 8;
    private const string SetFlag = "BitOn";

    /// <summary>The dungeon mission flags each named function of <paramref name="functions"/> sets itself with a constant,
    /// <c>BitOn(0x3c17)</c>, on any of its branches; a function that sets none isn't there. The first function of a name
    /// wins.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<int>> Setters(IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var setters = new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is { } name && seen.Add(name) && Flags(function) is { Count: > 0 } flags)
            {
                setters[name] = flags;
            }
        }
        return setters;
    }

    /// <summary>The volumes whose function sets a dungeon mission flag, one for each flag, in the
    /// <paramref name="hits"/>' order.</summary>
    public static IReadOnlyList<DungeonStage> Join(
        IEnumerable<(string Name, float X, float Y, float Z)> hits, IReadOnlyDictionary<string, HitRow> rows,
        IReadOnlyDictionary<string, IReadOnlyList<int>> setters)
    {
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(setters);
        return
        [
            .. from hit in hits
               where rows.ContainsKey(hit.Name)
               let row = rows[hit.Name]
               from flag in setters.GetValueOrDefault(row.Function) ?? []
               select new DungeonStage(hit.Name, hit.X, hit.Y, hit.Z, flag, row.Requires, row.Done),
        ];
    }

    /// <summary>The nearest open volume to <paramref name="x"/>, <paramref name="z"/> that sets the flag right after the
    /// top one <paramref name="flag"/> reads, or null: with no top flag, and for a later flag than the next, which
    /// another field may have to set first.</summary>
    public static DungeonStage? Next(IReadOnlyList<DungeonStage> stages, Func<int, bool?> flag, float x, float z)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(flag);
        if (stages.Count == 0 || DungeonMissionFlags.CurrentRow(flag) is not { } row)
        {
            return null;
        }
        var next = DungeonMissionFlags.FirstFlag + row + 1;
        var open = stages.Where(stage => stage.Flag == next && FieldExits.IsOpen(stage.Requires, stage.Done, flag)).ToList();
        return open.Count == 0 ? null
            : open.MinBy(stage => ((stage.X - x) * (stage.X - x)) + ((stage.Z - z) * (stage.Z - z)));
    }

    // A constant lookup of BitOn, one integer load, then the call.
    private static List<int> Flags(SquirrelFunction function)
    {
        var flags = new List<int>();
        var code = function.Code;
        for (var i = 0; i + 2 < code.Count; i++)
        {
            var at = code[i].Arg1;
            if (code[i].Op == PrepCallK && at >= 0 && at < function.Constants.Count &&
                function.Constants[at] is SetFlag && code[i + 1].Op == LoadInt && code[i + 2].Op == Call &&
                code[i + 1].Arg1 is >= DungeonMissionFlags.FirstFlag and < DungeonMissionFlags.FirstFlag + DungeonMissionFlags.Rows &&
                !flags.Contains(code[i + 1].Arg1))
            {
                flags.Add(code[i + 1].Arg1);
            }
        }
        return flags;
    }
}
