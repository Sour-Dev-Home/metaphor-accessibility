using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says why the camp Item screen refused a use and what a use changed (#158). A refusal is the buzzer, UI
/// sound <see cref="RefuseCue"/>, with no other sign: on the target list it says "Can't use" and the target's HP and
/// MP ("Can't use, 410 max HP, 12 MP"), facts the player can tell the reason from, since the refusal's own reason
/// (full HP, a revive on a member standing) isn't read; on the item list just "Can't use". A use is any other decide sound on the target list: every present
/// member's HP and MP is compared with what it was when the target list last settled, and only what changed is said
/// ("HP up 120 to 300", with the member's name first when it isn't the focused target or several changed). When
/// nothing has changed yet at the sound, the comparison waits for the next Item screen focus. Safe to call from any
/// game thread.</summary>
/// <remarks>Build 548ddc95… (Steam 18330018), from Debug message logs of three by-ear sessions
/// (docs/findings/camp-item-use-sounds-logged.md): A on a target the item can't help played UI sound 3 through
/// <c>UiSoundPlay</c> and nothing else; a use played sound 1 then sound 30; the item list's A on an item it can't use
/// there played sound 3. That every refusal plays sound 3, and that the HP has changed by the use's sounds, is
/// <c>[NEEDS VERIFICATION]</c> by ear. HP and MP come from the party's units as the Party screen reads them
/// (docs/findings/menu-values-party-unit-static.md); the maximum HP is known only once a battle has shown it.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ItemTargetVitals)]
public sealed class ItemUseSpeech : IScreenObserver, IGameCueObserver
{
    /// <summary>The UI sound of a cursor move.</summary>
    public const int MoveCue = 0;

    /// <summary>The UI sound of a back press.</summary>
    public const int CancelCue = 2;

    /// <summary>The buzzer: the UI sound of a refused press.</summary>
    public const int RefuseCue = 3;

    // Units run 1 to 19 (docs/findings/battle-party-units-static.md); Gallica's, 11, holds placeholders (ItemFocus).
    private const int FirstUnit = 1;
    private const int LastUnit = 19;
    private const int GallicaUnit = 11;

    private readonly IAnnouncer announcer;
    private readonly IBattleParty party;
    private readonly Func<int?> targetUnit;
    private readonly Func<int, string?> unitName;
    private readonly Lock gate = new();
    private string? screenClass;
    private Dictionary<int, PartyMember>? before;
    private bool pending;

    /// <summary>Speaks through <paramref name="announcer"/> from the units <paramref name="party"/> reads,
    /// <paramref name="targetUnit"/> being the target list's focused unit (<see cref="ItemFocus.TargetUnit"/>) and
    /// <paramref name="unitName"/> the name unit <c>n</c> goes by, or null.</summary>
    public ItemUseSpeech(IAnnouncer announcer, IBattleParty party, Func<int?> targetUnit, Func<int, string?> unitName)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(targetUnit);
        ArgumentNullException.ThrowIfNull(unitName);
        this.announcer = announcer;
        this.party = party;
        this.targetUnit = targetUnit;
        this.unitName = unitName;
    }

    /// <summary>Whether it speaks: the Item screen and its target values both on. On when not given.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>Keeps which screen has the cursor; on the target list, takes the party's HP and MP after saying a use's
    /// result the sounds didn't catch. Observe it after <see cref="ItemFocus"/>, which finds the target's unit.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        string? result = null;
        lock (gate)
        {
            // The menus closing tell only Left (MenuScreens.MenusRead), so a Left of the screen held forgets it, and a
            // later buzzer in the field isn't taken for the Item screen's.
            if (change.Change == ScreenChange.Left || !On())
            {
                screenClass = change.ScreenClass == screenClass ? null : screenClass;
                before = null;
                pending = false;
                return;
            }
            screenClass = change.ScreenClass;
            if (pending && (change.Screen == ItemFocus.Target || change.Screen == ItemFocus.List))
            {
                result = Compared();
            }
            pending = false;
            before = change.Screen == ItemFocus.Target ? Read() : null;
        }
        Say(result, interrupt: false);
    }

    /// <summary>A refusal's reason on the buzzer, or a use's result on another decide sound.</summary>
    public void Played(int cue)
    {
        string? line = null;
        var refused = cue == RefuseCue;
        lock (gate)
        {
            if (screenClass == ItemFocus.List.ScreenClass && refused)
            {
                line = "Can't use";
            }
            else if (screenClass == ItemFocus.Target.ScreenClass && refused)
            {
                line = Refusal();
            }
            else if (screenClass == ItemFocus.Target.ScreenClass && cue is not (MoveCue or CancelCue) && before is not null)
            {
                line = Compared();
                pending = line is null;
            }
        }
        Say(line, interrupt: refused);
    }

    private void Say(string? line, bool interrupt)
    {
        if (line is not null)
        {
            announcer.Announce(new Announcement(line, Interrupt: interrupt));
        }
    }

    // "Can't use" and the target's HP and MP, or "Can't use" alone when its unit isn't known. Call under gate.
    private string Refusal()
    {
        if (targetUnit() is not { } unit || unit == GallicaUnit || party.Member(unit) is not { } member)
        {
            return "Can't use";
        }
        var mp = member.Mp is { } known ? string.Create(CultureInfo.InvariantCulture, $", {known} MP") : "";
        return $"Can't use, {HpWording.Of(member.Hp, member.HpMax)} HP{mp}";
    }

    // What changed since the HP and MP were last taken, or null for nothing; takes them again. Call under gate.
    private string? Compared()
    {
        var was = before;
        var now = Read();
        before = now;
        if (was is null)
        {
            return null;
        }
        List<(int Unit, string Change)> changed = [];
        foreach (var (unit, after) in now)
        {
            if (was.TryGetValue(unit, out var old) && Change(old, after) is { } change)
            {
                changed.Add((unit, change));
            }
        }
        if (changed.Count == 0)
        {
            return null;
        }
        if (changed is [var only] && only.Unit == targetUnit())
        {
            return only.Change;
        }
        return string.Join(". ", changed.Select(one => unitName(one.Unit) is { Length: > 0 } name ? $"{name}, {one.Change}" : one.Change));
    }

    // "HP up 120 to 300 of 410, MP up 20 to 60", each part only when it changed; null when neither did.
    private static string? Change(PartyMember was, PartyMember now)
    {
        var hp = was.Hp == now.Hp ? null
            : $"HP {Direction(now.Hp - was.Hp)} to {HpWording.Of(now.Hp, now.HpMax)}";
        var mp = was.Mp is { } oldMp && now.Mp is { } newMp && oldMp != newMp
            ? string.Create(CultureInfo.InvariantCulture, $"MP {Direction(newMp - oldMp)} to {newMp}")
            : null;
        return hp is null ? mp : mp is null ? hp : $"{hp}, {mp}";
    }

    private static string Direction(int by) =>
        string.Create(CultureInfo.InvariantCulture, $"{(by > 0 ? "up" : "down")} {Math.Abs(by)}");

    private Dictionary<int, PartyMember> Read()
    {
        Dictionary<int, PartyMember> members = [];
        for (var unit = FirstUnit; unit <= LastUnit; unit++)
        {
            if (unit != GallicaUnit && party.Member(unit) is { Flags: { } flags } member
                && (flags & EquipmentWearers.PresentBit) != 0)
            {
                members[unit] = member;
            }
        }
        return members;
    }
}
