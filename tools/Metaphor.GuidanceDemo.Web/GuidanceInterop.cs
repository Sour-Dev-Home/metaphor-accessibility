using Microsoft.JSInterop;

namespace Metaphor.GuidanceDemo.Web;

/// <summary>What the page calls (#2408), through Blazor's JS interop:
/// <c>DotNet.invokeMethodAsync('Metaphor.GuidanceDemo.Web', 'Tick', ...)</c>. Each method forwards to one
/// <see cref="GuidanceApi"/> and returns its JSON unchanged; README.md lists the calls. One level at a time: the
/// browser runs .NET on one thread, and the page is one visitor.</summary>
public static class GuidanceInterop
{
    private static readonly GuidanceApi Api = new();

    /// <summary>The made-up example level, <c>tools/Metaphor.GuidanceDemo/levels/courtyard.json</c>, as its text: the
    /// page loads it with <see cref="Load"/> and walks on its floors.</summary>
    [JSInvokable]
    public static string ExampleLevel()
    {
        using var stream = typeof(GuidanceInterop).Assembly.GetManifestResourceStream("courtyard.json")
            ?? throw new InvalidOperationException("the example level is not built in");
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
