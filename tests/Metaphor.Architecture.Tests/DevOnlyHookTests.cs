using Mono.Cecil;

namespace Metaphor.Architecture.Tests;

/// <summary>Development-only hooks (<c>[GameHook(..., DevOnly = true)]</c>, such as #55's listening hooks) never install
/// in a player's run: the loader includes them only in dev mode (ADR 0034), which only the mod's folder turns on.
/// <c>HookOptInTests</c> pins that <c>HookOptIn.Decide</c> leaves them out with dev mode off.</summary>
[Trait("Category", "Unit")]
public sealed class DevOnlyHookTests
{
    private const string DevMode = "Metaphor.Core.DevMode";

    /// <summary>Only the entry point reads dev mode, from the mod's folder, and only <c>DevMode.Read</c> makes one that is
    /// on (its constructor is private), so no code turns it on with a constant or another file.</summary>
    [Fact]
    public void OnlyTheEntryPointReadsDevMode()
    {
        var readers = Scanned.AssemblyNames
            .SelectMany(name => Scanned.Load(name).MainModule.GetTypes())
            .SelectMany(type => type.Methods.Where(method => method.HasBody)
                .Where(method => method.Body.Instructions.Any(i =>
                    i.Operand is MethodReference called && called.DeclaringType.FullName == DevMode &&
                    called.Name == "Read"))
                .Select(method => $"{type.FullName}::{method.Name}"))
            .ToList();

        Assert.Equal(["Metaphor.Hooks.ModEntryPoint::StartEx"], readers);
        var devMode = Scanned.Load("Metaphor.Core").MainModule.GetType(DevMode);
        Assert.All(devMode.Methods.Where(method => method.IsConstructor && !method.IsStatic),
            constructor => Assert.True(constructor.IsPrivate));
    }

    /// <summary>The loader decides by the dev mode it is handed, not by how the hook layer was built: it has no build
    /// switch, and <c>Candidates</c> takes the flag.</summary>
    [Fact]
    public void TheLoaderDecidesByDevModeNotTheBuild()
    {
        var loader = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.HookLoader");

        Assert.DoesNotContain(loader.Properties, property => property.Name == "IsDevBuild");
        Assert.Contains(loader.Methods.Single(method => method.Name == "Candidates").Parameters,
            parameter => parameter.ParameterType.FullName == DevMode);
    }

    /// <summary>An opt-in hook's file (<c>OptInFile = "…"</c>) is named bare, so it is looked for only in the mod's
    /// folder (the loader ignores any other name, which would leave the hook off for good). An opt-in hook needn't be
    /// development-only, though today's opt-in hooks all are (the dialogue window hooks became so with #232).
    /// </summary>
    [Fact]
    public void OptInHooksHaveABareFileName()
    {
        var optIns = Scanned.Load(Rules.HookLayer).MainModule.Types
            .SelectMany(type => type.CustomAttributes
                .Where(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute")
                .Select(a => (type.FullName, Properties: a.Properties.ToDictionary(p => p.Name, p => p.Argument.Value))))
            .Where(hook => hook.Properties.ContainsKey("OptInFile"))
            .ToList();

        Assert.NotEmpty(optIns);
        Assert.All(optIns, hook =>
        {
            var file = Assert.IsType<string>(hook.Properties["OptInFile"]);
            Assert.Matches("^[a-z0-9][a-z0-9.-]*$", file);
        });
    }

    /// <summary>The layout animation hook ships to players, so the cutscene skip menu can be spoken (maintainer's
    /// decision, 2026-11-23, #809); it is in <c>.ecode</c>, not <c>.text1</c>, so rule 15 doesn't hold it back.</summary>
    /// <remarks>So does the skip menu's request hook, which says the menu's question as it opens (the maintainer's
    /// decision of 2026-11-23 on #809, option (a)); it is in <c>.ecode</c> too. So does the report line open, which
    /// says the corner advice (#587, a read-only Release hook in <c>.ecode</c>). So does the UI-sound play, whose cue 4
    /// with Start or Escape marks the skip menu's open (the maintainer's decision of 2026-12-01 on #809: a signal
    /// outside <c>.text1</c>). So does the movie pause in <c>.ecode</c>, whose call with cue 4 marks a mouse click's
    /// open (#1540). So does the movie play in <c>.ecode</c>, which tells the movie cue pause which movie started (#2160).
    /// </remarks>
    [Theory]
    [InlineData("Metaphor.Hooks.LayoutAnimationListener")]
    [InlineData("Metaphor.Hooks.MoviePauseRequestListener")]
    [InlineData("Metaphor.Hooks.ReportMessageOpenHook")]
    [InlineData("Metaphor.Hooks.UiSoundPlayListener")]
    [InlineData("Metaphor.Hooks.MoviePauseListener")]
    [InlineData("Metaphor.Hooks.MoviePlayListener")]
    public void TheLayoutAndSkipMenuHooksShipInRelease(string hook)
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType(hook)
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.DoesNotContain(attribute.Properties, p => p.Name is "DevOnly" or "OptInFile");
    }

    /// <summary>The field reward stack's probe (#544) is a development probe.</summary>
    [Fact]
    public void TheRewardProbeHookIsDevelopmentOnly()
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.FieldRewardRequestListener")
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Contains(attribute.Properties, p => p.Name == "DevOnly" && p.Argument.Value is true);
    }

    /// <summary>What a development-only hook may take from <c>HookServices</c>: the Debug message log, dev mode's
    /// recorder (#1916, the drawn text), the probes' own state (the travel days check of #2201 only logs), the mod's
    /// folder for opt-in files, and plain reads of the game's memory. Anything else is where a player feature listens, so a hook feeding it would leave a Release
    /// build silent where a Debug build speaks (#1788).
    /// </summary>
    private static readonly HashSet<string> DevelopmentServices =
        ["Log", "Recorder", "TargetMoveProbe", "MovieHold", "SynthesisHold", "ModFolder", "GameData", "BattleScene",
            "TravelDays"];

    /// <summary>Development-only hooks that take a player-facing service anyway, without feeding it: the event-hold probe
    /// (#1424, opt-in) only listens to messages and movie pauses to time its hold.</summary>
    private static readonly HashSet<(string Hook, string Service)> ProbeExceptions =
    [
        ("Metaphor.Hooks.EventStartHoldHook", "Messages"),
        ("Metaphor.Hooks.EventStartHoldHook", "MoviePause"),
    ];

    /// <summary>The Release build behaves like the Debug build for players, which adds only logging, probes and dev keys
    /// (the maintainer's direction on #1788): no development-only hook reads a <c>HookServices</c> property outside
    /// <see cref="DevelopmentServices"/>, in any of its methods or their closures.</summary>
    [Fact]
    public void NoPlayerFeatureIsFedByADevelopmentOnlyHook()
    {
        var devOnly = Scanned.Load(Rules.HookLayer).MainModule.Types
            .Where(type => type.CustomAttributes.Any(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute"
                && a.Properties.Any(p => p.Name == "DevOnly" && p.Argument.Value is true)))
            .ToList();
        var reads = devOnly
            .SelectMany(type => CallsIn(type)
                .Where(called => called.DeclaringType.FullName == "Metaphor.Hooks.HookServices"
                    && called.Name.StartsWith("get_", StringComparison.Ordinal))
                .Select(called => (Hook: type.FullName, Service: called.Name["get_".Length..])))
            .Distinct()
            .ToList();

        // A helper handed the services could read any of them, out of the scan's sight.
        var handedOn = devOnly
            .SelectMany(type => CallsIn(type)
                .Where(called => WithNested(type).All(own => own.FullName != called.DeclaringType.FullName)
                    && called.Parameters.Any(p => p.ParameterType.FullName == "Metaphor.Hooks.HookServices"))
                .Select(called => $"{type.FullName} hands the services to {called.FullName}"))
            .Distinct();

        Assert.Contains(reads, read => read.Service == "Log"); // the scan sees the hooks' reads at all
        var feeding = reads.Where(read => !DevelopmentServices.Contains(read.Service) && !ProbeExceptions.Contains(read))
            .Select(read => $"{read.Hook} reads {read.Service}")
            .Concat(handedOn)
            .ToList();
        Assert.True(feeding.Count == 0, "Development-only hooks feed player features: " + string.Join("; ", feeding));
    }

    // Every method a type's methods, and its nested types' (closures included), call.
    private static IEnumerable<MethodReference> CallsIn(TypeDefinition type) =>
        WithNested(type).SelectMany(nested => nested.Methods)
            .Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions)
            .Select(instruction => instruction.Operand)
            .OfType<MethodReference>();

    private static IEnumerable<TypeDefinition> WithNested(TypeDefinition type) =>
        [type, .. type.NestedTypes.SelectMany(WithNested)];

    /// <summary>The hooks behind player features ship in Release, as they run in Debug (#1788): the item window's open
    /// (scripted hand-outs, #542), the save lists' rows (#622), the shop's quantity (#197), the archetype learn and the
    /// story's archetype preset (#625), and the Settings language and audio-device lists' owners (#561). Each is a whole
    /// <c>.ecode</c> function.</summary>
    [Theory]
    [InlineData("Metaphor.Hooks.EventItemGetOpenListener", "EventItemGetOpen")]
    [InlineData("Metaphor.Hooks.SaveSlotRowHook", "SaveSlotRowBuild")]
    [InlineData("Metaphor.Hooks.ShopQuantityListener", "PurchaseCountStep")]
    [InlineData("Metaphor.Hooks.CookingQuantityListener", "CookingCountStep")]
    [InlineData("Metaphor.Hooks.ExperimentCountListener", "ExperimentCountStep")]
    [InlineData("Metaphor.Hooks.LearnClassListener", "LearnClass")]
    [InlineData("Metaphor.Hooks.PresetArchetypeListener", "FldPresetCharaArchitype")]
    [InlineData("Metaphor.Hooks.FieldRewardGrantListener", "FieldRewardGrant")]
    [InlineData("Metaphor.Hooks.CampLanguageSelectOwnerHook", "CampLanguageSelectUpdate")]
    [InlineData("Metaphor.Hooks.CampAudioSelectOwnerHook", "CampAudioSelectUpdate")]
    public void ThePlayerFeatureHooksShipInRelease(string hook, string signature)
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType(hook)
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.DoesNotContain(attribute.Properties, p => p.Name is "DevOnly" or "OptInFile");
        Assert.Equal(".ecode", Scanned.SignatureSections()[signature]);
    }

    /// <summary>The Special Experiments count's hook (#2124) is handed the composed mod's observer: the services builder
    /// reads it from the ports, and the listener reads it from the services.</summary>
    [Fact]
    public void TheExperimentCountHookFeedsTheModsPort()
    {
        var module = Scanned.Load(Rules.HookLayer).MainModule;

        Assert.Contains(CallsIn(module.GetType("Metaphor.Hooks.HookServicesBuilder")),
            called => called.Name == "get_ExperimentCount");
        Assert.Contains(CallsIn(module.GetType("Metaphor.Hooks.ExperimentCountListener")),
            called => called.Name == "get_ExperimentCount");
    }

    /// <summary>The field reward grant hook (#696) hands its grants to the ones the features hear: it reads
    /// <c>HookServices.FieldRewardGrants</c>, which the services builder sets from the composed mod's ports, made from
    /// the feature context's grants (<c>ModPorts.Of</c>).</summary>
    [Fact]
    public void TheRewardGrantHookFeedsTheFeatureContextsGrants()
    {
        var module = Scanned.Load(Rules.HookLayer).MainModule;
        var builder = module.GetType("Metaphor.Hooks.HookServicesBuilder");
        var built = CallsIn(builder).Select(called => called.DeclaringType.FullName + "::" + called.Name).ToList();

        var listener = CallsIn(module.GetType("Metaphor.Hooks.FieldRewardGrantListener")).ToList();
        Assert.Contains(listener, called => called.DeclaringType.FullName == "Metaphor.Hooks.HookServices"
            && called.Name == "get_FieldRewardGrants");
        Assert.Contains(listener, called => called.DeclaringType.FullName == "Metaphor.Core.IFieldRewardGrants"
            && called.Name == "Granted");
        // The grants reach the hooks as a port (#1872), recorded in dev mode, made from the feature context's grants.
        Assert.Contains("Metaphor.Composition.ModPorts::get_FieldRewardGrants", built);
        Assert.Contains("Metaphor.Hooks.HookServices::set_FieldRewardGrants", built);
    }

    /// <summary>Both archetype hooks (#625) hand what a member gained to the observer the features hear: the learn
    /// function's and the story's preset script function's, which fills slots without the learn function.</summary>
    [Theory]
    [InlineData("Metaphor.Hooks.LearnClassListener")]
    [InlineData("Metaphor.Hooks.PresetArchetypeListener")]
    public void TheArchetypeHooksFeedTheLearnObserver(string hook)
    {
        var calls = CallsIn(Scanned.Load(Rules.HookLayer).MainModule.GetType(hook)).ToList();

        Assert.Contains(calls, called => called.DeclaringType.FullName == "Metaphor.Hooks.HookServices"
            && called.Name == "get_ArchetypeLearns");
        Assert.Contains(calls, called => called.DeclaringType.FullName == "Metaphor.Core.Menus.IArchetypeLearnObserver"
            && called.Name == "Learned");
    }

    /// <summary>The services builder hands the composition the game's voice and text language reads (#538, #1178): it
    /// sets <c>GameReads.VoiceLanguage</c> and <c>GameReads.TextLanguage</c> from the reads the loader locates, and gives
    /// the hooks those same reads. It can't run without the game, so this reads its calls; the composition's side is
    /// <c>LanguageWiringTests</c>.</summary>
    [Fact]
    public void TheServicesBuilderWiresTheLanguageReadsIntoTheGameReads()
    {
        var builder = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.HookServicesBuilder");
        var built = CallsIn(builder).Select(called => called.DeclaringType.FullName + "::" + called.Name).ToList();

        Assert.Contains("Metaphor.Hooks.VoiceLanguageRead::Read", built);
        Assert.Contains("Metaphor.Hooks.TextLanguageRead::Read", built);
        Assert.Contains("Metaphor.Composition.GameReads::set_VoiceLanguage", built);
        Assert.Contains("Metaphor.Composition.GameReads::set_TextLanguage", built);
        Assert.Contains("Metaphor.Hooks.HookServices::set_Voice", built);
        Assert.Contains("Metaphor.Hooks.HookServices::set_TextLanguage", built);
    }

    /// <summary>The movie probe (#1356) is a development probe: its ready hook never reaches players. Its play hook
    /// ships since #2160.</summary>
    [Fact]
    public void TheMovieStartProbeIsDevelopmentOnly()
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.MovieIsReadyHold")
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Contains(attribute.Properties, p => p.Name == "DevOnly" && p.Argument.Value is true);
    }

    /// <summary>The movie start hold changes when a movie starts, so even a Debug build leaves it out unless given
    /// <c>opt-in-movie-hold.txt</c> (#1356).</summary>
    [Fact]
    public void TheMovieStartHoldIsOptIn()
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.MovieIsReadyHold")
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Equal("opt-in-movie-hold.txt",
            attribute.Properties.Single(p => p.Name == "OptInFile").Argument.Value);
    }

    /// <summary>The Synthesis hold probe (#1547) stops a Synthesis's cut-in, so a Release build never installs it and
    /// even a Debug build leaves it out unless given <c>opt-in-synthesis-hold.txt</c>.</summary>
    [Fact]
    public void TheSynthesisHoldIsDevelopmentOnlyAndOptIn()
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.SynthesisHoldHook")
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Contains(attribute.Properties, p => p.Name == "DevOnly" && p.Argument.Value is true);
        Assert.Equal("opt-in-synthesis-hold.txt",
            attribute.Properties.Single(p => p.Name == "OptInFile").Argument.Value);
    }

    /// <summary>The Synthesis hold's scale hook (#1547) stops the battle's clock, so it goes under the same opt-in file:
    /// never in a Release build, and in a Debug build only with <c>opt-in-synthesis-hold.txt</c>.</summary>
    [Fact]
    public void TheSynthesisScaleHoldIsDevelopmentOnlyAndOptIn()
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.SynthesisScaleHoldHook")
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Contains(attribute.Properties, p => p.Name == "DevOnly" && p.Argument.Value is true);
        Assert.Equal("opt-in-synthesis-hold.txt",
            attribute.Properties.Single(p => p.Name == "OptInFile").Argument.Value);
    }

    /// <summary>The event-hold probe (#1424) stops an in-engine scene's timeline, so a Release build never installs it
    /// and even a Debug build leaves it out unless given <c>opt-in-event-hold.txt</c>.</summary>
    [Fact]
    public void TheEventHoldIsDevelopmentOnlyAndOptIn()
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.EventStartHoldHook")
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Contains(attribute.Properties, p => p.Name == "DevOnly" && p.Argument.Value is true);
        Assert.Equal("opt-in-event-hold.txt",
            attribute.Properties.Single(p => p.Name == "OptInFile").Argument.Value);
    }

    /// <summary>The dialogue window hooks sit in .text1, so even a Debug build leaves them out unless given
    /// <c>opt-in-dialogue-window.txt</c> (maintainer, 2026-11-16).</summary>
    [Theory]
    [InlineData("Metaphor.Hooks.DialogueWindowOpenHook")]
    [InlineData("Metaphor.Hooks.DialogueWindowCloseHook")]
    public void TheDialogueWindowHooksAreOptIn(string hook)
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType(hook).CustomAttributes
            .Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Equal("opt-in-dialogue-window.txt",
            attribute.Properties.Single(p => p.Name == "OptInFile").Argument.Value);
    }

    /// <summary>The window pointer drives the dialogue controls (#232); the dialogue window hooks are only Debug evidence
    /// beside it, so a Release build never installs them, opt-in file or not.</summary>
    [Theory]
    [InlineData("Metaphor.Hooks.DialogueWindowOpenHook")]
    [InlineData("Metaphor.Hooks.DialogueWindowCloseHook")]
    public void TheDialogueWindowHooksAreDevelopmentOnly(string hook)
    {
        var attribute = Scanned.Load(Rules.HookLayer).MainModule.GetType(hook).CustomAttributes
            .Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Equal(true, attribute.Properties.SingleOrDefault(p => p.Name == "DevOnly").Argument.Value);
    }

    /// <summary>The battle target probes (#253) are Debug evidence for where the game keeps the target, so a Release
    /// build never installs them: the affinity listener and the cue listener that drives the target-move probe.</summary>
    [Theory]
    [InlineData("Metaphor.Hooks.UnitAffinityListener")]
    [InlineData("Metaphor.Hooks.CriCueSetListener")]
    public void TheTargetProbesAreDevelopmentOnly(string name)
    {
        var hook = Scanned.Load(Rules.HookLayer).MainModule.GetType(name);
        Assert.NotNull(hook);
        var attribute = hook.CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.Equal(true, attribute.Properties.SingleOrDefault(p => p.Name == "DevOnly").Argument.Value);
    }

    /// <summary>The field map strip's set-the-place (#586) is a whole <c>.ecode</c> function with its own prologue, not a
    /// stub into <c>.text1</c>, so it ships in Release; the composer's pointer probe stays development-only.</summary>
    [Fact]
    public void TheFieldMapStripsSetThePlaceShipsInReleaseAndItsComposerStaysDevelopmentOnly()
    {
        var module = Scanned.Load(Rules.HookLayer).MainModule;
        static CustomAttribute GameHook(TypeDefinition hook) =>
            hook.CustomAttributes.Single(a => a.AttributeType.FullName == "Metaphor.Hooks.GameHookAttribute");

        Assert.DoesNotContain(GameHook(module.GetType("Metaphor.Hooks.FieldMapNameSetHook")).Properties,
            p => p.Name is "DevOnly" or "OptInFile");
        Assert.Equal(".ecode", Scanned.SignatureSections()["FieldMapNameSetId"]);
        Assert.Contains(GameHook(module.GetType("Metaphor.Hooks.FieldMapNameComposeHook")).Properties,
            p => p.Name == "DevOnly" && p.Argument.Value is true);
    }

    /// <summary>The target cursor's vtable swap is gone (#253): its slot never ran in two sessions of play
    /// (2026-11-30, 2026-12-01), so no hook writes to the game's read-only data.</summary>
    [Fact]
    public void NoHookSwapsTheTargetCursorsVtable() =>
        Assert.Null(Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.BattleTargetCursorHook"));
}
