using System.Diagnostics;
using System.Text.Json;

namespace Metaphor.GuidanceDemo.Web.Tests;

/// <summary>The browser app publishes (#2408): the static bundle a server serves, with the page, the Blazor runtime and
/// the guidance code. It doesn't show the bundle is free of game-derived data: Metaphor.Core and the field feature
/// embed theirs in their assemblies (README.md).</summary>
[Trait("Category", "Unit")]
public sealed class PublishTests
{
#if DEBUG
    private const string Configuration = "Debug";
#else
    private const string Configuration = "Release";
#endif

    // Publish writes into the project's own obj/ whatever -o says, so two at once (the repeat runner starts several
    // test processes) fail on each other's files: one at a time, across processes.
    private const string OnePublishAtATime = "Metaphor.GuidanceDemo.Web.Tests.Publish";

    [Fact]
    public void TheAppPublishesThePageAndTheRuntime()
    {
        var root = Repository.Root();
        var output = Directory.CreateTempSubdirectory("guidance-web-");
        try
        {
            Publish(Path.Combine(root, "tools", "Metaphor.GuidanceDemo.Web"), output.FullName);
            var site = Path.Combine(output.FullName, "wwwroot");

            foreach (var file in new[] { "index.html", "demo.js", "demo.css", "_framework/blazor.webassembly.js" })
            {
                Assert.True(File.Exists(Path.Combine(site, file)), $"{file} is not in the bundle");
            }
            using var boot = JsonDocument.Parse(File.ReadAllText(Path.Combine(site, "_framework", "blazor.boot.json")));
            Assert.Equal("Metaphor.GuidanceDemo.Web", boot.RootElement.GetProperty("mainAssemblyName").GetString());
            // The made-up level is built into the app (GuidanceInterop.ExampleLevel): no loose data file is served.
            var loose = Directory.GetFiles(site, "*.json", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(site, file).Replace('\\', '/'))
                .Where(file => !file.StartsWith("_framework/", StringComparison.Ordinal));
            Assert.Empty(loose);
        }
        finally
        {
            output.Delete(recursive: true);
        }
    }

    // `dotnet publish` on the build the tests run against, so the bundle is that build's. No MSBuild node or server
    // outlives it: a reused node inherits the output pipes and keeps them open, so reading them would never end.
    private static void Publish(string project, string output)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[]
                 {
                     "publish", project, "-c", Configuration, "--no-build", "-o", output, "-v", "q", "-nodeReuse:false",
                 })
        {
            start.ArgumentList.Add(argument);
        }
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        using var turn = new Mutex(false, OnePublishAtATime);
        try
        {
            Assert.True(turn.WaitOne(TimeSpan.FromMinutes(10)), "another publish held the project for 10 minutes");
        }
        catch (AbandonedMutexException)
        {
            // A test process that died mid-publish: the turn is ours now.
        }
        try
        {
            using var process = Process.Start(start)!;
            var standard = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(TimeSpan.FromMinutes(5)))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail("publish took over 5 minutes");
            }
            var said = Task.WhenAll(standard, error).Wait(TimeSpan.FromSeconds(30))
                ? standard.Result + error.Result
                : "(its output pipes stayed open)";
            Assert.True(process.ExitCode == 0, $"publish exited {process.ExitCode}: {said}");
        }
        finally
        {
            turn.ReleaseMutex();
        }
    }
}
