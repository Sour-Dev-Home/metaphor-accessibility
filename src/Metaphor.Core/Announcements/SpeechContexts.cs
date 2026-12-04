namespace Metaphor.Core.Announcements;

/// <summary>Where the player was when a line came (#1462), for the speech timing log: menu for an F2 line
/// (<see cref="Announcement.FromSettingsMenu"/>), else battle while the game reports one (<see cref="Battle.IBattleScene"/>), else dialogue for a <see cref="SpeechKind.Dialogue"/> line, else field while the
/// player roams freely (<c>IFieldReads.InFreeRoam</c>), else menu for a focus move, a key or a help line, else other.
/// A cutscene isn't told apart: nothing the speech layer can read marks one, so its lines count as dialogue or other.
/// </summary>
public static class SpeechContexts
{
    public const string Battle = "battle";
    public const string Dialogue = "dialogue";
    public const string Field = "field";
    public const string Menu = "menu";
    public const string Other = "other";

    /// <summary>The context of a line of <paramref name="kind"/>, asking the game only as far as needed.</summary>
    public static string Of(
        SpeechKind? kind, Func<bool> inBattle, Func<bool> inFreeRoam, bool fromSettingsMenu = false)
    {
        ArgumentNullException.ThrowIfNull(inBattle);
        ArgumentNullException.ThrowIfNull(inFreeRoam);
        // F2's own lines are menu wherever it was opened: the line says so, since the Key kind is shared with the field's.
        if (fromSettingsMenu)
        {
            return Menu;
        }
        if (inBattle())
        {
            return Battle;
        }
        if (kind == SpeechKind.Dialogue)
        {
            return Dialogue;
        }
        if (inFreeRoam())
        {
            return Field;
        }
        return kind is SpeechKind.Navigation or SpeechKind.Key or SpeechKind.Help ? Menu : Other;
    }
}
