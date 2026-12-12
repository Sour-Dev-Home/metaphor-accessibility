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

    [Fact]
    public void ALongLineInAPerMoveFileIsTooLongForHowOftenItFires() =>
        Assert.Equal([SpeechLint.TooLongForFrequency],
            Rules("Metaphor.Features.Planted/CursorLine.cs",
                "Say($\"{name} is here and there is a lot more to say about it right now\");"));

    [Fact]
    public void ALongLineSaidOnceIsFine() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/ScreenOpen.cs",
            "Say($\"{name} is here and there is a lot more to say about it right now\");"));

    [Fact]
    public void AShortLineInAPerMoveFileIsFine() =>
        Assert.Empty(Rules("Metaphor.Features.Planted/CursorLine.cs", "Say($\"{name}, {n} of {total}\");"));

    [Fact]
    public void ARowRepeatingTheScreenNameIsRedundant() =>
        Assert.Equal([SpeechLint.RedundantRepeat],
            Rules("Metaphor.Features.Planted/C.cs",
                "Say($\"Royal Virtues. {count} virtues\"); Say($\"Royal Virtues. {name}, rank {rank}\");"));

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
        Assert.Equal("a|F.cs|t {x}\n",
            SpeechLint.BaselineText([new SpeechFinding("a", "F.cs", 7, "t {x}", "d"), new SpeechFinding("a", "F.cs", 9, "t {x}", "d")]));

    // The real source: nothing new beyond the baseline. A finding is fixed in the code, or accepted by adding its line
    // to the baseline (docs/contributors/how-to/fix-a-speech-lint-finding.md).
    [Fact]
    public void TheModsSpeechHasNoNewFindings()
    {
        var root = ScannedTests.RepositoryRoot();
        var found = SpeechLint.Check(ModStrings.ScanFolder(Path.Combine(root, "src")));
        var baselinePath = Path.Combine(root, "tests", "Metaphor.Architecture.Tests", "speech-lint-baseline.txt");
        if (Environment.GetEnvironmentVariable("SPEECH_LINT_BASELINE") == "update")
        {
            File.WriteAllText(baselinePath, SpeechLint.BaselineText(found));
        }

        var known = File.ReadAllLines(baselinePath).Where(line => line.Length > 0).ToHashSet(StringComparer.Ordinal);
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
