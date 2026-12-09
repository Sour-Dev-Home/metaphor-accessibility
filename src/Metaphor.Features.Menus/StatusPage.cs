using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the camp Status page (#218, #156): Y on the Party list opens it on the focused row, saying
/// "Status", the character's name, level and the five stats St, Ma, En, Ag and
/// Lk (no HP or MP: the Party list's row says them, #1411) by the game's own names for them, with equipment (<see cref="StatusStats"/>), then the character EXP and each
/// condition by the game's name; then RB and LB switch to the next and previous Party row, wrapping, saying the
/// same without "Status". A value that can't be read is left out, never another member's. ATK and DEF are computed in
/// <c>.text1</c> by a formula not yet known (docs/findings/status-page-stats-with-equipment-static.md,
/// docs/findings/level-exp-table-growth-chr.md), so they aren't said; with <see cref="ExpToNextOn"/> the EXP to the
/// next level comes from the game's level table (<see cref="LevelExpTable"/>, #1412) in place of the total.
/// Safe to call from several threads.</summary>
/// <remarks>The page has no cursor record of its own, so <see cref="PartyFocus"/>'s Status screen never fires: in the
/// 2026-11-29 session (game build 548ddc95, Steam 18330018) Y on Party fetched the stat names and the character's name
/// with no cursor record until the page closed, and each RB or LB fetched the next or previous row's name once, in Party
/// row order (docs/findings/camp-status-page-opens-without-a-cursor-logged.md). That the page wraps from the last row to
/// the first, and opens the same way from the keyboard, is <c>[NEEDS VERIFICATION]</c>: the session didn't do either,
/// and this follows only the pad. The page draws the stats with equipment and the base beside them; that it says the
/// former aloud matches the number shown is <c>[NEEDS VERIFICATION]</c> by ear. The order
/// said, level before the stats, is the stat names' fetch order only; where the page draws level
/// is <c>[NEEDS VERIFICATION]</c>. The page closes on the next cursor record; that the Party list's return is told again
/// past <see cref="CursorEvents"/>' 250 ms quiet rule is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.StatusPage)]
public sealed class StatusPage : IPadWatcher, ICursorObserver, ISerialResolveObserver
{
    /// <summary>Y in the game's pad mask, <c>0x1000</c> on build 548ddc95
    /// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).</summary>
    public const int Y = 0x1000;

    /// <summary>The flags the page fetches the stat names with
    /// (docs/raw-sources/camp-status-page-message-log-2026-11-29.md).</summary>
    public const int StatNameFlags = 8;

    // The stats' names, St to Lk, in the order of PartyMember.Stats (docs/findings/level-up-point-distribution-choice-static.md).
    private static readonly string[] StatLabels =
        ["System_General_05", "System_General_06", "System_General_07", "System_General_08", "System_General_09"];

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly PartyFocus party;
    private readonly Lock gate = new();
    private readonly Dictionary<int, int> held = [];
    private readonly string?[] statNames = new string?[PartyMember.StatCount];

    // The last cursor record's class, the Party list's focused row and count, the page's row while it is open, and
    // whether its opening line waits for the stat names.
    private string? cursorClass;
    private int partyRow;
    private int? partyCount;
    private int? row;
    private bool waiting;

    // A direct opening (#1691): stat names fetched with no Party list last focused arm it, the character's name then
    // opens the page on that one character until the next cursor record.
    private bool armed;
    private bool direct;

    public StatusPage(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, PartyFocus party)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(party);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.party = party;
    }

    /// <summary>Whether the game's menus are open; open when not given.</summary>
    public Func<bool> MenusOpen { get; init; } = () => true;

    /// <summary>The equipment tables, for the stats' bonuses; none when not given, which leaves the stats out.</summary>
    public Func<IEquipmentItems?> Equipment { get; init; } = () => null;

    /// <summary>Whether to say the EXP to the next level, as the page shows it, instead of the total (#1412); off when
    /// not given.</summary>
    public Func<bool> ExpToNextOn { get; init; } = () => false;

    /// <summary>The level table, for the EXP to the next level; none when not given, which leaves it unsaid.</summary>
    public Func<LevelExpTable?> LevelExp { get; init; } = () => null;

    /// <summary>A condition bit's name (<see cref="ConditionNames.Name"/>); none when not given.</summary>
    public Func<int, string?> ConditionName { get; init; } = _ => null;

    /// <summary>Whether to speak the page when it opens with no Party list before it (#1691), as the treasure-box
    /// script's <c>CampStatus_OpenWithFixCharacter</c> may open it; off when not given. Which screen that script opens,
    /// and that the page fetches the stat names and the character's name then as it does on Y, are
    /// <c>[NEEDS VERIFICATION]</c> by ear, so this is a testing setting.</summary>
    public Func<bool> OpenedDirectlyOn { get; init; } = () => false;

    /// <summary>Whether the page is open: from Y on Party, or a direct opening's stat names, to the next cursor
    /// record.</summary>
    public bool Open
    {
        get
        {
            lock (gate)
            {
                return row is not null || armed || direct;
            }
        }
    }

    /// <summary>Opens the page on Y from Party, and switches character on RB or LB while it is open.</summary>
    public void Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return;
        }
        var menus = MenusOpen();
        int? say;
        bool heading;
        lock (gate)
        {
            var pressed = buttons & ~held.GetValueOrDefault(pad);
            held[pad] = buttons;
            heading = row is null;
            say = !menus ? null : heading ? Opened(pressed) : Switched(pressed);
        }
        if (say is { } at)
        {
            SayRow(at, heading);
        }
    }

    /// <summary>Takes the Party list's row and count; any cursor record means the page is closed.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            cursorClass = input.ScreenClass;
            row = null;
            waiting = false;
            armed = false;
            direct = false;
            if (IsParty(input.ScreenClass))
            {
                partyRow = input.Index;
                partyCount = input.Count ?? partyCount;
            }
        }
    }

    /// <summary>Takes the stat names as the game fetches them; the opening line waits for the last.</summary>
    public void Observe(SerialResolved resolve)
    {
        var stat = resolve.Flags == StatNameFlags && serials.FindBySerial(resolve.Serial)?.Label is { } label
            ? Array.IndexOf(StatLabels, label)
            : -1;
        if (stat < 0)
        {
            Named(resolve);
            return;
        }
        var directOn = OpenedDirectlyOn();
        int? say = null;
        lock (gate)
        {
            statNames[stat] = serials.TextOf(resolve.Serial, cleaner);
            armed |= directOn && row is null && !direct && !IsParty(cursorClass);
            if (waiting && statNames.All(name => name is not null))
            {
                waiting = false;
                say = row;
            }
        }
        if (say is { } at)
        {
            SayRow(at, heading: true);
        }
    }

    // A direct opening's character: the name fetched next after the stat names, as on Y (the finding above), its PCnn
    // the unit; one the party can't read says its name alone. Any other fetch but a heading (flags 6, 8) disarms: the
    // new-skill view fetches the same stat names, then skill texts and names, then a member's name
    // (docs/raw-sources/new-skill-view-message-log-2026-12-01.md). Whether RB and LB switch character on this route, and
    // what the protagonist's name fetch is before any Party list, are [NEEDS VERIFICATION]: shoulders say nothing here,
    // and the protagonist's name falls back to the fetched text.
    private void Named(SerialResolved resolve)
    {
        var member = MemberRun.IsMember(serials, resolve);
        lock (gate)
        {
            if (!armed || !member)
            {
                armed &= !member && resolve.Flags is 6 or StatNameFlags;
                return;
            }
            armed = false;
            direct = true;
        }
        var unit = PartyMember.UnitOfName(serials.FindBySerial(resolve.Serial)?.Label);
        var name = unit == PartyFocus.ProtagonistUnit ? party.NameAt(0) : null;
        Say(name ?? serials.TextOf(resolve.Serial, cleaner), unit is { } known ? party.MemberOfUnit(known) : null,
            heading: true);
    }

    // Under the gate: Y with the Party list last focused opens the page on its row, said now or once the stat names come.
    private int? Opened(int pressed)
    {
        if ((pressed & Y) == 0 || !IsParty(cursorClass))
        {
            return null;
        }
        row = partyRow;
        waiting = statNames.Any(name => name is null);
        return waiting ? null : partyRow;
    }

    // Under the gate: RB the next row, LB the previous, wrapping at the Party list's count.
    private int? Switched(int pressed)
    {
        var step = (pressed & ShoulderTaps.RightShoulder) != 0 ? 1 : (pressed & ShoulderTaps.LeftShoulder) != 0 ? -1 : 0;
        if (step == 0 || row is not { } at || partyCount is not { } count || count <= 0)
        {
            return null;
        }
        waiting = false;
        row = ((at + step) % count + count) % count;
        return row;
    }

    private void SayRow(int at, bool heading) => Say(party.NameAt(at), party.MemberAt(at), heading);

    private void Say(string? name, PartyMember? member, bool heading)
    {
        string?[] parts = [heading ? "Status" : null, name, .. Values(member)];
        var line = string.Join(", ", parts.OfType<string>());
        if (line.Length > 0)
        {
            announcer.Announce(new Announcement(line, Interrupt: true) { Kind = SpeechKind.Navigation });
        }
    }

    private IEnumerable<string?> Values(PartyMember? member)
    {
        if (member is null)
        {
            yield break;
        }
        yield return member.Level is { } level ? string.Create(CultureInfo.InvariantCulture, $"level {level}") : null;
        string?[] names;
        lock (gate)
        {
            names = [.. statNames];
        }
        var stats = StatusStats.Shown(member, Equipment());
        for (var i = 0; i < names.Length && stats is not null && i < stats.Count; i++)
        {
            yield return names[i] is { } name ? string.Create(CultureInfo.InvariantCulture, $"{name} {stats[i]}") : null;
        }
        yield return ExpToNextOn() ? ExpToNextSays(member) : TotalExpSays(member);
        foreach (var condition in Conditions(member.Conditions))
        {
            yield return condition;
        }
    }

    private static string? TotalExpSays(PartyMember member) =>
        member.Exp is { } exp and >= 0 ? string.Create(CultureInfo.InvariantCulture, $"{exp} EXP") : null;

    // What the page draws below level 99; nothing when the table hasn't loaded or doesn't agree with the read.
    private string? ExpToNextSays(PartyMember member) => LevelExp()?.ToNext(member) is { } next
        ? string.Create(CultureInfo.InvariantCulture, $"{next} EXP to next level")
        : null;

    // Each condition bit set, by the game's name for it, or "condition n" by its id when the name isn't known.
    private IEnumerable<string> Conditions(int? bits)
    {
        var table = ConditionNames.Steam18330018;
        for (var i = 0; bits is { } set && i < table.Count; i++)
        {
            if ((set & table[i]) != 0)
            {
                yield return ConditionName(table[i]) ?? string.Create(CultureInfo.InvariantCulture, $"condition {i + 1}");
            }
        }
    }

    private static bool IsParty(string? screenClass) =>
        string.Equals(screenClass, PartyFocus.Party.ScreenClass, StringComparison.Ordinal);
}
