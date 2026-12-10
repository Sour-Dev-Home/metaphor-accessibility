using System.Text;
using System.Text.Json;
using Metaphor.Core;
using Metaphor.Core.Messages;
using Metaphor.CpkExtract;

namespace Metaphor.PromptCatalogue;

/// <summary>The key-prompt catalogue's command line (#1918). It reads every <c>.msg</c> under <c>--messages</c> (one
/// language's decompiled message files under <c>extracted/</c>) and the PC tutorial table (<c>--tutorials</c>,
/// <c>COMMON/ui/tutorial/TutorialIDPC.bin</c>, extracted with Metaphor.CpkExtract), takes the game build from the
/// <c>game-build.txt</c> nearest above the messages, and writes <see cref="OutputFile"/> only. Ids and placeholders,
/// never message text. Errors name the rule, never a local path.</summary>
public static class PromptCatalogueCommand
{
    /// <summary>The catalogue, under the repository root.</summary>
    public const string OutputFile = "data/prompts/key-prompts.json";

    private const string BuildFile = "game-build.txt";

    // The largest message file on build 548ddc95 is a few MB; this keeps a damaged file from asking for more.
    private const long MaxFileSize = 64L * 1024 * 1024;

    private const string Usage =
        "usage: prompt-catalogue --messages <folder> --tutorials <TutorialIDPC.bin>\n" +
        "  --messages   one language's decompiled .msg files (extracted/<dir>/EN), under a folder holding game-build.txt.\n" +
        "  --tutorials  COMMON/ui/tutorial/TutorialIDPC.bin, extracted with Metaphor.CpkExtract.\n" +
        "  Writes " + OutputFile + ".";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Runs the command; returns the exit code (0 done, 1 a file couldn't be read, 2 usage or a refused
    /// path).</summary>
    public static int Run(string[] args, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args is not ["--messages", var messagesArg, "--tutorials", var tutorialsArg])
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var target = Path.GetFullPath(Path.Combine(root, OutputFile));
            OutputGuard.EnsureInside(Path.GetFullPath(Path.Combine(root, "data")), target);
            var messages = Path.GetFullPath(messagesArg, currentDirectory);
            var tutorials = Path.GetFullPath(tutorialsArg, currentDirectory);
            if (!Directory.Exists(messages) || !File.Exists(tutorials))
            {
                error.WriteLine("the --messages folder or the --tutorials file doesn't exist");
                return 2;
            }
            if (GameBuild(messages) is not { } build)
            {
                error.WriteLine("no game-build.txt above the --messages folder: keep the one extracted/ holds");
                return 2;
            }
            if (TutorialTable.Parse(File.ReadAllBytes(tutorials)) is not { } table)
            {
                error.WriteLine("the --tutorials file couldn't be read as the tutorial table");
                return 1;
            }
            var pages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var number = 0; number < table.Count; number++)
            {
                pages.UnionWith(table.Entry(number)!.PageHashes);
            }
            var prompts = new List<KeyPrompt>();
            var tags = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var file in Directory.EnumerateFiles(messages, "*.msg", options).Order(StringComparer.Ordinal))
            {
                if (new FileInfo(file).Length > MaxFileSize)
                {
                    error.WriteLine("a message file is too large to be one");
                    return 1;
                }
                var text = File.ReadAllText(file, Encoding.UTF8);
                var relative = Path.GetRelativePath(messages, file).Replace('\\', '/');
                prompts.AddRange(KeyPromptScanner.Scan(relative, text, label => pages.Contains(MessageLibrary.LabelHash(label))));
                foreach (var name in KeyPromptScanner.TagNames(text))
                {
                    tags[name] = tags.GetValueOrDefault(name) + 1;
                }
            }
            var catalogue = Catalogue(build, Path.GetFileName(messages), prompts);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, JsonSerializer.Serialize(catalogue, Json).ReplaceLineEndings("\n") + "\n");
            output.WriteLine($"{prompts.Count} messages with button placeholders; tags seen: " +
                string.Join(", ", tags.Select(pair => $"{pair.Key} {pair.Value}")));
            output.WriteLine("written to " + OutputFile);
            return 0;
        }
        catch (RefusedPathException refused)
        {
            error.WriteLine("refused: " + refused.Message);
            return 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Only the exception's kind: its message can hold a local path.
            error.WriteLine($"could not read or write a file ({e.GetType().Name})");
            return 1;
        }
    }

    /// <summary>The catalogue as written: the build, the language, each kind's count and the messages.</summary>
    public static object Catalogue(string build, string language, IReadOnlyList<KeyPrompt> prompts)
    {
        ArgumentNullException.ThrowIfNull(prompts);
        var kinds = prompts.SelectMany(prompt => prompt.Placeholders).GroupBy(placeholder => placeholder.Split(' ')[0])
            .OrderBy(group => group.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count());
        return new { Issue = 1918, GameBuild = build, Language = language, PlaceholderKinds = kinds, Messages = prompts };
    }

    // The first line of the nearest game-build.txt at or above the folder, when it is a SHA-256.
    private static string? GameBuild(string folder)
    {
        for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
        {
            var file = Path.Combine(at.FullName, BuildFile);
            if (File.Exists(file))
            {
                var line = File.ReadLines(file).FirstOrDefault()?.Trim() ?? "";
                return line.Length == 64 && line.All(Uri.IsHexDigit) ? line.ToLowerInvariant() : null;
            }
        }
        return null;
    }
}
