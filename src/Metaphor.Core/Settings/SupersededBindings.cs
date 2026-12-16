namespace Metaphor.Core.Settings;

/// <summary>Bindings whose default changed, and how a settings file that has the old default written out is read. The
/// file stores a binding only when F2 changed it or "Reset all keys" wrote it, and then stores its value, so a file
/// can't say whether a value equal to the old default was chosen or merely written out (#2075). The rule: a written
/// old default is read as the new default (it is dropped, so the binding is the default) unless the pair's other
/// binding was changed to something else, which marks the player as having chosen. A player who truly chose the old
/// value, with nothing else changed, gets the new default and can bind another chord in F2.</summary>
internal static class SupersededBindings
{
    /// <summary>One swapped pair of bindings: each now has the other's old value as its default (#2075: battle LB with
    /// D-pad Up and Left, the enemy before and the command wheel).</summary>
    private sealed record Swap(string PathA, int OldA, string PathB, int OldB);

    private static readonly Swap[] Swaps =
    [
        new("battle.enemyPreviousButton", 0x0080, "battle.commandWheelButton", 0x0010),
    ];

    /// <summary><paramref name="read"/> without the written old defaults the rule above takes for the new ones;
    /// <paramref name="log"/> says each.</summary>
    internal static Dictionary<string, int> Apply(Dictionary<string, int> read, Action<string> log)
    {
        foreach (var swap in Swaps)
        {
            var aOld = read.TryGetValue(swap.PathA, out var a) && a == swap.OldA;
            var bOld = read.TryGetValue(swap.PathB, out var b) && b == swap.OldB;
            var aFree = aOld || !read.ContainsKey(swap.PathA);
            var bFree = bOld || !read.ContainsKey(swap.PathB);
            if (aOld && bFree)
            {
                read.Remove(swap.PathA);
                log($"settings file: \"keys.{swap.PathA}\" is the old default, now moved; using the new default");
            }
            if (bOld && aFree)
            {
                read.Remove(swap.PathB);
                log($"settings file: \"keys.{swap.PathB}\" is the old default, now moved; using the new default");
            }
        }
        return read;
    }
}
