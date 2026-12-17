using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Akademeia's three skill inheritance screens (#2124), each naming itself as it opens, each move
/// cutting off the last: who inherits ("Inherit skills, Strohl, 2 of 4"); the archetype's skills, then the slots
/// ("Skill slot, empty, slot 1 of 4"); and the skill to inherit with its MAG cost ("Skill to inherit, Skill, 500 MAG,
/// 1 of 12"), "not enough MAG" when the party is short, or "already on this archetype". A part that isn't known is left
/// out, and a value that doesn't fit the game's tables leaves the position alone. Safe to call from several threads.
/// </summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the rows are read where <see cref="SkillInherit"/> says. No
/// session has logged the screens, so the rows, and that the cost is the table's, are <c>[NEEDS VERIFICATION]</c>: the
/// feature is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.SkillInheritance)]
public sealed class SkillInheritFocus : IScreenObserver
{
    /// <summary>What an empty slot says.</summary>
    public const string EmptySlot = "empty";

    /// <summary>What a skill the archetype has already says.</summary>
    public const string Held = "already on this archetype";

    /// <summary>What a skill the party can't pay for says after its cost.</summary>
    public const string NotEnough = "not enough MAG";

    /// <summary>The member pick.</summary>
    public static Screen Characters { get; } = new("Inherit skills", SkillInherit.Characters.ScreenClass);

    /// <summary>The slot pick.</summary>
    public static Screen Slots { get; } = new("Skill slot", SkillInherit.SlotClass);

    /// <summary>The skill pick.</summary>
    public static Screen Skills { get; } = new("Skill to inherit", SkillInherit.SkillClass);

    /// <summary>The three.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [Characters, Slots, Skills];

    private readonly IAnnouncer announcer;

    public SkillInheritFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>The protagonist's typed name, or null.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>A member's name by character ID, or null.</summary>
    public Func<int, string?>? MemberName { get; init; }

    /// <summary>A skill's name by its ID, or null when it has none or isn't known yet.</summary>
    public Func<int, string?>? SkillName { get; init; }

    /// <summary>The inheritance costs, or null until they load.</summary>
    public Func<SkillInheritCosts?>? Costs { get; init; }

    /// <summary>The party's MAG, or null.</summary>
    public Func<int?>? Mag { get; init; }

    /// <summary>Speaks the focus when one of the screens is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen is not { } screen || !Screens.Contains(screen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        var row = screen == Characters ? change.Positioned(Member(change.RowId))
            : screen == Slots ? Slot(change)
            : Skill(change);
        var heading = change.Change == ScreenChange.Entered ? $"{screen.Name}, " : "";
        announcer.Announce(new Announcement(heading + row, Interrupt: true));
    }

    private string? Member(int? id) => id is not { } character ? null
        : character == EquipSwapMembers.Protagonist ? ProtagonistName?.Invoke() : MemberName?.Invoke(character);

    // A row of the archetype's own skills by its place in the whole list, a slot by its place among the slots.
    private string Slot(ScreenEvent change)
    {
        var name = change.RowId is SkillInherit.NoSkill or 0 ? EmptySlot
            : change.RowId is { } skill ? SkillName?.Invoke(skill) : null;
        if (change.Total is not { } total || change.Index < SkillInherit.OwnSkillRows)
        {
            return change.Positioned(name);
        }
        var slot = change.Index - SkillInherit.OwnSkillRows + 1;
        var position = change.SayPositions
            ? string.Create(CultureInfo.InvariantCulture, $"slot {slot} of {total - SkillInherit.OwnSkillRows}")
            : string.Create(CultureInfo.InvariantCulture, $"slot {slot}");
        return SpeechJoin.Parts([name, position]);
    }

    // Every skill listed is in the cost table (0x3d4600 drops the rest), so one that isn't was misread.
    private string Skill(ScreenEvent change)
    {
        var costs = Costs?.Invoke();
        if (change.RowId is not { } skill || (costs is not null && costs.CostOf(skill) is null))
        {
            return change.Position();
        }
        var name = SkillName?.Invoke(skill);
        if (change.RowItemId == 1)
        {
            return change.Positioned(name, Held);
        }
        return costs?.CostOf(skill) is { } cost and > 0
            ? change.Positioned(name, string.Create(CultureInfo.InvariantCulture, $"{cost} MAG"),
                Mag?.Invoke() is { } mag && mag < cost ? NotEnough : null)
            : change.Positioned(name);
    }
}
