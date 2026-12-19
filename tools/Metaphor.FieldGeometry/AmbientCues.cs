namespace Metaphor.FieldGeometry;

/// <summary>Which cues of the field sound bank (<c>COMMON/sound/fieldse.acb</c>) loop, and what kind of thing each
/// is, by cue id (#2196). The 29 ids are the cues whose length the sheet gives as 0xFFFFFFFF, read with
/// <c>tools/Metaphor.BgmCues</c> on game build 548ddc95… (Steam build 18330018; the sheet has 112 cues). The kinds
/// are our own grouping of what those cues are called, and the names stay out of git
/// (docs/findings/bgm-cue-table-static.md); that a looping cue plays until its object goes away is
/// [NEEDS VERIFICATION] (docs/findings/field-ambient-sounds-static.md).</summary>
public static class AmbientCues
{
    /// <summary>A fire or a torch.</summary>
    public const string Fire = "fire";

    /// <summary>Moving water: a fountain, a wheel, a river, the sea.</summary>
    public const string Water = "water";

    /// <summary>A lift or an engine.</summary>
    public const string Machinery = "machinery";

    /// <summary>An insect or an undead creature.</summary>
    public const string Creature = "creature";

    /// <summary>A ship's waves and wind.</summary>
    public const string Ship = "ship";

    /// <summary>A cooking pot or pan.</summary>
    public const string Cooking = "cooking";

    /// <summary>A magical effect: a barrier, a rare pickup's glow, a sceptre.</summary>
    public const string Magic = "magic";

    /// <summary>A looping cue that is none of the above.</summary>
    public const string Other = "other";

    /// <summary>A cue that plays once (a door, a lever, a crash).</summary>
    public const string Event = "event";

    private static readonly Dictionary<int, string> LoopKinds = new()
    {
        [1] = Cooking,
        [13] = Cooking,
        [15] = Fire,
        [82] = Fire,
        [85] = Fire,
        [20] = Water,
        [26] = Water,
        [28] = Water,
        [29] = Water,
        [30] = Water,
        [25] = Machinery,
        [75] = Machinery,
        [64] = Creature,
        [94] = Creature,
        [57] = Magic,
        [63] = Magic,
        [87] = Magic,
        [88] = Magic,
        [89] = Magic,
        [90] = Magic,
        [58] = Other,
        [1003] = Ship,
        [1005] = Ship,
        [1006] = Ship,
        [1007] = Ship,
        [1103] = Ship,
        [1105] = Ship,
        [1106] = Ship,
        [1107] = Ship,
    };

    /// <summary>How many cues are known to loop.</summary>
    public static int LoopCount => LoopKinds.Count;

    /// <summary>Whether cue <paramref name="id"/> loops.</summary>
    public static bool Loops(int id) => LoopKinds.ContainsKey(id);

    /// <summary>The kind of cue <paramref name="id"/>: one of the loop kinds, or <see cref="Event"/>.</summary>
    public static string Kind(int id) => LoopKinds.GetValueOrDefault(id, Event);

    /// <summary>Every kind a cue can have, in report order.</summary>
    public static IReadOnlyList<string> Kinds { get; } = [Fire, Water, Machinery, Creature, Ship, Cooking, Magic, Other, Event];
}
