namespace Metaphor.Architecture.Tests;

/// <summary>The localisation inventory's lister (#962). Set MOD_STRINGS_TSV to a file path and run
/// <c>dotnet test tests/Metaphor.Architecture.Tests --filter ModStringsTests</c> to write the listing.</summary>
[Trait("Category", "Unit")]
public sealed class ModStringsTests
{
    private static IReadOnlyList<(StringKind Kind, string Text)> Scan(string body) =>
        [.. ModStrings.Scan("Metaphor.Features.Planted/C.cs", "class C { void M() { " + body + " } }")
            .Select(s => (s.Kind, s.Text))];

    [Fact]
    public void ASpokenTemplateKeepsItsPlaceholders() =>
        Assert.Equal([(StringKind.Sentence, "Guiding to {target.Name}")], Scan("Announce($\"Guiding to {target.Name}\");"));

    [Fact]
    public void AConcatenationCountsOnce() =>
        Assert.Equal([(StringKind.Sentence, "Page {n} of {m}")], Scan("var s = \"Page \" + n + \" of \" + (m);"));

    [Fact]
    public void ALiteralInAHoleCountsOnlyInItsString() =>
        Assert.Equal(
            [(StringKind.Sentence, "{(full ? \"Full\" : \"Brief\")}, saved.")],
            Scan("Announce($\"{(full ? \"Full\" : \"Brief\")}, saved.\");"));

    [Fact]
    public void LogLinesAndExceptionsAreLogs()
    {
        var found = Scan("log(\"stop: key\"); _log?.Invoke($\"read {n}\"); LogRefusal(\"no hook\");"
            + " throw new InvalidOperationException(\"bad state\");");

        Assert.All(found, s => Assert.Equal(StringKind.Log, s.Kind));
        Assert.Equal(4, found.Count);
    }

    [Fact]
    public void ADialogueCallIsNotTakenForALog() =>
        Assert.Equal(StringKind.Sentence, Assert.Single(Scan("DialogueWindow(\"Choice, two options\");")).Kind);

    [Fact]
    public void LogWritersByReceiverAndToStringAreLogs()
    {
        var found = ModStrings.Scan(
            "Metaphor.Hooks/C.cs",
            "class C { void M() { log.Result(\"updates: check on\"); Write($\"stop: {x}\"); }"
            + " public override string ToString() { var s = \"Announcement { Text \"; return s; } }");

        Assert.All(found, s => Assert.Equal(StringKind.Log, s.Kind));
        Assert.Equal(3, found.Count());
    }

    [Fact]
    public void LowerCaseTextIsAFragmentAndKeyValueTextIsNotWords() =>
        Assert.Equal(
            [(StringKind.Fragment, "the protagonist"), (StringKind.Fragment, " and "), (StringKind.Other, "row={n}")],
            Scan("var a = \"the protagonist\"; var b = \" and \"; var c = $\"row={n}\";"));

    [Fact]
    public void CapitalisedSingleWordsAreCandidatesForGameLabelsButLowerCaseOnesAreKeys() =>
        Assert.Equal(
            [(StringKind.Word, "Chest"), (StringKind.Other, "field"), (StringKind.Other, "TravelMap"),
                (StringKind.Other, "ITEM")],
            Scan("var w = kind switch { 1 => \"Chest\", 2 => \"field\", 3 => \"TravelMap\", _ => \"ITEM\" };"));

    [Fact]
    public void TextMatchedAgainstIsACompare()
    {
        var found = Scan("if (name == \"Chest\") {} switch (name) { case \"Door\": break; }"
            + " if (name is \"Gate\") {} if (line.StartsWith(\"Mission:\")) {}");

        Assert.Equal(4, found.Count);
        Assert.All(found, s => Assert.Equal(StringKind.Compare, s.Kind));
    }

    [Fact]
    public void AMatchedKeyIsNotACompare() =>
        Assert.Equal(
            [(StringKind.Other, "cursor"), (StringKind.Other, "0x")],
            Scan("if (kind == \"cursor\") {} if (s.StartsWith(\"0x\")) {}"));

    [Fact]
    public void KeysPathsAndFormatsAreNotWords() =>
        Assert.All(
            Scan("Read(\"EN/message/ui.bmd\"); n.ToString(\"X8\"); Get(\"field.guidingTo\"); Join(\", \", xs);"
                + " var t = $\"{path}.tmp\"; var u = $\"{name}+0x{offset}\"; var v = $\"{n}keys\";"),
            s => Assert.Equal(StringKind.Other, s.Kind));

    [Fact]
    public void ASettingsNameAndDescriptionAreSettingTextButItsKeysAreNot()
    {
        var found = ModStrings.Scan(
            "Metaphor.Core/S.cs",
            "enum E { [SettingKey(\"speech\", \"policy\", \"Speech policy\", Description = \"Your own moves \" + \"first.\")] A,"
            + " [SuppressMessage(\"Style\", \"IDE0001\", Justification = \"Kept for the table\")] B }")
            .Select(s => (s.Kind, s.Text));

        Assert.Equal(
            [(StringKind.Other, "speech"), (StringKind.Other, "policy"), (StringKind.Setting, "Speech policy"),
                (StringKind.Setting, "Your own moves first."), (StringKind.Other, "Style"), (StringKind.Other, "IDE0001"),
                (StringKind.Other, "Kept for the table")],
            found);
    }

    [Fact]
    public void TheListingEscapesTabsAndLineBreaks() =>
        Assert.Equal(
            "project\tfile\tline\tkind\ttext\nP\tP/C.cs\t3\tSentence\ta\\tb\\nc\n",
            ModStrings.ToTsv([new ModString("P", "P/C.cs", 3, StringKind.Sentence, "a\tb\nc")]));

    // The real source: every feature has spoken text of its own, and a known line is found where it lives. Writes the
    // listing when MOD_STRINGS_TSV names a file.
    [Fact]
    public void TheModsSourceIsListed()
    {
        var src = Path.Combine(ScannedTests.RepositoryRoot(), "src");
        var strings = ModStrings.ScanFolder(src).ToList();

        var spoken = strings.Where(s => s.Kind is StringKind.Sentence or StringKind.Word or StringKind.Setting)
            .Select(s => s.Project).ToHashSet(StringComparer.Ordinal);
        Assert.Superset(
            new HashSet<string>(StringComparer.Ordinal)
            {
                "Metaphor.Core", "Metaphor.Features.Battle", "Metaphor.Features.Dialogue", "Metaphor.Features.Field",
                "Metaphor.Features.Menus", "Metaphor.Features.Updates",
            },
            spoken);
        Assert.Contains(strings, s => s is { File: "Metaphor.Features.Battle/TurnLine.cs", Kind: StringKind.Sentence }
            && s.Text.Contains("Enemy turn", StringComparison.Ordinal));

        if (Environment.GetEnvironmentVariable("MOD_STRINGS_TSV") is { Length: > 0 } path)
        {
            File.WriteAllText(path, ModStrings.ToTsv(strings));
        }
    }
}
