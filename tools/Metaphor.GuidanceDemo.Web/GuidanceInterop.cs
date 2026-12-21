using Microsoft.JSInterop;

namespace Metaphor.GuidanceDemo.Web;

/// <summary>What the page calls (#2408), through Blazor's JS interop:
/// <c>DotNet.invokeMethodAsync('Metaphor.GuidanceDemo.Web', 'Tick', ...)</c>. Each method forwards to one
/// <see cref="GuidanceApi"/> and returns its JSON unchanged; README.md lists the calls. One level at a time: the
/// browser runs .NET on one thread, and the page is one visitor.</summary>
public static class GuidanceInterop
{
    private static readonly GuidanceApi Api = new();

    /// <summary>The page's levels, in the picker's order: each one's name for <see cref="Level"/> and its title. The
    /// made-up courtyard, then the hero maps traced by <c>tools/Metaphor.FieldGeometry --demo-levels</c>.</summary>
    public static IReadOnlyList<(string Name, string Title)> Levels { get; } =
    [
        ("courtyard", "Courtyard"),
        ("cistern", "Cistern"),
        ("ships-deck", "Ship's deck"),
        ("jump-path", "Jump path"),
    ];

    /// <summary>The levels as the page's picker lists them: <c>[{"name", "title"}]</c>.</summary>
    [JSInvokable]
    public static string LevelList() => System.Text.Json.JsonSerializer.Serialize(
        Levels.Select(level => new Dictionary<string, string> { ["name"] = level.Name, ["title"] = level.Title }));

    /// <summary>The level <paramref name="name"/>, <c>tools/Metaphor.GuidanceDemo/levels/&lt;name&gt;.json</c>, as its
    /// text: the page loads it with <see cref="Load"/> and walks on its floors. <c>{"error"}</c> for a name not in
    /// <see cref="Levels"/>.</summary>
    [JSInvokable]
    public static string Level(string name)
    {
        if (!Levels.Any(level => level.Name == name))
        {
            return "{\"error\": \"no level of that name\"}";
        }
        using var stream = typeof(GuidanceInterop).Assembly.GetManifestResourceStream(name + ".json")
            ?? throw new InvalidOperationException($"level {name} is not built in");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>As <see cref="GuidanceApi.Load"/>.</summary>
    [JSInvokable]
    public static string Load(string levelJson) => Api.Load(levelJson);

    /// <summary>As <see cref="GuidanceApi.Plan"/>.</summary>
    [JSInvokable]
    public static string Plan(double x, double y, double z, string id) => Api.Plan(x, y, z, id);

    /// <summary>As <see cref="GuidanceApi.Guide"/>.</summary>
    [JSInvokable]
    public static string Guide(string id, double milliseconds) => Api.Guide(id, milliseconds);

    /// <summary>As <see cref="GuidanceApi.Tick"/>.</summary>
    [JSInvokable]
    public static string Tick(double milliseconds, double x, double y, double z, double heading) =>
        Api.Tick(milliseconds, x, y, z, heading);

    /// <summary>As <see cref="GuidanceApi.Stop"/>.</summary>
    [JSInvokable]
    public static string Stop(double milliseconds) => Api.Stop(milliseconds);
}
