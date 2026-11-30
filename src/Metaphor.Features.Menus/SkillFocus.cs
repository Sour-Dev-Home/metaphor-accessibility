using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the camp Skill screen's focus (#215): on entering the character list "Skill", then each character's
/// name and position ("n of total", or "n" when the game's count can't be read); on the skill list each skill's name and
/// position, with the tab's name first when it changes (<see cref="SkillTabs"/>); on a field skill's target list each
/// member's name and position. Each cuts off the last. Row 0 of a character list is the protagonist, by his typed name
/// (<see cref="ProtagonistName"/>); another row is named from the members the list fetched (<see cref="MemberRun"/>),
/// a skill from the skill names it fetched for the rows on view (<see cref="FetchedRows"/>). A row whose name isn't
/// known is said by its position. Costs and descriptions are #159. Safe to call from several threads.</summary>
/// <remarks>Classes on build 548ddc95 (Steam 18330018), each reached through <c>ChoiceGetCursor</c> in vtable slot 11
/// (docs/findings/camp-skill-party-status-tactics-screens-static.md; the first two logged in
/// docs/raw-sources/screen-class-session-2026-11-17.md). <c>[NEEDS VERIFICATION]</c> by ear: that the character lists
/// fetch their members as the Item target list does, that row 0 is the protagonist, that the skill list fetches its
/// rows' names with flags 9 as battle's does (#247), and the tab switch (<see cref="SkillTabs"/>).</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.SkillMenu)]
public sealed class SkillFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver
{
    /// <summary>The flags the skill list fetches a row's name with, as battle's skill list does (#247)
    /// <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int NameFlags = 9;

    /// <summary>Skill's character list, by its owner's class on build 548ddc95.</summary>
    public static Screen Characters { get; } = new("Skill", "SkillCharaSelChoice@ope@ui@app");

    /// <summary>Skill's skill list.</summary>
    public static Screen Skills { get; } = new("Skill list", "SkillSelectChoice@ope@ui@app");

    /// <summary>The members a field skill can target.</summary>
    public static Screen Target { get; } = new("Skill target", "SkillTargetCharaSelChoice@ope@ui@app");

    /// <summary>All the Skill screens.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [Characters, Skills, Target];

    private readonly IAnnouncer announcer;
    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly MemberRun members = new();
    private readonly FetchedRows rows = new(Skills.ScreenClass);
    private readonly SkillTabs tabs = new(Skills.ScreenClass);
    private readonly Lock gate = new();
    private string? tabToSay;

    public SkillFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>Whether a row says "of total" (#664) on a tab switch, asked as a first focus (#1082): the switch shows
    /// the tab's list afresh, as entering does. On by default.</summary>
    public Func<bool, bool> SayPositions { get; init; } = _ => true;

    /// <summary>Speaks the focus when a Skill screen is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen is null || !Screens.Contains(change.Screen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        if (change.Screen == Skills)
        {
            string? tab;
            lock (gate)
            {
                tab = tabToSay;
                tabToSay = null;
            }
            var focus = tab is null ? change : change with { SayPositions = SayPositions(true) };
            announcer.Announce(new Announcement(SkillLine(tab, focus), Interrupt: true));
            return;
        }
        var heading = change.Change == ScreenChange.Entered && change.Screen == Characters ? $"{Characters.Name}, " : "";
        announcer.Announce(new Announcement(heading + MemberLine(change), Interrupt: true));
    }

    /// <summary>Takes each member and skill name the game fetches.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (!members.Fetched(serials, resolve) && resolve.Flags == NameFlags
            && serials.InFile(resolve.Serial, MessageSerials.SkillNames))
        {
            rows.Fetched(resolve.Serial);
        }
    }

    /// <summary>Takes the skill list's view from each settled cursor input, before the menu screens tell it, and says a
    /// tab switch that leaves the focus on its row, which they don't tell.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var view = rows.Cursor(input);
        if (tabs.Settled(input, view is { Switched: true, NewVisit: false }) is not { } switched)
        {
            return;
        }
        var name = SkillTabs.Names[switched.Tab];
        if (switched.SameRow)
        {
            var change = new ScreenEvent(ScreenChange.FocusMoved, Skills, Skills.ScreenClass, input.Index, input.Count)
            {
                SayPositions = SayPositions(true),
            };
            announcer.Announce(new Announcement(SkillLine(name, change), Interrupt: true));
            return;
        }
        lock (gate)
        {
            tabToSay = name;
        }
    }

    private string SkillLine(string? tab, ScreenEvent change) =>
        change.Positioned(tab, rows.SerialAt(change.Index) is { } serial ? serials.TextOf(serial, cleaner) : null);

    private string MemberLine(ScreenEvent change) =>
        change.Positioned(change.Index == 0 ? ProtagonistName?.Invoke()
            : members.At(change.Index) is { } serial ? serials.TextOf(serial, cleaner) : null);
}

/// <summary>Which of the Skill list's two tabs shows (#215): Archetype on entering the list from another screen, then
/// the other on each switch. A switch is a settled input on the list right after another of its own with a new cursor
/// manager or a new count, or a new set of rows not reached by a move. The finding didn't find the switch statically
/// (docs/findings/camp-skill-party-status-tactics-screens-static.md, "The Skill tab"), so all of this, and the tabs'
/// order and words, are <c>[NEEDS VERIFICATION]</c> by ear (session #497, stop 2). The words are the mod's own, English
/// only, until a message label for them is found. Safe to use from several threads.</summary>
internal sealed class SkillTabs(string screenClass)
{
    /// <summary>The tabs' names, in the order a switch takes them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["Archetype", "Synthesis"];

    private readonly Lock gate = new();
    private bool onList;
    private long manager;
    private int? count;
    private int index;
    private int tab;

    /// <summary>Takes a cursor input of any screen; <paramref name="rowsChanged"/> is whether the list's rows changed
    /// without a move. When the input switched the tab: the tab now showing, and whether the focus stayed on its row, so
    /// the menu screens tell no move; else null.</summary>
    public (int Tab, bool SameRow)? Settled(CursorInput input, bool rowsChanged)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsMove)
        {
            return null;
        }
        lock (gate)
        {
            if (!string.Equals(input.ScreenClass, screenClass, StringComparison.Ordinal))
            {
                onList = false;
                return null;
            }
            var switched = onList && (input.Manager != manager || input.Count != count || rowsChanged);
            if (!onList)
            {
                tab = 0;
            }
            else if (switched)
            {
                tab = (tab + 1) % Names.Count;
            }
            var sameRow = input.Index == index;
            onList = true;
            manager = input.Manager;
            count = input.Count;
            index = input.Index;
            return switched ? (tab, sameRow) : null;
        }
    }
}
