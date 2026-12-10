using System.Text.Json;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.PromptCatalogue;

namespace Metaphor.Core.Tests.Messages;

/// <summary>The key-prompt catalogue (#1918, data/prompts/key-prompts.json, written by tools/Metaphor.PromptCatalogue
/// from game build 548ddc95…): every catalogued placeholder is said through the mod's naming for the pad and the
/// keyboard, with default and swapped bindings, and fails when the name is a stand-in or ignores the swap.</summary>
public sealed class KeyPromptCatalogueTests
{
    // The gaps known when the catalogue was made, each waiting on the game, so a new gap or a fixed one fails here.
    // Keyboard: which key a <PAD_ICON n> draws after keyboard input isn't known, since the tag's handler isn't in code
    // the disassembler reads (docs/findings/pad-icon-glyph-tables-static.md), so every number says "key" (#109).
    private static readonly int[] KeyboardUnresolved = [0, 1, 2, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18];

    // Pad: the numbers nobody has seen drawn (docs/findings/pad-icon-number-is-a-default-button.md) say "button".
    private static readonly int[] PadUnresolved = [11, 16, 18];

    // The catalogued messages no route of the mod speaks: the PC tutorial table's pages are spoken by TutorialPopups
    // through GameTerms, and a page whose _PC id the table lists instead isn't shown on PC. The rest go to the screen
    // census (#1917): two title-screen messages, and a tutorial page the PC table lists in neither form.
    private static readonly string[] Unvoiced =
        ["Field_Tutorial_Page_13_02", "Field_Tutorial_Page_13_02_PC", "System_title_PC_03", "Title_System_16"];

    // Each button moved to another, so a name that stays the same after the swap ignores the bindings.
    // A and B, X and Y, LB and RB, LT and RT, L3 and R3, View and Menu, D-pad up and down, right and left.
    private static readonly (int A, int B)[] SwapPairs =
        [(0x4000, 0x2000), (0x8000, 0x1000), (0x0400, 0x0800), (0x0100, 0x0200), (0x0002, 0x0004), (0x0001, 0x0008),
        (0x0010, 0x0040), (0x0020, 0x0080)];

    private static readonly Dictionary<int, int> PadSwaps =
        SwapPairs.SelectMany(pair => new[] { (pair.A, pair.B), (pair.B, pair.A) }).ToDictionary(pair => pair.Item1, pair => pair.Item2);

    private const int MostAction = 127;

    [Fact]
    public void TheCatalogueNamesItsBuildAndHoldsNoText()
    {
        using var catalogue = Catalogue();
        var root = catalogue.RootElement;

        Assert.StartsWith("548ddc95", root.GetProperty("gameBuild").GetString(), StringComparison.Ordinal);
        Assert.All(root.GetProperty("messages").EnumerateArray(), message =>
        {
            Assert.DoesNotContain(' ', message.GetProperty("id").GetString()!);
            Assert.All(message.GetProperty("placeholders").EnumerateArray(),
                placeholder => Assert.Matches("^PAD_ICON [0-9]+$", placeholder.GetString()!));
        });
    }

    [Fact]
    public void EveryCataloguedPlaceholderIsNamedForThePadAndTheKeyboardWithDefaultAndSwappedBindings()
    {
        var failures = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var number in Numbers())
        {
            var tag = $"<PAD_ICON {number}>";
            var pad = Said(tag, InputDevice.Controller, null);
            var padSwapped = Said(tag, InputDevice.Controller, SwappedPad());
            var keyboard = Said(tag, InputDevice.Keyboard, null);
            var keyboardSwapped = Said(tag, InputDevice.Keyboard, SwappedKeys());
            Check(failures, number, "pad", pad, null);
            Check(failures, number, "pad swapped", padSwapped, pad);
            Check(failures, number, "keyboard", keyboard, null);
            Check(failures, number, "keyboard swapped", keyboardSwapped, keyboard);
        }

        var known = KeyboardUnresolved.SelectMany(n => new[] { $"{n} keyboard: unresolved", $"{n} keyboard swapped: unresolved" })
            .Concat(PadUnresolved.SelectMany(n => new[] { $"{n} pad: unresolved", $"{n} pad swapped: unresolved" }));
        Assert.Equal(new SortedSet<string>(known, StringComparer.Ordinal), failures);
    }

    [Fact]
    public void ThePromptsNoRouteSpeaksAreTheCensusList()
    {
        using var catalogue = Catalogue();

        var unvoiced = catalogue.RootElement.GetProperty("messages").EnumerateArray()
            .Where(message => !message.GetProperty("inPcTutorials").GetBoolean()
                && !message.GetProperty("pcVariantInPcTutorials").GetBoolean())
            .Select(message => message.GetProperty("id").GetString()!).Order(StringComparer.Ordinal);
        Assert.Equal(Unvoiced, unvoiced);
    }

    [Fact]
    public void TheScannerKeepsOnlyMessagesWithButtonPlaceholders()
    {
        var text = "//--\n@First\n{\nPress <PAD_ICON 3> and <ITEM 5 2>.\n<PAD_ICON 4>\n}\n@Second SEL 0\n{\n<WAIT>\n}\n" +
            "@Third\n{\n<PAD_ICON 7>\n}\n";

        var prompts = KeyPromptScanner.Scan("a/b.msg", text, label => label is "First" or "Third_PC").ToList();

        Assert.Equal(2, prompts.Count);
        Assert.Equal(("a/b.msg", "First", true, false), (prompts[0].File, prompts[0].Id, prompts[0].InPcTutorials, prompts[0].PcVariantInPcTutorials));
        Assert.Equal(["PAD_ICON 3", "PAD_ICON 4"], prompts[0].Placeholders);
        Assert.Equal(("Third", false, true), (prompts[1].Id, prompts[1].InPcTutorials, prompts[1].PcVariantInPcTutorials));
    }

    [Fact]
    public void TheCommandWritesIdsAndPlaceholdersToTheCatalogueAndRefusesWithoutABuild()
    {
        var repo = Directory.CreateTempSubdirectory("prompt-catalogue-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(repo, ".git"));
            File.WriteAllText(Path.Combine(repo, "Metaphor.slnx"), "");
            var messages = Directory.CreateDirectory(Path.Combine(repo, "extracted", "m", "EN", "message")).Parent!.FullName;
            File.WriteAllText(Path.Combine(messages, "message", "a.msg"), "@Page\n{\nSecret words <PAD_ICON 9>\n}\n@Other\n{\nNone\n}\n");
            var table = new byte[0x10 + 0xe0];
            "TUTO"u8.CopyTo(table);
            table[8] = 1;
            Convert.FromHexString(MessageLibrary.LabelHash("Page")).CopyTo(table, 0x10 + 0x14);
            var tutorials = Path.Combine(repo, "extracted", "t.bin");
            File.WriteAllBytes(tutorials, table);
            var error = new StringWriter();

            Assert.Equal(2, PromptCatalogueCommand.Run(["--messages", messages, "--tutorials", tutorials], repo, TextWriter.Null, error));
            Assert.Contains("game-build.txt", error.ToString(), StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(repo, "extracted", "game-build.txt"), new string('a', 64) + "\n");
            Assert.Equal(0, PromptCatalogueCommand.Run(["--messages", messages, "--tutorials", tutorials], repo, TextWriter.Null, error));

            var written = File.ReadAllText(Path.Combine(repo, "data", "prompts", "key-prompts.json"));
            Assert.DoesNotContain("Secret", written, StringComparison.Ordinal);
            using var catalogue = JsonDocument.Parse(written);
            var message = Assert.Single(catalogue.RootElement.GetProperty("messages").EnumerateArray());
            Assert.Equal("message/a.msg Page True", $"{message.GetProperty("file")} {message.GetProperty("id")} {message.GetProperty("inPcTutorials")}");
            Assert.Equal(1, catalogue.RootElement.GetProperty("placeholderKinds").GetProperty("PAD_ICON").GetInt32());
        }
        finally
        {
            Directory.Delete(repo, recursive: true);
        }
    }

    // A failure line for a stand-in, or for a swapped name equal to the default one.
    private static void Check(SortedSet<string> failures, int number, string scenario, string said, string? before)
    {
        if (said is "" or "button" or "key" or "icon" || said.Contains('<', StringComparison.Ordinal))
        {
            failures.Add($"{number} {scenario}: unresolved");
        }
        else if (before is not null && said == before)
        {
            failures.Add($"{number} {scenario}: ignores the swap");
        }
    }

    private static string Said(string tag, InputDevice device, IReadOnlyDictionary<int, ActionBinding>? live)
    {
        var terms = new GameTerms(new MessageFilePositions([]), buttons: () => device, bindings: () => live);
        return new TextCleaner(GameTerms.Rules, terms.Placeholder).Clean(tag).Trim();
    }

    // Every action with a default button moved to its swap; keys moved too, from the letters on.
    private static Dictionary<int, ActionBinding> SwappedPad() =>
        Enumerable.Range(0, MostAction + 1).Where(action => PadIconButtons.DefaultMask(action) != 0)
            .ToDictionary(action => action, action => new ActionBinding(PadSwaps[PadIconButtons.DefaultMask(action)], 0, 0x41 + action % 26));

    private static Dictionary<int, ActionBinding> SwappedKeys() =>
        Enumerable.Range(0, MostAction + 1)
            .ToDictionary(action => action, action => new ActionBinding(PadIconButtons.DefaultMask(action), 0, 0x70 + action % 12));

    private static IEnumerable<int> Numbers()
    {
        using var catalogue = Catalogue();
        return [.. catalogue.RootElement.GetProperty("messages").EnumerateArray()
            .SelectMany(message => message.GetProperty("placeholders").EnumerateArray())
            .Select(placeholder => int.Parse(placeholder.GetString()!.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture))
            .Distinct().Order()];
    }

    private static JsonDocument Catalogue() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "prompts", "key-prompts.json")));

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }
}
