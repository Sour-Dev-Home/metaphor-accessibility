namespace Metaphor.Architecture.Tests;

/// <summary>The speech linter (#1947): each rule fires on a planted phrase and not on a fixed one, and the mod's own
/// source has no finding beyond speech-lint-baseline.txt. Set SPEECH_LINT_BASELINE=update and run
/// <c>dotnet test tests/Metaphor.Architecture.Tests --filter SpeechLintTests</c> to rewrite the baseline.</summary>
[Trait("Category", "Unit")]
public sealed class SpeechLintTests
{
    private static List<string> Rules(string file, string body) =>
        [.. SpeechLint.Check(ModStrings.Scan(file, "class C { void M() { " + body + " } }")).Select(f => f.Rule)];

    [Fact]
    public void AValueAfterMoreThanSixLabelWordsIsLate() =>
        Assert.Equal([SpeechLint.KeyFactLate],
            Rules("Metaphor.Features.Planted/C.cs",
                "Say($\"This is the status of the party member, {name}\");"));

    [Fact]
    public void AValueUpFrontIsNotLate() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs", "Say($\"{name}, status of the party member\");"));

    [Fact]
    public void HpSaidByHandAgainstItsMaximumIsInconsistent() =>
        Assert.Equal([SpeechLint.InconsistentWording],
            Rules("Metaphor.Features.Planted/C.cs", "Say($\"{hp} of {max} HP\");"));

    [Fact]
    public void HpThroughTheHelperIsConsistent() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs", "Say($\"{HpWording.Of(hp, max)} HP\");"));

    [Fact]
    public void ThePositionOfAnItemIsNotHp() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs", "Say($\"{index} of {count}\");"));

    [Theory]
    [InlineData("{cur} of {max} HP")]
    [InlineData("{cur}/{maxHp} HP")]
    [InlineData("HP {cur} out of {total}")]
    public void HpWrittenAnyHandRolledWayIsInconsistent(string template) =>
        Assert.Equal([SpeechLint.InconsistentWording],
            Rules("Metaphor.Features.Planted/C.cs", "Say($\"" + template + "\");"));

    [Fact]
    public void AnHpHelperNameBesideAPositionIsNotHpAgainstItsMaximum() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs", "Say($\"{Hp(enemy)}, {at + 1} of {count}\");"));

    [Fact]
    public void HpWordingItselfMayWriteTheForm() =>
        Assert.Empty(Rules("Metaphor.Core/Battle/HpWording.cs", "Say($\"{hp} of {max}\");"));

    private const string LongLine = "Say($\"{name} is here and there is a lot more to say about it right now\");";

    private static List<string> RulesIn(string file, string member, string body) =>
        [.. SpeechLint.Check(ModStrings.Scan(file, "class C { void " + member + "() { " + body + " } }"))
            .Select(f => f.Rule)];

    [Theory]
    [InlineData("OnCursorMoved")]
    [InlineData("OnStep")]
    [InlineData("Tick")]
    [InlineData("OnTurnStarted")]
    [InlineData("FocusChanged")]
    [InlineData("Hover")]
    public void ALongLineInAPerMoveHandlerIsTooLongForHowOftenItFires(string member) =>
        Assert.Equal([SpeechLint.TooLongForFrequency], RulesIn("Metaphor.Features.Planted/Handlers.cs", member, LongLine));

    [Fact]
    public void ALongLineInAOneOffMemberOfAPerMoveFileIsFine() =>
        Assert.Empty(RulesIn("Metaphor.Features.Planted/SettingsFocus.cs", "FinishHint", LongLine));

    [Fact]
    public void ALongSettingDescriptionInATurnFileIsFine() =>
        Assert.Empty(SpeechLint.Check(ModStrings.Scan("Metaphor.Features.Planted/TurnPings.cs",
            "class C { static Limit D { get; } = new() { Description = \"How far the camera must turn, in degrees, for the sonar to play again.\" }; }")));

    [Fact]
    public void ALongLineSaidOnceIsFine() =>
        Assert.Empty(RulesIn("Metaphor.Features.Planted/ScreenOpen.cs", "Open", LongLine));

    [Fact]
    public void AShortLineInAPerMoveHandlerIsFine() =>
        Assert.Empty(RulesIn("Metaphor.Features.Planted/C.cs", "OnCursorMoved", "Say($\"{name}, {n} of {total}\");"));

    [Fact]
    public void ARowRepeatingTheScreenNameIsRedundant() =>
        Assert.Equal([SpeechLint.RedundantRepeat],
            Rules("Metaphor.Features.Planted/C.cs",
                "Say($\"Royal Virtues. {count} virtues\"); Say($\"Royal Virtues. {name}, rank {rank}\");"));

    // Openings that are keys, labels or conditions, not a screen the open line named.
    [Theory]
    [InlineData("Enter or A, then {x}", "Enter or A, then cancel {y}")]
    [InlineData("Y or N, or {x}", "Y or N, then {y}")]
    [InlineData("In battle, hold {x}", "In battle, say {y}")]
    [InlineData("Route ping: around {x}", "Route ping: no {y}")]
    [InlineData("Party member keys: detail {x}", "Party member keys: filter {y}")]
    [InlineData("The default is fine to keep. Press A", "The default is fine to keep.")]
    public void AnOpeningThatIsNotAScreenNameIsNotRedundant(string first, string second) =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs", $"Say($\"{first}\"); Say($\"{second}\");"));

    [Fact]
    public void AScreenNameWithAndIsStillAScreenName() =>
        Assert.Equal([SpeechLint.RedundantRepeat],
            Rules("Metaphor.Features.Planted/C.cs",
                "Say($\"Skills and Items. {count} skills\"); Say($\"Skills and Items. {name}, {rank}\");"));

    [Fact]
    public void AnOpeningOfMoreThanFourWordsIsASentenceNotAScreenName() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs",
            "Say($\"Royal Virtues Of The Realm. {count}\"); Say($\"Royal Virtues Of The Realm. {name}, {rank}\");"));

    [Fact]
    public void AnInstructionOpeningWithAConjunctionIsStillNotAScreen() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs", "Say($\"Press A, then {x}\"); Say($\"Press A, then {y}\");"));

    [Theory]
    [InlineData("{n}% of the volume")]
    [InlineData("Lv {n} {name}")]
    public void AQuantityWordedByASignOrAnAbbreviationIsInconsistent(string template) =>
        Assert.Equal([SpeechLint.InconsistentWording],
            Rules("Metaphor.Features.Planted/C.cs", "Say($\"" + template + "\");"));

    [Theory]
    [InlineData("{n} percent of the volume")]
    [InlineData("Level {n}, {name}")]
    public void AQuantityWordedOutInFullIsConsistent(string template) =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs", "Say($\"" + template + "\");"));

    [Fact]
    public void ARowWithoutTheScreenNameIsFine() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs",
            "Say($\"Royal Virtues. {count} virtues\"); Say($\"{name}, rank {rank}\");"));

    [Fact]
    public void ALogLineIsNotSpeech() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/C.cs",
            "log($\"This is the status of the party member, {name}\");"));

    [Fact]
    public void TheBaselineKeepsNoLineNumbers() =>
        Assert.Equal("# why\na|F.cs|t {x}\n",
            SpeechLint.BaselineText(
                [new SpeechFinding("a", "F.cs", 7, "t {x}", "d"), new SpeechFinding("a", "F.cs", 9, "t {x}", "d")],
                new Dictionary<string, string> { ["a|F.cs|t {x}"] = "why" }));

    [Fact]
    public void ANewBaselineLineAsksForItsReason() =>
        Assert.Equal($"# {SpeechLint.ReasonNeeded}\na|F.cs|t {{x}}\n",
            SpeechLint.BaselineText([new SpeechFinding("a", "F.cs", 7, "t {x}", "d")], new Dictionary<string, string>()));

    [Fact]
    public void ABaselineReasonIsTheCommentLineAboveItsKey()
    {
        var parsed = SpeechLint.ParseBaseline("# one\na|F.cs|x\n\n# two\nb|G.cs|y\nc|H.cs|z\n");
        Assert.Equal([("a|F.cs|x", "one"), ("b|G.cs|y", "two"), ("c|H.cs|z", "")], parsed);
    }

    // The real source: nothing new beyond the baseline. A finding is fixed in the code, or accepted by adding its line
    // to the baseline (docs/contributors/how-to/fix-a-speech-lint-finding.md).
    [Fact]
    public void TheModsSpeechHasNoNewFindings()
    {
        var root = ScannedTests.RepositoryRoot();
        var found = SpeechLint.Check(ModStrings.ScanFolder(Path.Combine(root, "src")));
        var baselinePath = Path.Combine(root, "tests", "Metaphor.Architecture.Tests", "speech-lint-baseline.txt");
        var reasons = SpeechLint.ParseBaseline(File.ReadAllText(baselinePath))
            .Where(entry => entry.Reason.Length > 0).ToDictionary(entry => entry.Key, entry => entry.Reason);
        if (Environment.GetEnvironmentVariable("SPEECH_LINT_BASELINE") == "update")
        {
            File.WriteAllText(baselinePath, SpeechLint.BaselineText(found, reasons));
        }

        var entries = SpeechLint.ParseBaseline(File.ReadAllText(baselinePath));
        var unexplained = entries.Where(entry => entry.Reason.Length == 0 || entry.Reason == SpeechLint.ReasonNeeded)
            .Select(entry => entry.Key).ToList();
        Assert.True(unexplained.Count == 0,
            "Baseline lines with no reason (put a one-line '# why' above each):\n" + string.Join("\n", unexplained));

        var known = entries.Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
        var added = found.Where(f => !known.Contains(f.Key)).ToList();
        var stale = known.Except(found.Select(f => f.Key)).ToList();
        Assert.True(stale.Count == 0,
            "Baseline lines with no finding now (fixed: delete them from speech-lint-baseline.txt):\n"
            + string.Join("\n", stale));

        Assert.True(added.Count == 0,
            "New speech-lint findings (fix them, or accept them as the how-to says):\n"
            + string.Join("\n", added.Select(f => $"{f.Where} [{f.Rule}] {f.Detail}: {f.Text}")));
    }
}
