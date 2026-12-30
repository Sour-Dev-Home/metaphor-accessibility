using System.Collections.Concurrent;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field;

/// <summary>The field reads with each nameless person and door called by the label the game's own tables name it by
/// (#687, <see cref="FieldUnit.NameKey"/>): a person by their <c>NpcName.msg</c> name, only while
/// <see cref="ExamineFeature.PeopleNames"/> is on, and a door as "Door to" its <c>AccessPointName.msg</c> or
/// <c>MapName.msg</c> place, only while <see cref="ExamineFeature.DoorNames"/> is on, on game build 548ddc95… (Steam build
/// 18330018; docs/findings/field-people-and-door-labels-static.md). A person or door with no label stays "Person" or
/// "Door", and the names table, applied later by each feature, still wins. Testing until a by-ear session confirms the
/// reads in memory.</summary>
/// <param name="inner">The reads to name.</param>
/// <param name="find">The compiled message whose label has a hash, or null when none has.</param>
/// <param name="clean">Turns a message's text into words.</param>
/// <param name="people">Whether people are named, read on each read.</param>
/// <param name="doors">Whether doors are named, read on each read.</param>
public sealed class GameNamesGate(
    IFieldReads inner, Func<string, GameMessage?> find, Func<string, string> clean, Func<bool> people, Func<bool> doors)
    : IFieldReads
{
    // NpcName.msg's labels all start so (CharaName_NPC_, CharaName_Npc_ and one other on build 548ddc95…), as do
    // CharaName.msg's.
    private const string PersonLabel = "CharaName_";
    private static readonly string[] DoorLabels = ["AccessPointName_", "MapName_"];

    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read() is { } view ? Name(view) : null;

    public FieldView? ReadArea() => inner.ReadArea() is { } view ? Name(view) : null;

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    /// <summary>What a person with <paramref name="message"/> is called: its first line, cleaned, when its label is an
    /// <c>NpcName.msg</c> or <c>CharaName.msg</c> one; null for none, an empty line and other labels.</summary>
    public static string? PersonWords(GameMessage? message, Func<string, string> clean) =>
        FirstLine(message, clean, PersonLabel);

    /// <summary>What a door with <paramref name="message"/> is called: "Door to" its first line, cleaned, or the line
    /// alone when it already ends in "door"; null for none, an empty line and labels that aren't a place's.</summary>
    public static string? DoorWords(GameMessage? message, Func<string, string> clean)
    {
        var line = FirstLine(message, clean, DoorLabels);
        return line is null ? null
            : line.EndsWith("door", StringComparison.OrdinalIgnoreCase) ? line
            : "Door to " + line;
    }

    private static string? FirstLine(GameMessage? message, Func<string, string> clean, params string[] prefixes)
    {
        ArgumentNullException.ThrowIfNull(clean);
        if (message is null || !prefixes.Any(prefix => message.Label.StartsWith(prefix, StringComparison.Ordinal)))
        {
            return null;
        }
        var line = clean(message.Text).Split('\n', 2)[0].Trim();
        return line.Length > 0 ? line : null;
    }

    private FieldView Name(FieldView view)
    {
        if (!view.Units.Any(unit => unit.Name is null && unit.NameKey is not null))
        {
            return view;
        }
        var namePeople = people();
        var nameDoors = doors();
        if (!namePeople && !nameDoors)
        {
            return view;
        }
        return view with
        {
            Units = [.. view.Units.Select(unit => unit.Name is null && unit.NameKey is { } key && (unit.Says switch
            {
                NearbyKind.Person when namePeople => Word(key, PersonWords),
                NearbyKind.Door when nameDoors => Word(key, DoorWords),
                _ => null,
            }) is { } name ? unit with { Name = name } : unit)],
        };
    }

    // A label's words, kept once found so a read after the first cleans nothing; a label not yet compiled is asked again.
    private string? Word(string key, Func<GameMessage?, Func<string, string>, string?> words)
    {
        if (found.TryGetValue(key, out var known))
        {
            return known;
        }
        var name = words(find(key), clean);
        if (name is not null)
        {
            found[key] = name;
        }
        return name;
    }

    private readonly ConcurrentDictionary<string, string> found = new(StringComparer.Ordinal);
}
