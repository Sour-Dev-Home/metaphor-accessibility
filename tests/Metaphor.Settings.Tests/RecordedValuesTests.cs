using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Metaphor.Composition;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;
using Metaphor.Replay;

namespace Metaphor.Settings.Tests;

/// <summary>Every value a recording writes (#1872, ADR 0035), a read's value or a port call's argument, reads back
/// whole: System.Text.Json writes only public members and builds a value through one constructor, so a type that keeps
/// its state in private fields, or has no constructor it can use, is written as <c>{}</c> or can't be read back, and a
/// replay stops on it (a battle unit's buffs did, in every battle of the 2026-12-09 recordings).</summary>
[Trait("Category", "Unit")]
public sealed class RecordedValuesTests
{
    // The read seam's members that aren't game state (RecordedReadsTests.NotReads), and a port's delegates and views,
    // which aren't written as values.
    private static readonly string[] NotReads =
        [nameof(GameReads.OpenArchive), nameof(GameReads.PadMotors), nameof(GameReads.Background)];

    // The payloads a replay raises: each hook event RecordedEvents hears (its Observe methods), and the pad's sticks.
    private static IEnumerable<Type> Raised() =>
        typeof(RecordedEvents).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.Name == nameof(RecordedEvents.Observe))
            .Select(method => method.GetParameters()[0].ParameterType).Append(typeof(PadSticks));

    [Fact]
    public void EachHookEventsPayloadIsChecked()
    {
        Assert.Superset(
            new HashSet<Type> { typeof(CursorInput), typeof(LevelUpPoints), typeof(SettingValues), typeof(LineShown),
                typeof(FieldView), typeof(FieldUnit), typeof(ArchetypeTreeNode), typeof(TravelMapPlace) },
            Reachable().ToHashSet());
    }

    [Fact]
    public void EveryValueARecordingWritesKeepsItsStateInPublicMembersItCanBeBuiltFrom()
    {
        var problems = Reachable().SelectMany(Problems).Distinct().Order(StringComparer.Ordinal).ToList();

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void AUnitsBuffsReadBackWhole()
    {
        var buffs = UnitBuffs.From([1, 0xfe, 0, 0, 2, 3, 0, 0])!;

        var back = RecordJson.Read<UnitBuffs>(RecordJson.Of(buffs)!)!;

        Assert.Equal(buffs.Says(), back.Says());
        Assert.Equal(["Attack up, 2 turns", "Defence down 2 levels, 3 turns"], back.Says());
    }

    // Both fields of a cursor's input: an F8 recording past a level-up stopped its replay there (#2008).
    [Fact]
    public void ACursorsLevelUpPointsAndSettingValuesReadBackWhole()
    {
        var points = new byte[LevelUpPoints.Length];
        points[0] = 3;
        points[0x45] = 1;
        points[0x50] = points[0x78] = LevelUpPoints.Stats;
        for (var stat = 0; stat < LevelUpPoints.Stats; stat++)
        {
            points[0x58 + (4 * stat)] = (byte)stat;
            points[0x80 + (4 * stat)] = (byte)(10 + stat);
        }
        points[0xb0] = 2;
        var copy = new byte[0x10 + (4 * SettingValues.Count)];
        copy[0x8] = SettingValues.Count;
        copy[0x10] = 7;
        var input = new CursorInput(
            1, 2, 1, 1, 0, 0, 0x47, Values: SettingValues.Of(copy)!, LevelUp: LevelUpPoints.Of(points)!);

        var back = RecordJson.Read<CursorInput>(RecordJson.Of(input)!)!;

        Assert.Equal(input, back);
        Assert.Equal(14, back.LevelUp!.Value(4));
        Assert.Equal(4, back.LevelUp.Added(4));
        Assert.Equal(2, back.LevelUp.PointsLeft);
        Assert.Equal(7, back.Values!.Value(0));
    }

    // The members whose type has no value for unread, in the recordings there are. A replay of a recording without one
    // of them can't go on from that value, so a member added later must not join this list (#2100).
    private static readonly string Always = Path.Combine(SettingsSnapshotTests.RepositoryRoot(), "tests", "Metaphor.Settings.Tests", "RecordedMembers.txt");

    [Fact]
    public void AMemberAddedToARecordedTypeHasAValueForUnread()
    {
        var always = File.ReadAllLines(Always).Where(line => line.Length > 0 && line[0] != '#').ToHashSet(StringComparer.Ordinal);

        var added = Reachable().SelectMany(LackedMembers.Of).Where(member => !member.HasUnread).Select(member => member.Name)
            .Where(member => !always.Contains(member)).Distinct().Order(StringComparer.Ordinal).ToList();

        Assert.True(added.Count == 0,
            "A recording made before this member was added can't be replayed past it. Make it nullable, or give its "
            + "constructor parameter the default it has when unread (ADR 0035):" + Environment.NewLine
            + string.Join(Environment.NewLine, added));
    }

    // The types a recording writes: each hook event's payload, each game read's value and each port call's arguments, and every type they hold.
    private static IEnumerable<Type> Reachable()
    {
        List<Type> roots = [.. Raised()];
        foreach (var property in typeof(GameReads).GetProperties().Where(property => !NotReads.Contains(property.Name)))
        {
            roots.AddRange(Values(property.PropertyType));
        }
        roots.AddRange(new[] { typeof(IArchetypeTreeView), typeof(ITravelMapView) }.SelectMany(Values));
        foreach (var property in typeof(ModPorts).GetProperties())
        {
            roots.AddRange(Methods(property.PropertyType).SelectMany(method => method.GetParameters())
                .Select(parameter => parameter.ParameterType)
                .Where(type => !typeof(Delegate).IsAssignableFrom(type) && !type.IsByRefLike && !type.IsInterface));
        }
        HashSet<Type> seen = [];
        var queue = new Queue<Type>(roots);
        while (queue.TryDequeue(out var type))
        {
            if (!seen.Add(type))
            {
                continue;
            }
            foreach (var inner in Held(type))
            {
                queue.Enqueue(inner);
            }
        }
        return seen.Where(Checked);
    }

    // What a read member hands back: a delegate's result, or each interface member's.
    private static IEnumerable<Type> Values(Type type)
    {
        if (typeof(Delegate).IsAssignableFrom(type))
        {
            // The field's reads come from a delegate that makes them (#2100).
            var made = type.GetMethod("Invoke")!.ReturnType;
            return made.Namespace?.StartsWith("Metaphor.", StringComparison.Ordinal) == true && made.IsInterface ? Values(made) : [made];
        }
        if (type.IsInterface)
        {
            return Methods(type).Select(method => method.ReturnType);
        }
        // A class of reads (MissionRows): its public methods' results.
        return type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName).Select(method => method.ReturnType);
    }

    private static IEnumerable<MethodInfo> Methods(Type face) =>
        face.GetMethods().Concat(face.GetInterfaces().SelectMany(inner => inner.GetMethods()));

    // The types a value holds: its generic arguments, its elements and its public members' types.
    private static IEnumerable<Type> Held(Type type)
    {
        if (type.IsArray)
        {
            return [type.GetElementType()!];
        }
        IEnumerable<Type> held = type.IsGenericType ? type.GetGenericArguments() : [];
        if (Checked(type))
        {
            held = held.Concat(type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(property => property.GetIndexParameters().Length == 0).Select(property => property.PropertyType))
                .Concat(type.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(field => field.FieldType));
        }
        return held;
    }

    // A type of the mod's own, which the serializer writes member by member.
    private static bool Checked(Type type) =>
        type.Namespace?.StartsWith("Metaphor.", StringComparison.Ordinal) == true && !type.IsEnum && !type.IsInterface
        && !typeof(Delegate).IsAssignableFrom(type) && !type.IsByRefLike;

    private static IEnumerable<string> Problems(Type type)
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        foreach (var field in type.GetFields(Instance).Where(field => !field.IsDefined(typeof(CompilerGeneratedAttribute))
            && !field.Name.StartsWith('<')))
        {
            yield return $"{type.FullName} keeps {field.Name} in a private field, which a recording doesn't write";
        }
        var constructors = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var usable = type.IsValueType
            || constructors.Any(constructor => constructor.IsDefined(typeof(JsonConstructorAttribute)))
            || constructors.Where(constructor => constructor.IsPublic) is var open
                && (open.Count() == 1 || open.Any(constructor => constructor.GetParameters().Length == 0));
        if (!usable)
        {
            yield return $"{type.FullName} has no constructor a recording can build it from";
        }
    }
}
