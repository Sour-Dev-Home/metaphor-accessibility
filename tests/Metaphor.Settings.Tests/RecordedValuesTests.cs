using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Metaphor.Composition;
using Metaphor.Core.Battle;
using Metaphor.Core.Recording;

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

    // The types a recording writes: each game read's value and each port call's arguments, and every type they hold.
    private static IEnumerable<Type> Reachable()
    {
        List<Type> roots = [];
        foreach (var property in typeof(GameReads).GetProperties().Where(property => !NotReads.Contains(property.Name)))
        {
            roots.AddRange(Values(property.PropertyType));
        }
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
            return [type.GetMethod("Invoke")!.ReturnType];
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
