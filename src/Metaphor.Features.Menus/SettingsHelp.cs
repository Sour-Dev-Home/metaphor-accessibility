using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The game's own settings rows' help lines on the details key (#560, #907, ADR 0023): the line the game fetched
/// for the row as the cursor settled on it, kept by the page, the page's row count and the row, so a row says its line
/// once the player has moved to it. Never fetches a line itself. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) each move on a settings page resolves the focused row's name and then
/// its help line, before the settled cursor record, alongside the names of rows being redrawn
/// (docs/raw-sources/settings-ok-and-rows-by-ear-2026-11-21.md). The help lines are <c>System_Option_29</c> to <c>_44</c>,
/// <c>_75</c> to <c>_81</c>, <c>_90</c>, <c>_92</c>, <c>_94</c>, <c>_104</c> and <c>_113</c>, and every
/// <c>System_tips_message_PC_*</c> (docs/findings/settings-screens-inventory-static.md). So the last help line fetched
/// since the last settled input is the focused row's, except on a page opening: there one burst fetches the focused row's
/// name (<c>System_subject_name_PC_29</c> "BGM Volume" on Sound Settings), then every row's help line
/// (<c>System_Option_75</c> to <c>_77</c>, <c>System_tips_message_PC_28</c>, <c>_32</c>), and only then settles the
/// cursor at index 0, count 6 (by ear 2026-12-01b, game build 548ddc95, Steam 18330018, docs/raw-sources/settings-help-page-open-burst-2026-12-01b.md).
/// On 2026-12-01c the burst fetched every row's name then its help, in pairs, before the settle
/// (docs/raw-sources/settings-help-page-open-burst-2026-12-01c.md). So the line kept is the first help fetched after the
/// latest fetch of the settled row's own name label (<see cref="SettingsPageRows.NameLabel"/> for the page and index).
/// When that name isn't in the burst (or no help followed it), the first help after the latest row-name fetch (a
/// <c>System_subject_name_PC_*</c> label or a <c>System_Option_*</c> name that <see cref="SettingsPageRows"/> lists) is
/// kept and later ones ignored until the next name or the settle; with no name fetched, the last help line is kept. A
/// row whose move fetched none says no more: an earlier fetch for the same row stays, a row never reached says
/// nothing.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.SettingsHelp)]
public sealed class SettingsHelp : ISerialResolveObserver, ICursorObserver, IScreenDetails
{
    private const string TipsPrefix = "System_tips_message_PC_";
    private const string OptionPrefix = "System_Option_";
    private const string SubjectPrefix = "System_subject_name_PC_";

    // The System_Option_* labels the pages list as row names (SettingsPageRows).
    private static readonly HashSet<string> OptionNameLabels = SettingsPageRows.Steam18330018
        .SelectMany(page => page.NameLabels)
        .OfType<string>()
        .Where(label => label.StartsWith(OptionPrefix, StringComparison.Ordinal))
        .ToHashSet(StringComparer.Ordinal);

    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly Lock gate = new();
    private readonly Dictionary<(string ScreenClass, int Count, int Index), int> learned = [];
    private readonly List<(string Label, int Serial)> burst = [];
    private int? pending;
    private bool nameSeen;
    private bool helpTaken;

    public SettingsHelp(MessageSerials serials, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.cleaner = cleaner;
    }

    /// <summary>Whether the details key says a line, from its setting; on when not given.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>Keeps the last help line the game fetches since the last settled cursor input.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (serials.FindBySerial(resolve.Serial) is not { } message)
        {
            return;
        }
        if (IsRowName(message.Label) || IsHelp(message.Label))
        {
            lock (gate)
            {
                burst.Add((message.Label, resolve.Serial));
            }
        }
        if (IsRowName(message.Label))
        {
            lock (gate)
            {
                nameSeen = true;
                helpTaken = false;
            }
        }
        else if (IsHelp(message.Label))
        {
            lock (gate)
            {
                // After a row name, only the first line counts: a page-open burst follows it with every row's line.
                if (!nameSeen || !helpTaken)
                {
                    pending = resolve.Serial;
                    helpTaken = true;
                }
            }
        }
    }

    /// <summary>Ties the line fetched since the last settled input to the row the cursor settled on.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsMove)
        {
            return;
        }
        lock (gate)
        {
            if (pending is { } serial && input.ScreenClass is { } screenClass
                && CursorScreens.IdOf(screenClass) == CursorScreenId.SettingsPage && !input.OffList)
            {
                learned[(screenClass, input.Count ?? -1, input.Index)] = AfterFocusedName(input, screenClass) ?? serial;
            }
            pending = null;
            burst.Clear();
            nameSeen = false;
            helpTaken = false;
        }
    }

    /// <summary>The focused row's help line for the details key, or null on another screen, for a row whose line wasn't
    /// fetched, or when it is off.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (!On() || focus.OffList || CursorScreens.IdOf(focus.ScreenClass) != CursorScreenId.SettingsPage)
        {
            return null;
        }
        int serial;
        lock (gate)
        {
            if (!learned.TryGetValue((focus.ScreenClass, focus.Count ?? -1, focus.Index), out serial))
            {
                return null;
            }
        }
        return serials.TextOf(serial, cleaner);
    }

    // The first help line fetched after the latest fetch of the settled row's own name label, or null when the page's
    // rows or that name aren't known or no help followed it. Call under the gate.
    private int? AfterFocusedName(CursorInput input, string screenClass)
    {
        var rows = SettingsPageRows.Steam18330018.FirstOrDefault(known =>
            known.Page == PageIndex(screenClass) && known.Total == input.Count);
        if (rows?.NameLabel(input.Index) is not { } name)
        {
            return null;
        }
        var at = burst.FindLastIndex(fetched => fetched.Label == name);
        for (var next = at + 1; at >= 0 && next < burst.Count; next++)
        {
            if (IsHelp(burst[next].Label))
            {
                return burst[next].Serial;
            }
        }
        return null;
    }

    private static int PageIndex(string screenClass)
    {
        for (var at = 0; at < SettingsPages.Classes.Count; at++)
        {
            if (SettingsPages.Classes[at] == screenClass)
            {
                return at;
            }
        }
        return -1;
    }

    private static bool IsRowName(string label) =>
        label.StartsWith(SubjectPrefix, StringComparison.Ordinal) || OptionNameLabels.Contains(label);

    private static bool IsHelp(string label)
    {
        if (label.StartsWith(TipsPrefix, StringComparison.Ordinal))
        {
            return true;
        }
        return label.StartsWith(OptionPrefix, StringComparison.Ordinal)
            && int.TryParse(label.AsSpan(OptionPrefix.Length), out var number)
            && (number is >= 29 and <= 44 or >= 75 and <= 81 or 90 or 92 or 94 or 104 or 113);
    }
}
