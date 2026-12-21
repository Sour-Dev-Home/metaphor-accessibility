namespace Metaphor.Core.Settings;

/// <summary>Bindings whose default changed, and how a settings file that has the old default written out is read. The
/// file stores a binding only when F2 changed it or "Reset all keys" wrote it, and then stores its value, so a file
/// can't say whether a value equal to the old default was chosen or merely written out (#2075). The rule: a written
/// old default is read as the new default (it is dropped, so the binding is the default) unless another binding of its
/// group was changed to something else, which marks the player as having chosen. A player who truly chose the old
/// value, with nothing else changed, gets the new default and can bind another chord in F2.</summary>
internal static class SupersededBindings
{
    /// <summary>One binding of a group and its old default.</summary>
    private sealed record Old(string Path, int Value);

    /// <summary>Groups of bindings whose defaults moved among themselves. #2075: battle LB with D-pad Up and Left, the
    /// enemy before and the command wheel, swapped. #2456: the field's LB with the D-pad, the nearby list's thing
    /// before and next, where am I and the guidance beep, from Up, Down, Left and Right to Left, Right, Up and Down.
    /// </summary>
    private static readonly Old[][] Groups =
    [
        [new("battle.enemyPreviousButton", 0x0080), new("battle.commandWheelButton", 0x0010)],
        [
            new("field.previousButton", 0x0010), new("field.nextButton", 0x0040), new("field.placeButton", 0x0080),
            new("field.guideButton", 0x0020),
        ],
    ];

    /// <summary><paramref name="read"/> without the written old defaults the rule above takes for the new ones;
    /// <paramref name="log"/> says each.</summary>
    internal static Dictionary<string, int> Apply(Dictionary<string, int> read, Action<string> log)
    {
        foreach (var group in Groups)
        {
            // A group is untouched when each of its bindings is missing or its old default.
            if (!group.All(old => !read.TryGetValue(old.Path, out var value) || value == old.Value))
            {
                continue;
            }
            foreach (var old in group.Where(old => read.ContainsKey(old.Path)))
            {
                read.Remove(old.Path);
                log($"settings file: \"keys.{old.Path}\" is the old default, now moved; using the new default");
            }
        }
        return read;
    }
}
