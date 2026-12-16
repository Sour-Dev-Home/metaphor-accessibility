using System.Text.RegularExpressions;
using Metaphor.ScreenCensus;

namespace Metaphor.ChoiceCatalogue;

/// <summary>How a choice reaches the screen, as far as the mod can hear it (docs/findings/choice-catalogue.md).
/// </summary>
public enum ChoiceRoute
{
    /// <summary>A script's select function, which calls <c>MsgRequestSelectByName</c>: <c>DialogueChoiceHook</c> sees
    /// it and <c>DialogueChoices</c> says the prompt and options.</summary>
    ScriptSelect,

    /// <summary>A select window of kind 0 that no script opened, such as an event timeline's reply choice:
    /// <c>SelectWindowHook</c> sees it and <c>SelectWindowChoices</c> passes it on as a choice.</summary>
    ReplyWindow,

    /// <summary>The game's yes/no choice, whichever code opens it: <c>YesNoDialogFocus</c> says its options.</summary>
    YesNo,

    /// <summary>A select window of another kind, not the yes/no, that no script opened. <c>YesNoDialogFocus</c> says
    /// one of kind 1 (#2098), but none was seen in a session, so it isn't counted as spoken.</summary>
    OtherWindow,
}

/// <summary>How far the mod speaks a choice.</summary>
public enum ChoiceStatus
{
    /// <summary>A route it takes is one a feature speaks, on a screen the census calls voiced.</summary>
    Voiced,

    /// <summary>Every route it takes is one no feature speaks.</summary>
    Unvoiced,

    /// <summary>No route is known: no script names it at a call, no event timeline puts it up, no session saw it.</summary>
    Unknown,
}

/// <summary>What the mod has for each route (#1946): the feature that speaks it, found as a class declared in the mod's
/// source, and the screen class the choice shows on, whose census status (<see cref="ModScreens"/>) must be voiced.
/// </summary>
public sealed partial class ChoiceRoutes
{
    private readonly IReadOnlySet<string> classes;
    private readonly ModScreens screens;

    public ChoiceRoutes(IReadOnlySet<string> classes, ModScreens screens)
    {
        this.classes = classes ?? throw new ArgumentNullException(nameof(classes));
        this.screens = screens ?? throw new ArgumentNullException(nameof(screens));
    }

    /// <summary>The route's speaking feature and screen class (either null when there is none or it isn't fixed). The
    /// screens are the ones sessions logged after each route's window (docs/findings/choice-catalogue.md).</summary>
    public static (string? Feature, string? Screen) Of(ChoiceRoute route) => route switch
    {
        ChoiceRoute.ScriptSelect => ("DialogueChoices", null),
        ChoiceRoute.ReplyWindow => ("SelectWindowChoices", "CommonTalkChoice@ope@ui@app"),
        ChoiceRoute.YesNo => ("YesNoDialogFocus", "YesNoChoiceSample@ope@ui@app"),
        _ => (null, null),
    };

    /// <summary>The mod as its source under <paramref name="sourceRoot"/> (the repository's <c>src/</c>) declares it.
    /// </summary>
    public static ChoiceRoutes Load(string sourceRoot)
    {
        ArgumentNullException.ThrowIfNull(sourceRoot);
        var classes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            foreach (Match match in ClassDeclaration().Matches(File.ReadAllText(file)))
            {
                classes.Add(match.Groups["name"].Value);
            }
        }
        return new(classes, ModScreens.Load(sourceRoot));
    }

    /// <summary>Whether the mod speaks a choice on <paramref name="route"/>.</summary>
    public bool Speaks(ChoiceRoute route) => Of(route) is ({ } feature, var screen) && classes.Contains(feature)
        && (screen is null || screens.Of(screen).Status == ScreenStatus.Voiced);

    /// <summary>The feature that passes a choice the scripts ask for by number (<c>MsgRequestSelectID</c>) on as one
    /// asked for by label (#1952), so <see cref="ChoiceRoute.ScriptSelect"/>'s feature speaks it.</summary>
    public const string ByNumberFeature = "ChoicesById";

    /// <summary>The status of <paramref name="calls"/> calls that ask for a choice by number: voiced when the mod
    /// declares <see cref="ByNumberFeature"/> and speaks <see cref="ChoiceRoute.ScriptSelect"/>, unknown with none.
    /// </summary>
    public ChoiceStatus ByNumberStatus(int calls) =>
        calls == 0 ? ChoiceStatus.Unknown
            : classes.Contains(ByNumberFeature) && Speaks(ChoiceRoute.ScriptSelect) ? ChoiceStatus.Voiced
            : ChoiceStatus.Unvoiced;

    /// <summary>The status of a choice that takes <paramref name="routes"/>.</summary>
    public ChoiceStatus Status(IEnumerable<ChoiceRoute> routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        var list = routes.ToList();
        return list.Count == 0 ? ChoiceStatus.Unknown
            : list.Any(Speaks) ? ChoiceStatus.Voiced
            : ChoiceStatus.Unvoiced;
    }

    // A declaration at the start of a line, after its modifiers, so a comment or string that names a class doesn't count.
    [GeneratedRegex(@"^[ \t]*(?:(?:public|internal|private|protected|sealed|static|abstract|partial|file)\s+)*class\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Multiline)]
    private static partial Regex ClassDeclaration();
}
