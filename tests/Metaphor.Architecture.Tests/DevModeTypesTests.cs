namespace Metaphor.Architecture.Tests;

/// <summary>One build, with every debug feature behind dev mode (ADR 0034): the dev-mode types, the only callers of the
/// debug-only types, are each made only where dev mode is read, and <c>src/</c> has no <c>#if DEBUG</c>.</summary>
[Trait("Category", "Unit")]
public sealed class DevModeTypesTests
{
    // #1975: the text pane hook reads the text where the element keeps it; the probe took pointer bytes for text.
    [Fact]
    public void TheTextPaneHookReadsThePanesTextAndNeverProbesForIt()
    {
        const string hook = "Metaphor.Hooks.TextPaneDrawListener::";
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Contains(hook + "Observe", Rules.CallersOf(hookLayer, "Metaphor.Core.PaneText", "Read"));
        Assert.DoesNotContain(
            Rules.CallersOf(hookLayer, "Metaphor.Core.TextProbe", "FirstString"),
            caller => caller.StartsWith(hook, StringComparison.Ordinal));
    }

    private const string Core =
        """
        namespace Metaphor.Core
        {
            public sealed class DevMode { public bool IsOn => false; }
            public static class CaptureLines { public static string Locks(string locks) => locks; }
        }
        """;

    [Fact]
    public void ACaptureMadeWhereDevModeIsReadPasses() =>
        Assert.Empty(Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core +
            """
            namespace Metaphor.Hooks
            {
                public sealed class PadCapture
                {
                    private PadCapture() { }
                    public static PadCapture? For(Metaphor.Core.DevMode mode) => mode.IsOn ? new PadCapture() : null;
                    public string Line() => Metaphor.Core.CaptureLines.Locks("x");
                }
            }
            """)));

    // The guard removed: made whatever dev mode says.
    [Fact]
    public void ACaptureMadeWithoutReadingDevModeIsAViolation() =>
        Assert.Contains(
            Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core +
                """
                namespace Metaphor.Hooks
                {
                    public sealed class PadCapture
                    {
                        private PadCapture() { }
                        public static PadCapture For(Metaphor.Core.DevMode mode) => new PadCapture();
                    }
                }
                """)),
            v => v.Contains("PadCapture::For(Metaphor.Core.DevMode) makes dev-mode type", StringComparison.Ordinal));

    // A static method needs no instance, so it is a way around the guard unless it reads dev mode itself.
    [Fact]
    public void AStaticDevOnlyCallWithoutReadingDevModeIsAViolation() =>
        Assert.Contains(
            Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core +
                """
                namespace Metaphor.Hooks
                {
                    public static class PadCapture
                    {
                        public static string Line() => Metaphor.Core.CaptureLines.Locks("x");
                    }
                }
                """)),
            v => v.Contains("PadCapture::Line() calls a debug-only type", StringComparison.Ordinal));

    // An overload that doesn't read dev mode is caught, though another of its name does.
    [Fact]
    public void AnOverloadMakingACaptureWithoutReadingDevModeIsAViolation() =>
        Assert.Contains(
            Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core +
                """
                namespace Metaphor.Hooks
                {
                    public sealed class PadCapture
                    {
                        private PadCapture() { }
                        public static PadCapture? For(Metaphor.Core.DevMode mode) => mode.IsOn ? new PadCapture() : null;
                        public static PadCapture For(int ignored) => new PadCapture();
                    }
                }
                """)),
            v => v.Contains("PadCapture::For(System.Int32) makes dev-mode type", StringComparison.Ordinal));

    // A lambda compiles to a method of a nested type, which needs no capture to run.
    [Fact]
    public void ADevOnlyCallInALambdaOfAStaticMethodIsAViolation() =>
        Assert.NotEmpty(Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core +
            """
            namespace Metaphor.Hooks
            {
                public static class PadCapture
                {
                    public static string Leak() => Run(() => Metaphor.Core.CaptureLines.Locks("x"));
                    private static string Run(System.Func<string> line) => line();
                }
            }
            """)));

    private const string DevOnlyHook =
        """
        namespace Metaphor.Hooks
        {
            public sealed class GameHookAttribute : System.Attribute { public bool DevOnly { get; init; } }
            [GameHook(DevOnly = true)]
            public sealed class TextPaneDrawListener
            {
                public string Line() => Metaphor.Core.CaptureLines.Locks("x");
            }
        }
        """;

    // A development-only hook is made by the loader, by reflection, only in dev mode (HookOptInTests).
    [Fact]
    public void ADevelopmentOnlyHookPasses() =>
        Assert.Empty(Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core + DevOnlyHook)));

    [Fact]
    public void ADevelopmentOnlyHookMadeOutsideTheLoaderIsAViolation() =>
        Assert.Contains(
            Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core + DevOnlyHook +
                "public static class C { public static object M() => new Metaphor.Hooks.TextPaneDrawListener(); }")),
            v => v.Contains("C::M() makes development-only hook", StringComparison.Ordinal));

    [Fact]
    public void AHookNotMarkedDevelopmentOnlyIsHeldToTheRule() =>
        Assert.NotEmpty(Rules.DevModeTypesMadeOnlyInDevMode(Plant.CompileRelease(Rules.HookLayer, Core +
            """
            namespace Metaphor.Hooks
            {
                public sealed class GameHookAttribute : System.Attribute { public bool DevOnly { get; init; } }
                [GameHook]
                public sealed class TextPaneDrawListener { }
                public static class Loader { public static object Make() => new TextPaneDrawListener(); }
            }
            """)));

    [Fact]
    public void TheHookLayersDevModeTypesAreMadeOnlyInDevMode()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.All(Rules.DevModeTypes, type => Assert.NotNull(hookLayer.MainModule.GetType(type)));
        Assert.Empty(Rules.DevModeTypesMadeOnlyInDevMode(hookLayer));
    }

    [Theory]
    [InlineData("#if DEBUG\n", 1)]
    [InlineData("x\n  #if !DEBUG\n", 2)]
    [InlineData("#elif DEBUG && X\n", 1)]
    [InlineData("# if (DEBUG)\n", 1)]
    [InlineData("#if RELEASE\n// #if DEBUG in a comment\nvar debug = \"#if DEBUG\";\n", 0)]
    public void DebugDirectivesAreFound(string source, int expected) =>
        Assert.Equal(expected == 0 ? [] : [expected], Rules.DebugSymbolLines(source));

    [Fact]
    public void TheModsSourceHasNoDebugSymbol()
    {
        var src = Path.Combine(ScannedTests.RepositoryRoot(), "src");
        var found = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(Path.GetRelativePath(src, path)))
            .SelectMany(path => Rules.DebugSymbolLines(File.ReadAllText(path))
                .Select(line => $"{Path.GetRelativePath(src, path)}:{line}"))
            .ToList();

        Assert.Empty(found);
    }

    private static bool IsBuildOutput(string relative) =>
        relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => part is "bin" or "obj");
}
