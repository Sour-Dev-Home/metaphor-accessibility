using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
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
/// known is said by its position. The details key reads a skill's description (<see cref="Details"/>), and a Synthesis's partner needs (#1104).
/// Safe to call from several threads.</summary>
/// <remarks>Classes on build 548ddc95 (Steam 18330018), each reached through <c>ChoiceGetCursor</c> in vtable slot 11
/// (docs/findings/camp-skill-party-status-tactics-screens-static.md; the first two logged in
/// docs/raw-sources/screen-class-session-2026-11-17.md). <c>[NEEDS VERIFICATION]</c> by ear: that the character lists
/// fetch their members as the Item target list does, that row 0 is the protagonist, and the tab switch
/// (<see cref="SkillTabs"/>). The skill list fetched its rows' names with flags 9 in the session of 2026-11-29
/// (docs/raw-sources/camp-skill-list-message-log-2026-11-29.md).</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.SkillMenu)]
public sealed class SkillFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver, IScreenDetails
{
    /// <summary>The flags the skill list fetches a row's name with, as battle's skill list does (#247).</summary>
    public const int NameFlags = 9;

    /// <summary>The flags the skill list fetches a row's description with (#1104).</summary>
    public const int DescriptionFlags = 7;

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
    // Each skill's description by its name's serial, and the name fetched last, for the next description to pair with.
    private readonly Dictionary<int, int> descriptions = [];
    private int? lastName;
    private int? memberUnit;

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

    /// <summary>The cost said after a skill's name, from its name's serial (#1104): the battle skill list's lookup
    /// (<see cref="BattleListAdditions.CostOf"/>), so it needs the battle cost setting on too. None says no cost.
    /// That the camp list's name serials resolve to the same labels the battle list's do is <c>[NEEDS VERIFICATION]</c>
    /// by ear (build 548ddc95, Steam 18330018).</summary>
    public Func<int, string?>? CostOf { get; init; }

    /// <summary>Why the game refuses a skill on this list, said after its cost (#159), from its name's serial and the
    /// unit of the member whose skills show (<see cref="UnitOf"/>): "battle only", "passive" or "not enough MP"
    /// (<see cref="SkillMenuLookups.RefusalOf"/>, row check <c>0xf31f80</c> on build 548ddc95,
    /// docs/findings/skill-usable-outside-battle-static.md). None says nothing. That the screen greys such a row is
    /// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public Func<int, int?, string?>? RefusalOf { get; init; }

    /// <summary>The unit of the member on a character list row, from the row and the name it said (null for the
    /// protagonist's row, which says the typed name); null when unknown (#159).</summary>
    public Func<int, string?, int?>? UnitOf { get; init; }

    /// <summary>Whether the Skill screen speaks now, read at each details press; on by default.</summary>
    public Func<bool> On { get; init; } = () => true;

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

    /// <summary>The focused skill's description for the details key (#1104): the one the list fetched right after the
    /// skill's name, then a Synthesis's partner needs (<see cref="NeedsOf"/>). Null on another screen, for a skill with
    /// neither, or while <see cref="On"/> is off.</summary>
    /// <remarks>On build 548ddc95 the skill list fetched each row's name with flags 9 then its description with flags 7,
    /// row by row (docs/raw-sources/camp-skill-list-message-log-2026-11-29.md). No skill-cost request was logged on
    /// this screen in that session; where its cost can be read is <c>[NEEDS VERIFICATION]</c> (#1104).</remarks>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        if (focus.Screen != Skills || !On() || rows.SerialAt(focus.Index) is not { } name)
        {
            return null;
        }
        int? description;
        lock (gate)
        {
            description = descriptions.TryGetValue(name, out var fetched) ? fetched : null;
        }
        var parts = new[] { description is { } text ? serials.TextOf(text, cleaner) : null, NeedsOf?.Invoke(name) }
            .OfType<string>().ToList();
        return parts.Count switch
        {
            0 => null,
            1 => parts[0],
            _ => string.Join(". ", parts.Select(part => part.TrimEnd('.'))),
        };
    }

    /// <summary>What a Synthesis needs, said after its description on the details key (#1104), from its name's serial
    /// (<see cref="SynthesisPartners"/>); null for another skill or while its setting is off.</summary>
    public Func<int, string?>? NeedsOf { get; init; }

    /// <summary>Takes each member and skill name the game fetches, and each skill's description after its name.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (members.Fetched(serials, resolve))
        {
            return;
        }
        if (resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.SkillNames))
        {
            rows.Fetched(resolve.Serial);
            lock (gate)
            {
                lastName = resolve.Serial;
            }
        }
        else if (resolve.Flags == DescriptionFlags && serials.InFile(resolve.Serial, MessageSerials.SkillDescriptions))
        {
            lock (gate)
            {
                if (lastName is { } name)
                {
                    descriptions[name] = resolve.Serial;
                    lastName = null;
                }
            }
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

    private string SkillLine(string? tab, ScreenEvent change)
    {
        if (rows.SerialAt(change.Index) is not { } serial)
        {
            return change.Positioned(tab);
        }
        int? unit;
        lock (gate)
        {
            unit = memberUnit;
        }
        return change.Positioned(tab, serials.TextOf(serial, cleaner), CostOf?.Invoke(serial),
            RefusalOf?.Invoke(serial, unit));
    }

    private string MemberLine(ScreenEvent change)
    {
        var name = change.Index == 0 ? ProtagonistName?.Invoke()
            : members.At(change.Index) is { } serial ? serials.TextOf(serial, cleaner) : null;
        // The member whose skills the list shows next: the last one focused (#159).
        var unit = UnitOf?.Invoke(change.Index, name);
        lock (gate)
        {
            memberUnit = unit;
        }
        return change.Positioned(name);
    }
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
