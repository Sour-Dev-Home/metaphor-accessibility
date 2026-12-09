using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Knows the question of the yes/no dialog the level-up point screen opens (#1578): the dialog is a
/// <see cref="YesNoDialogFocus"/> one opened with no select window and no fetch of its text, so the point screen's last
/// focus is all that tells it apart. The question is kept from that focus, whatever press or key then opens the dialog,
/// and forgotten when the focus moves elsewhere first. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam 18330018; 2026-12-04 session, main 500e91b0, 1997917 to 1998958 ms): the dialog
/// opened right after the point screen's focus on its last row with 0 points left, with no resolve or select record
/// between. The labels are from the English <c>System_Message.msg</c> read from <c>base.cpk</c> with
/// <c>tools/Metaphor.CpkExtract</c> (2026-12-04): <c>System_LVUP_POINT_02</c> "End point allocation?", and
/// <c>System_LVUP_POINT_01</c> and <c>_03</c>, both "You still have points remaining. End allocation anyway?". That the
/// dialog draws <c>_02</c> with no points left, and <c>_01</c> with some, is <c>[NEEDS VERIFICATION]</c> by ear.
/// </remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.LevelUpPoints)]
public sealed class LevelUpConfirmQuestion : IScreenObserver, IYesNoQuestion
{
    /// <summary>The question with no points left.</summary>
    public const string DoneLabel = "System_LVUP_POINT_02";

    /// <summary>The question with points left.</summary>
    public const string PointsLeftLabel = "System_LVUP_POINT_01";

    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private string? question;

    /// <param name="on">Whether the question is given, read when the dialog opens.</param>
    public LevelUpConfirmQuestion(Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(on);
        this.on = on;
    }

    /// <summary>Keeps the question while the point screen's focus is on it, distributing; forgets it on any other focus
    /// but the dialog's opening.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change == ScreenChange.Left
            || (change.Change == ScreenChange.Entered && change.Screen == YesNoDialogFocus.Screen))
        {
            return;
        }
        lock (gate)
        {
            question = change.Screen == LevelUpFocus.Screen && change.LevelUp?.PointsLeft is { } left
                ? (left > 0 ? PointsLeftLabel : DoneLabel)
                : null;
        }
    }

    /// <inheritdoc/>
    public string? TakeQuestion()
    {
        string? label;
        lock (gate)
        {
            label = question;
            question = null;
        }
        return label is not null && on() ? label : null;
    }
}
