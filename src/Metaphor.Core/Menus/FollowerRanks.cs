namespace Metaphor.Core.Menus;

/// <summary>Reads a follower's rank as the game data block holds it (#199).</summary>
public interface IFollowerRanks
{
    /// <summary>Follower <paramref name="follower"/>'s rank, 0 to 8, or null when unknown.</summary>
    int? RankOf(int follower);
}

/// <summary>The follower rank array and the follower IDs (#199), kept here so they are tested without the game. On build
/// 548ddc95… (Steam build 18330018) the ranks are an <c>int</c> per follower ID from the game data block's
/// <see cref="Offset"/>, 23 of them, clamped by <c>FollowerSetRank</c> to 0 to 8; a Followers row is matched to its ID
/// by the <c>CharaName.msg</c> label the list fetched for it (docs/findings/follower-rank-array-by-follower-id.md).
/// </summary>
public static class FollowerRanks
{
    /// <summary>The rank array, from the game data block.</summary>
    public const int Offset = 0x24674;

    /// <summary>How many followers the array holds (<c>id &lt; 0x17</c>).</summary>
    public const int Count = 23;

    /// <summary>The highest rank <c>FollowerSetRank</c> stores.</summary>
    public const int MaxRank = 8;

    // The FollowerID enum of DeathChaos25/metaphor-010-templates (metaphor_enums.bt, commit cfccaa2f; facts only, the
    // repository has no licence), keyed by the name labels the Followers list fetched on 2026-12-03; its IDs 1 and 7
    // gave Gallica's 8 and Eupha's 6 in that session's rank capture. The prince (22) has no row on the list.
    private static readonly Dictionary<string, int> ByLabel = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CharaName_PC11_Gallica"] = 1,
        ["CharaName_PC02_Stroll"] = 2,
        ["CharaName_PC03_Hulkenberg"] = 3,
        ["CharaName_PC04_Haizame"] = 4,
        ["CharaName_PC05_Junus"] = 5,
        ["CharaName_PC06_Eupha"] = 7,
        ["CharaName_PC08_Basilio"] = 8,
        ["CharaName_PC13_Neueirus"] = 9,
        ["CharaName_FO01_Maria"] = 10,
        ["CharaName_FO02_Cathelina"] = 11,
        ["CharaName_FO04_Aronzo"] = 12,
        ["CharaName_FO07_Bardon"] = 13,
        ["CharaName_FO05_Bergitta"] = 14,
        ["CharaName_FO12_Mor"] = 15,
    };

    /// <summary>Where follower <paramref name="follower"/>'s rank lies, from the block; null outside the array.</summary>
    public static int? OffsetOf(int follower) => follower is >= 0 and < Count ? Offset + follower * 4 : null;

    /// <summary>The rank a raw value is, or null when it can't be one.</summary>
    public static int? Rank(int raw) => raw is >= 0 and <= MaxRank ? raw : null;

    /// <summary>The follower a name label belongs to, or null when it isn't a follower's.</summary>
    public static int? FollowerOf(string? label) =>
        label is not null && ByLabel.TryGetValue(label, out var follower) ? follower : null;
}
