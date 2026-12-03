using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the camp Party, Status and Tactics screens' focus (#218), each cutting off the last. Party: "Party" on
/// entry, then each member's name and position ("n of total", or "n" when the game's count can't be read), row 0 the
/// protagonist by his typed name (<see cref="ProtagonistName"/>), another row named from the members the list fetched
/// (<see cref="MemberRun"/>), then the member's HP, MP and row, in a party slot or a reserve, as Order > Party says them (#1101,
/// <see cref="PartyMember.Says"/>). Status: "Status" and the character's name on entry, the Party row's when the page
/// fetched none; then on each move the member it fetched, as switching character; the 2026-11-29 session logged no
/// cursor record for the page, so <see cref="StatusPage"/> speaks it by the pad. Tactics: "Tactics" on entry, then
/// each option's label the list fetched and its position of <see cref="TacticsOptions"/> when the game's count can't be
/// read; the details key says the description under it (#1103). A name that isn't known is left out, never another
/// row's. Conditions and "party is full" are #156. Safe to call from several threads.</summary>
/// <remarks>Classes on build 548ddc95 (Steam 18330018), each reached through <c>ChoiceGetCursor</c> in vtable slot 11
/// (docs/findings/camp-skill-party-status-tactics-screens-static.md; logged in
/// docs/raw-sources/screen-class-session-2026-11-17.md and paired with Status in
/// docs/raw-sources/screen-class-link-2026-11-17.md). Tactics' six options are its six <c>ListInfoItem</c> entries
/// and layout parts (same finding). The 2026-11-29 session log (docs/raw-sources/camp-party-tactics-message-log-2026-11-29.md)
/// shows the Party list fetching its seven other members' names in one run before its first cursor record, row 0 the
/// protagonist's unfetched; the Tactics list fetching its six labels (flags 9), each followed by its description
/// (flags 7), in screen order before the settled cursor record of an opening or a refresh; and units 3, 5 and 8 going by
/// the names labelled <c>PC03</c>, <c>PC05</c> and <c>PC08</c>. <c>[NEEDS VERIFICATION]</c> by ear: that the other
/// members' units are their labels' <c>PCnn</c> too, that switching character on Status moves its cursor and fetches the
/// member's name, and the details line on Tactics.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.PartyMenu)]
public sealed class PartyFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver, IScreenDetails, IPadWatcher
{
    /// <summary>The Tactics list's options (docs/findings/camp-skill-party-status-tactics-screens-static.md).</summary>
    public const int TacticsOptions = 6;

    /// <summary>The flags the Tactics list fetches its option labels with, and the descriptions under them
    /// (docs/raw-sources/camp-party-tactics-message-log-2026-11-29.md).</summary>
    public const int TacticsLabelFlags = 9;

    /// <inheritdoc cref="TacticsLabelFlags"/>
    public const int TacticsTextFlags = 7;

    /// <summary>The protagonist's unit, which names no row (<see cref="MemberRanks.ProtagonistUnit"/>).</summary>
    public const int ProtagonistUnit = MemberRanks.ProtagonistUnit;

    // The options' labels are System_Battle_Tactics_NN, their descriptions System_Battle_Tactics_TextNN; a member's name
    // CharaName_PCnn_<name>, whose nn is its character's unit.
    private const string TacticsLabel = "System_Battle_Tactics_";
    private const string CharacterLabel = "CharaName_PC";

    // Gallica's unit (CharaName_PC11_Gallica). Her record holds hidden placeholders (level 1, 10 HP, 100 MP) the game
    // shows nowhere, so her Party row says only name and position (by ear 2026-12-01d, game build 548ddc95, recorded in
    // #1101's comments; no saved raw source yet, so the placeholder values are [NEEDS VERIFICATION] beyond that session).
    private const int GallicaUnit = 11;

    /// <summary>Party's member list, by its owner's class on build 548ddc95.</summary>
    public static Screen Party { get; } = new("Party", "StatusCharaSelChoice@ope@ui@app");

    /// <summary>A member's Status page (Y on Party).</summary>
    public static Screen Status { get; } = new("Status", "StatusMenuChoice@ope@ui@app");

    /// <summary>The Tactics list (X on Party).</summary>
    public static Screen Tactics { get; } = new("Tactics", "TacticalChangeChoice@ope@ui@app");

    /// <summary>All three screens.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [Party, Status, Tactics];

    private readonly IAnnouncer announcer;
    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly MemberRun members = new();
    private readonly Lock gate = new();
    private readonly InputStateChanges rowLines = new();
    private readonly FetchedRows tacticsLabels = new(Tactics.ScreenClass);
    private readonly FetchedRows tacticsTexts = new(Tactics.ScreenClass);

    // The member fetched since the last cursor input, the one the input before this screen event took, and the name the
    // Party row last focused said, for the Status page it opens.
    private int? pending;
    private int? taken;
    private string? partyName;
    private bool onStatus;

    // The Party row focused, and the row bit last read for each member said (#1101), to say when LB or RB toggles it.
    private int? partyRow;
    private readonly Dictionary<int, bool> rowBits = [];
    private readonly Dictionary<int, int> held = [];
    private long? recheckAt;

    public PartyFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>The milliseconds after a pad press that the focused member's row is read again; 100 is a start,
    /// [NEEDS VERIFICATION] by ear that LB or RB has changed the bit by then (#1101).</summary>
    public const int RowSettleMilliseconds = 100;

    /// <summary>The clock the settle is measured on; the process tick count when not given.</summary>
    public Func<long> MillisecondsNow { get; init; } = () => Environment.TickCount64;

    /// <summary>The protagonist's name as the player typed it, or null when it can't be read.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>The party's members, in a slot or a reserve, whose HP, MP and row a Party row says (#1101); none when not
    /// given.</summary>
    public IBattleParty? PartySlots { get; init; }

    /// <summary>Where the Debug build's <c>party-row</c> probe lines go (#1101); none when null.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>Whether the details key says the focused Tactics option's description, from its setting; on when not
    /// given.</summary>
    public Func<bool> DetailsOn { get; init; } = () => true;

    /// <summary>Whether a Party row says its member's level after the name (#1101), from its testing setting; off when
    /// not given.</summary>
    public Func<bool> LevelOn { get; init; } = () => false;

    /// <summary>Whether the Status page is open (<see cref="StatusPage.Open"/>), whose name fetches then leave the Party
    /// rows' run alone; closed when not given.</summary>
    public Func<bool> StatusPageOpen { get; init; } = () => false;

    /// <summary>Party row <paramref name="row"/>'s name, or null when it isn't known.</summary>
    public string? NameAt(int row) => MemberName(row);

    /// <summary>Party row <paramref name="row"/>'s member record by its name label's unit, or null when unread or
    /// Gallica's placeholder.</summary>
    public PartyMember? MemberAt(int row) => Unit(row) is { } unit ? Member(unit) : null;

    /// <summary>Speaks the focus when one of the three screens is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change is ScreenChange.Left or ScreenChange.Entered)
        {
            // A return to the list reads its rows afresh; a row changed while away is not a toggle.
            lock (gate)
            {
                partyRow = null;
                rowBits.Clear();
            }
        }
        if (change.Screen is null || !Screens.Contains(change.Screen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        var entered = change.Change == ScreenChange.Entered;
        var heading = entered ? change.Screen.Name : null;
        string line;
        if (change.Screen == Party)
        {
            var name = MemberName(change.Index);
            lock (gate)
            {
                partyName = name;
            }
            line = change.Positioned([heading, name, .. MemberDetails(change.Index)]);
        }
        else if (change.Screen == Status)
        {
            string? name;
            lock (gate)
            {
                name = Text(taken) ?? (entered ? partyName : null);
            }
            line = entered ? string.Join(", ", new[] { heading, name }.OfType<string>()) : change.Positioned(name);
        }
        else
        {
            line = (change.Count is null ? change with { Count = TacticsOptions } : change)
                .Positioned(heading, Text(tacticsLabels.SerialAt(change.Index)));
        }
        announcer.Announce(new Announcement(line, Interrupt: true));
    }

    /// <summary>The focused Tactics option's description for the details key, or null on another screen, before it was
    /// fetched, or when <see cref="DetailsOn"/> is off.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        return focus.Screen == Tactics && DetailsOn() ? Text(tacticsTexts.SerialAt(focus.Index)) : null;
    }

    /// <summary>Takes each member name and Tactics option the game fetches.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (TacticsRows(resolve) is { } rows)
        {
            rows.Fetched(resolve.Serial);
            return;
        }
        lock (gate)
        {
            // On the Status page a member's name is the page's character, not a Party row, so it leaves the run alone.
            var member = onStatus || StatusPageOpen()
                ? MemberRun.IsMember(serials, resolve)
                : members.Fetched(serials, resolve);
            if (member)
            {
                pending = resolve.Serial;
            }
        }
    }

    /// <summary>Takes the member fetched since the last input for the Status event this input brings; on any other
    /// screen, drops it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        tacticsLabels.Cursor(input);
        tacticsTexts.Cursor(input);
        if (input.IsMove)
        {
            return;
        }
        SayRowChange(input);
        lock (gate)
        {
            onStatus = string.Equals(input.ScreenClass, Status.ScreenClass, StringComparison.Ordinal);
            taken = onStatus ? pending : null;
            pending = null;
        }
    }

    // LB and RB move the focused member between rows (by ear 2026-12-03, #1101). Whether the game sends a cursor input
    // for them and whether the unit's flags change by then are [NEEDS VERIFICATION]; so on each settled input of the
    // focused Party row the member's Formation bit is read again, and said when it differs from the one last read for
    // that member. A row moved to has no earlier read for the new member, so the full line still says its row.
    private void SayRowChange(CursorInput input)
    {
        if (!string.Equals(input.ScreenClass, Party.ScreenClass, StringComparison.Ordinal))
        {
            return;
        }
        SayRowChange(input.Index);
    }

    /// <summary>Starts a re-read of the focused member's row <see cref="RowSettleMilliseconds"/> after any new button
    /// press while the Party list is focused (#1101): the 2026-12-03 by-ear log shows LB and RB send no cursor input.
    /// Which bit is which button is not assumed; any press that changes the row speaks. The read is made on the first
    /// pad read at or after the settle.</summary>
    public void Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return;
        }
        int? due = null;
        lock (gate)
        {
            var pressed = buttons & ~held.GetValueOrDefault(pad);
            held[pad] = buttons;
            if (partyRow is null || StatusPageOpen())
            {
                recheckAt = null;
                return;
            }
            var now = MillisecondsNow();
            if (pressed != 0)
            {
                recheckAt = now + RowSettleMilliseconds;
            }
            else if (recheckAt is { } at && now >= at)
            {
                recheckAt = null;
                due = partyRow;
            }
        }
        if (due is { } row)
        {
            SayRowChange(row);
        }
    }

    private void SayRowChange(int index)
    {
        int? row;
        lock (gate)
        {
            row = partyRow;
        }
        if (row is not { } focused || focused != index || Unit(focused) is not { } unit
            || Member(unit)?.RowBit is not { } bit)
        {
            return;
        }
        bool changed;
        lock (gate)
        {
            changed = rowBits.TryGetValue(unit, out var last) && last != bit;
            rowBits[unit] = bit;
        }
        if (changed)
        {
            announcer.Announce(new Announcement(bit ? "Back row" : "Front row", Interrupt: true));
        }
    }

    private string? MemberName(int row) =>
        row == 0 ? ProtagonistName?.Invoke() : Text(members.At(row));

    // A Party row's level while LevelOn, HP, MP and row (#1101): its character's unit is its name label's PCnn, row 0 the protagonist's unit
    // 1. A reserve's too: the 2026-11-30 session's slots held units 1, 5, 8 and 3, so Strohl's row said only his name
    // (docs/raw-sources/camp-party-reserve-rows-message-log-2026-11-30.md). A unit that can't be read says none.
    private IReadOnlyList<string?> MemberDetails(int row)
    {
        var label = row == 0 ? null : LabelOf(members.At(row));
        var unit = row == 0 ? ProtagonistUnit : UnitOf(label);
        var found = unit is { } known ? Member(known) : null;
        lock (gate)
        {
            partyRow = row;
            if (unit is { } key && found?.RowBit is { } bit)
            {
                rowBits[key] = bit;
            }
        }
        var says = found?.Says(LevelOn()) ?? (IReadOnlyList<string?>)[];
        LogRow(row, label, unit, says);
        return says;
    }

    private int? Unit(int row) => row == 0 ? ProtagonistUnit : UnitOf(LabelOf(members.At(row)));

    private PartyMember? Member(int unit) => unit == GallicaUnit ? null : PartySlots?.Member(unit);

    // #1101's session probe (Debug builds, whose message log is the only Log): a row's name label, the unit read from
    // it and what its record said, when that changed for the row since its last line.
    private void LogRow(int row, string? label, int? unit, IReadOnlyList<string?> says)
    {
        if (Log is null)
        {
            return;
        }
        var line = string.Create(CultureInfo.InvariantCulture,
            $"party-row index={row} label={label ?? "?"} unit={(unit is { } known ? known.ToString(CultureInfo.InvariantCulture) : "?")} says=\"{string.Join(", ", says.OfType<string>())}\"");
        if (rowLines.Changed(row.ToString(CultureInfo.InvariantCulture), line))
        {
            Log(line);
        }
    }

    private string? LabelOf(int? serial) => serial is { } known ? serials.FindBySerial(known)?.Label : null;

    private static int? UnitOf(string? label)
    {
        if (label is null || !label.StartsWith(CharacterLabel, StringComparison.Ordinal))
        {
            return null;
        }
        var end = label.IndexOf('_', CharacterLabel.Length);
        return int.TryParse(label.AsSpan(CharacterLabel.Length, (end < 0 ? label.Length : end) - CharacterLabel.Length),
            NumberStyles.None, CultureInfo.InvariantCulture, out var unit) ? unit : null;
    }

    // The option labels (flags 9) and the descriptions under them (flags 7), each fetched as the list opens or refreshes.
    private FetchedRows? TacticsRows(SerialResolved resolve)
    {
        if (serials.FindBySerial(resolve.Serial)?.Label is not { } label
            || !label.StartsWith(TacticsLabel, StringComparison.Ordinal))
        {
            return null;
        }
        var text = label.AsSpan(TacticsLabel.Length).StartsWith("Text", StringComparison.Ordinal);
        return resolve.Flags switch
        {
            TacticsLabelFlags when !text => tacticsLabels,
            TacticsTextFlags when text => tacticsTexts,
            _ => null,
        };
    }

    private string? Text(int? serial) => serial is { } known ? serials.TextOf(known, cleaner) : null;
}
