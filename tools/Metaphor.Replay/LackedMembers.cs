using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>A member of a recorded type: its <paramref name="Name"/> as <c>Type.Member</c>, and whether the type says what
/// it holds when it wasn't read (<paramref name="HasUnread"/>): null, or the default its constructor gives it.</summary>
public readonly record struct RecordedMember(string Name, bool HasUnread);

/// <summary>The members a recorded value lacks because they were added to its type after the recording was made (#2100).
/// System.Text.Json leaves such a member at its default without a word, which a replay must not do.</summary>
public static class LackedMembers
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<Type, Shape> Shapes = [];

    /// <summary>The members <paramref name="type"/> is read back from: a computed one isn't among them.</summary>
    public static IReadOnlyList<RecordedMember> Of(Type type) => [.. ShapeOf(type).Members.Select(member => member.Member)];

    /// <summary>Each member the recorded <paramref name="json"/>, a <paramref name="type"/>, lacks anywhere in it, once.
    /// </summary>
    public static IReadOnlyList<RecordedMember> In(Type type, string json)
    {
        using var document = JsonDocument.Parse(json);
        HashSet<RecordedMember> lacked = [];
        Find(type, document.RootElement, lacked);
        return [.. lacked];
    }

    private static void Find(Type type, JsonElement value, HashSet<RecordedMember> lacked)
    {
        var shape = ShapeOf(type);
        if (value.ValueKind == JsonValueKind.Array && shape.Element is { } element)
        {
            foreach (var item in value.EnumerateArray())
            {
                Find(element, item, lacked);
            }
        }
        else if (value.ValueKind == JsonValueKind.Object && shape.Element is { } held)
        {
            // A dictionary: its keys are data, not members.
            foreach (var item in value.EnumerateObject())
            {
                Find(held, item.Value, lacked);
            }
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var (key, inner, member) in shape.Members)
            {
                if (value.TryGetProperty(key, out var there))
                {
                    Find(inner, there, lacked);
                }
                else
                {
                    lacked.Add(member);
                }
            }
        }
    }

    private static Shape ShapeOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        lock (Gate)
        {
            if (!Shapes.TryGetValue(type, out var shape))
            {
                RecordJson.Options.MakeReadOnly(populateMissingResolver: true);
                var info = RecordJson.Options.GetTypeInfo(type);
                shape = new(
                    info.Kind is JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary ? Held(type) : null,
                    info.Kind != JsonTypeInfoKind.Object ? [] : [.. info.Properties
                        .Where(property => property.Set is not null || property.AssociatedParameter is not null)
                        .Select(property => (property.Name, property.PropertyType,
                            new RecordedMember($"{type.Name}.{property.Name}", HasUnread(type, property))))]);
                Shapes[type] = shape;
            }
            return shape;
        }
    }

    // What a list holds, or a dictionary's values.
    private static Type? Held(Type type) => type.IsArray ? type.GetElementType()
        : type.GetInterfaces().Append(type)
            .FirstOrDefault(face => face.IsGenericType && face.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            ?.GetGenericArguments()[0] is { } item
            ? item.IsGenericType && item.GetGenericTypeDefinition() == typeof(KeyValuePair<,>) ? item.GetGenericArguments()[1] : item
            : null;

    private static bool HasUnread(Type type, JsonPropertyInfo property)
    {
        if (property.AssociatedParameter is { } parameter)
        {
            return parameter.HasDefaultValue || parameter.IsNullable;
        }
        if (Nullable.GetUnderlyingType(property.PropertyType) is not null
            || (!property.PropertyType.IsValueType && property.IsSetNullable))
        {
            return true;
        }
        // A record struct is built empty and then set, so its constructor's default is what a lacked member gets only
        // when that is the empty value.
        return type.GetConstructors().SelectMany(constructor => constructor.GetParameters()).Any(given =>
            given.Name == property.Name && given.HasDefaultValue && IsEmpty(given));
    }

    private static bool IsEmpty(ParameterInfo given) => given.DefaultValue is null
        || (given.ParameterType.IsValueType && given.DefaultValue.Equals(Activator.CreateInstance(given.ParameterType)));

    private sealed record Shape(Type? Element, IReadOnlyList<(string Key, Type Type, RecordedMember Member)> Members);
}
