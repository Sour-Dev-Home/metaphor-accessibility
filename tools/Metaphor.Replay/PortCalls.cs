using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Metaphor.Composition;
using Metaphor.Core.Recording;
using Metaphor.Features.Menus;

namespace Metaphor.Replay;

/// <summary>Raises a recorded port call (#1872, <see cref="RecordedPorts"/>) on the replay's own port: the entry's
/// name gives the port and method, <c>Port.&lt;port&gt;.&lt;method&gt;</c>, and its arguments are read by the method's
/// parameter types. A delegate the hooks hand in is the mod's output to the game, so the replay hands in one that does
/// nothing; one that would answer the mod is never made up.</summary>
public static class PortCalls
{
    /// <summary>Whether <paramref name="entry"/> is a port call.</summary>
    public static bool Is(RecordEntry entry) => entry.Name.StartsWith(RecordedPorts.Prefix, StringComparison.Ordinal);

    /// <summary>Calls the port <paramref name="entry"/> names on <paramref name="ports"/>; a view of game memory the call
    /// hands in is one that answers from <paramref name="reads"/> (<see cref="RecordedViews"/>).</summary>
    public static void Raise(ModPorts ports, RecordEntry entry, ReplayBoundary? reads = null)
    {
        ArgumentNullException.ThrowIfNull(ports);
        var name = entry.Name[RecordedPorts.Prefix.Length..];
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        var property = dot > 0 ? typeof(ModPorts).GetProperty(name[..dot]) : null;
        if (property is null)
        {
            throw new InvalidDataException($"a port call to {entry.Name}, which names no port");
        }
        var port = property.GetValue(ports)
            ?? throw new InvalidDataException($"a call to {entry.Name}, a port no module provided in this replay");
        using var document = JsonDocument.Parse(entry.Args ?? "[]");
        var args = document.RootElement.EnumerateArray().ToList();
        // A member taking the game's bytes (a save slot's row) is the hooks'; the recording wrote the read form.
        var boundary = reads ?? new ReplayBoundary();
        var named = Methods(property.PropertyType).Where(method =>
            method.Name == name[(dot + 1)..] && !method.GetParameters().Any(p => p.ParameterType.IsByRefLike)).ToList();
        var method = named.FirstOrDefault(method => Written(method) == args.Count);
        if (method is null)
        {
            // Made before the call had all its arguments (#2100): which one is new isn't known, so none is made up.
            throw named.Any(method => Written(method) > args.Count)
                ? boundary.Lacks($"{entry.Name} call (recorded with only {args.Count} arguments)")
                : new InvalidDataException($"a call to {entry.Name} with {args.Count} arguments, which it doesn't take");
        }
        var next = 0;
        var values = method.GetParameters().Select(parameter => IsDelegate(parameter)
            ? DoNothing(parameter.ParameterType)
            : IsView(parameter) ? View(parameter.ParameterType, reads, entry)
            : boundary.ReadBack(parameter.ParameterType, args[next++].GetRawText(), entry.Name + " call")).ToArray();
        try
        {
            method.Invoke(port, values);
        }
        catch (TargetInvocationException thrown) when (thrown.InnerException is { } inner)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(inner).Throw();
        }
    }

    // How many of a method's arguments a recording writes.
    private static int Written(MethodInfo method) => method.GetParameters().Count(parameter => !IsHandedIn(parameter));

    // An interface's methods, those of the interfaces it extends included.
    private static IEnumerable<MethodInfo> Methods(Type face) =>
        face.GetMethods().Concat(face.GetInterfaces().SelectMany(inner => inner.GetMethods()));

    private static bool IsDelegate(ParameterInfo parameter) => typeof(Delegate).IsAssignableFrom(parameter.ParameterType);

    private static bool IsView(ParameterInfo parameter) =>
        parameter.ParameterType == typeof(IArchetypeTreeView) || parameter.ParameterType == typeof(ITravelMapView);

    // Not written in the call's arguments: a delegate is the mod's output, a view's reads follow the call.
    private static bool IsHandedIn(ParameterInfo parameter) => IsDelegate(parameter) || IsView(parameter);

    private static object View(Type type, IReadBoundary? reads, RecordEntry entry)
    {
        if (reads is null)
        {
            throw new InvalidDataException($"a call to {entry.Name} hands in a view, and this replay has no reads for it");
        }
        return type == typeof(IArchetypeTreeView) ? RecordedViews.Tree(null, reads) : RecordedViews.Map(null, reads);
    }

    // A delegate of the given type that returns nothing and does nothing; one that returns a value would invent it.
    private static Delegate DoNothing(Type type)
    {
        var invoke = type.GetMethod("Invoke")!;
        if (invoke.ReturnType != typeof(void))
        {
            throw new InvalidDataException($"a port call hands in a {type.Name}, whose answers weren't recorded");
        }
        var parameters = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
        return Expression.Lambda(type, Expression.Empty(), parameters).Compile();
    }
}
