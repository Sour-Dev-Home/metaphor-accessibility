namespace Metaphor.GuidanceDemo.Web.Tests;

internal static class Repository
{
    /// <summary>The repository's root: the first folder above the tests holding <c>Metaphor.slnx</c>.</summary>
    internal static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("No Metaphor.slnx above the test folder");
        }
        return folder.FullName;
    }
}
