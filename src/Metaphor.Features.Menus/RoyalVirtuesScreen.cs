using System.Globalization;
using System.Text;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Royal Virtues screen as it opens from the field (#1917): "Royal Virtues", then each virtue with
/// its rank, and "max" at the top rank, never the points to the next, such as "Royal Virtues. Courage 5 max. Wisdom
/// 4." The screen raises no cursor event, so it is known by the field's scene, read on
/// each input read; the line is said once each time the screen opens, through the menus' remembered row, so the
/// repeat binding (X) says it again while the screen is up and free roam forgets it. A virtue whose points can't be
/// read is left out; one whose thresholds can't be read says no rank. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95… (Steam build 18330018) the screen is the field's scene 4, <c>fldScene_HumanParam</c>,
/// which opens it on entry and returns to free roam when it closes
/// (docs/findings/royal-virtues-screen-is-field-scene-4-static.md). That the field bar's key opens it, that the screen
/// shows ranks as numbers 1 to 5, and the virtues' order on screen are <c>[NEEDS VERIFICATION]</c>: the feature is
/// tested. The names are the game's own messages <c>PcParam_01</c> to <c>PcParam_05</c>
/// (docs/findings/placeholder-tags-name-file-positions.md); a name not yet compiled says "virtue" and its number.
/// </remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.RoyalVirtues)]
public sealed class RoyalVirtuesScreen : IInputControls
{
    /// <summary>The words said for the screen.</summary>
    public const string Title = "Royal Virtues";

    /// <summary>The name its line is kept under for the repeat binding (<see cref="FocusedRowMemory.Tap"/>): the screen
    /// has no cursor record to take a class from.</summary>
    public const string RowClass = "RoyalVirtues";

    private readonly IRoyalVirtues virtues;
    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Lock gate = new();
    private bool open;

    /// <param name="virtues">The screen's state and the virtues' points and thresholds.</param>
    /// <param name="messages">The game's compiled messages, for the virtues' names.</param>
    /// <param name="announcer">Where the line is said: through the menus' remembered row, for the repeat binding.
    /// </param>
    /// <param name="cleaner">Takes the game's tags out of a name.</param>
    public RoyalVirtuesScreen(
        IRoyalVirtues virtues, IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(virtues);
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.cleaner = cleaner;
        this.virtues = virtues;
        this.messages = messages;
        this.announcer = announcer;
    }

    public int Pad(int pad, int buttons, bool made)
    {
        Check();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Check();
        return keys;
    }

    /// <summary>The whole line as it would be said now.</summary>
    public string Line()
    {
        var line = new StringBuilder(Title);
        for (var virtue = 0; virtue < RoyalVirtueRanks.Count; virtue++)
        {
            if (virtues.Points(virtue) is not { } points)
            {
                continue;
            }
            line.Append(". ").Append(Name(virtue));
            if (Thresholds(virtue) is not { } thresholds)
            {
                line.Append(CultureInfo.InvariantCulture, $", {points} points");
                continue;
            }
            line.Append(CultureInfo.InvariantCulture, $" {RoyalVirtueRanks.Rank(points, thresholds)}");
            if (RoyalVirtueRanks.ToNext(points, thresholds) is null)
            {
                line.Append(" max");
            }
        }
        return line.Append('.').ToString();
    }

    private void Check()
    {
        var now = virtues.ScreenOpen();
        lock (gate)
        {
            if (now == open)
            {
                return;
            }
            open = now;
        }
        if (now)
        {
            announcer.Announce(new Announcement(Line(), Interrupt: true));
        }
    }

    private string Name(int virtue) =>
        messages.Find($"PcParam_0{virtue + 1}") is { } message && cleaner.Clean(message.Text) is { Length: > 0 } name
            ? name
            : string.Create(CultureInfo.InvariantCulture, $"virtue {virtue + 1}");

    private int[]? Thresholds(int virtue)
    {
        var thresholds = new int[RoyalVirtueRanks.Steps];
        for (var step = 0; step < thresholds.Length; step++)
        {
            if (virtues.Threshold(virtue, step) is not { } threshold)
            {
                return null;
            }
            thresholds[step] = threshold;
        }
        return thresholds;
    }
}
