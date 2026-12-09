namespace Metaphor.Core.Inspector;

/// <summary>Whether the live inspector's pipe opens (#291, ADR 0034): only in dev mode, and only with
/// <see cref="OptInFile"/> in the mod's folder, so no player's run has a way in from outside the game. The hook layer's
/// inspector asks this before it makes its pipe (architecture rule 17).</summary>
public static class InspectorSwitch
{
    /// <summary>The opt-in file, named bare so it is looked for only in the mod's folder.</summary>
    public const string OptInFile = "opt-in-inspector.txt";

    /// <summary>True in dev mode when <paramref name="exists"/> finds <see cref="OptInFile"/>; else false.</summary>
    public static bool Opens(DevMode devMode, Func<string, bool> exists) =>
        HookOptIn.Decide(devOnly: true, OptInFile, devMode, exists) == HookInclusion.Included;
}
