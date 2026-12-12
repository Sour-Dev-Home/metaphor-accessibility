using System.Globalization;
using System.Text;
using Metaphor.CpkExtract;
using Metaphor.Features.Field;
using Metaphor.ScriptTable;

namespace Metaphor.ChoiceCatalogue;

/// <summary>The choice catalogue's command line (#1946). From the game's files it reads every <c>.msg</c> under
/// <c>--messages</c> (one language's decompiled message files), every <c>.cnut</c> under <c>--scripts</c> and every
/// <c>.EVT</c> under <c>--events</c> (extracted with Metaphor.CpkExtract), and the logs under <c>--sessions</c> when
/// given; it takes the game build from the <c>game-build.txt</c> nearest above the messages and writes
/// <see cref="Catalogue.RelativePath"/> and <see cref="ChoicePage.RelativePath"/>. With <c>--page</c> alone it re-reads
/// the committed catalogue and rewrites both against the mod. Ids and counts, never message text. Errors name the rule,
/// never a local path.</summary>
public static partial class ChoiceCatalogueCommand
{
    private const string BuildFile = "game-build.txt";

    // The largest message file and script on build 548ddc95 are a few MB; this keeps a damaged file from asking for more.
    private const long MaxFileSize = 64L * 1024 * 1024;

    private const string Usage =
        "usage: choice-catalogue --messages <folder> --scripts <folder> --events <folder> [--sessions <folder>]\n" +
        "       choice-catalogue --page\n" +
        "  --messages  one language's decompiled .msg files (extracted/<dir>/EN), under a folder holding game-build.txt.\n" +
        "  --scripts   the .cnut files, --events the .EVT files, extracted with Metaphor.CpkExtract.\n" +
        "  --sessions  a folder of play-session folders; without it the sessions seen are kept from the catalogue.\n" +
        "  --page      re-render the page and the statuses from the committed catalogue, with no game files.\n" +
        "  Writes " + Catalogue.RelativePath + " and " + ChoicePage.RelativePath + ".";

    /// <summary>Runs the command; returns the exit code (0 done, 1 a file couldn't be read, 2 usage or a refused
    /// path).</summary>
    public static int Run(string[] args, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var options = Options(args);
        var pageOnly = args is ["--page"];
        if (!pageOnly && (options is null || !options.ContainsKey("--messages") || !options.ContainsKey("--scripts")
                || !options.ContainsKey("--events")))
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var catalogueFile = Path.GetFullPath(Path.Combine(root, Catalogue.RelativePath));
            var pageFile = Path.GetFullPath(Path.Combine(root, ChoicePage.RelativePath));
            OutputGuard.EnsureInside(Path.GetFullPath(Path.Combine(root, "data")), catalogueFile);
            OutputGuard.EnsureInside(Path.GetFullPath(Path.Combine(root, "docs")), pageFile);
            var previous = File.Exists(catalogueFile) ? Catalogue.Read(File.ReadAllText(catalogueFile)) : null;
            Catalogue catalogue;
            if (pageOnly)
            {
                if (previous is null)
                {
                    error.WriteLine("no catalogue to re-render: run with the game's files first");
                    return 2;
                }
                catalogue = previous;
            }
            else if (Build(options!, previous, currentDirectory, output, error, out var built) is { } failed)
            {
                return failed;
            }
            else
            {
                catalogue = built!;
            }
            var routes = ChoiceRoutes.Load(Path.Combine(root, "src"));
            catalogue = catalogue.WithStatuses(routes);
            Directory.CreateDirectory(Path.GetDirectoryName(catalogueFile)!);
            File.WriteAllText(catalogueFile, catalogue.Write());
            File.WriteAllText(pageFile, ChoicePage.Render(catalogue, routes));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{catalogue.Choices.Count} choices: {Count(catalogue, ChoiceStatus.Voiced)} voiced, {Count(catalogue, ChoiceStatus.Unvoiced)} unvoiced, {Count(catalogue, ChoiceStatus.Unknown)} unknown"));
            output.WriteLine($"written to {Catalogue.RelativePath} and {ChoicePage.RelativePath}");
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

    private static int? Build(
        Dictionary<string, string> options, Catalogue? previous, string currentDirectory, TextWriter output, TextWriter error, out Catalogue? catalogue)
    {
        catalogue = null;
        // Without a trailing separator, so the language is the folder's own name.
        string Full(string key) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(options[key], currentDirectory));
        var (messages, scripts, events) = (Full("--messages"), Full("--scripts"), Full("--events"));
        var sessions = options.ContainsKey("--sessions") ? Full("--sessions") : null;
        if (!Directory.Exists(messages) || !Directory.Exists(scripts) || !Directory.Exists(events)
            || (sessions is not null && !Directory.Exists(sessions)))
        {
            error.WriteLine("a --messages, --scripts, --events or --sessions folder doesn't exist");
            return 2;
        }
        if (GameBuild(messages) is not { } build)
        {
            error.WriteLine("no game-build.txt above the --messages folder: keep the one extracted/ holds");
            return 2;
        }
        var found = new List<ChoiceMessage>();
        var labels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (relative, file) in Files(messages, "*.msg"))
        {
            found.AddRange(ChoiceMessages.Scan(relative, File.ReadAllText(file, Encoding.UTF8)));
            labels.UnionWith(Labels(File.ReadLines(file, Encoding.UTF8)));
        }
        var choiceIds = found.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var read = new List<(string, IReadOnlyList<SquirrelFunction>)>();
        foreach (var (relative, file) in Files(scripts, "*.cnut"))
        {
            if (SquirrelScript.Read(File.ReadAllBytes(file)) is not { } functions)
            {
                error.WriteLine("a script couldn't be read as compiled Squirrel 3");
                return 1;
            }
            read.Add((relative, functions));
        }
        var inScripts = ScriptChoiceSites.Find(read, choiceIds);
        var inEvents = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var variants = EventVariants(choiceIds);
        int withoutMessage = 0, commands = 0;
        foreach (var (_, file) in Files(events, "*.EVT"))
        {
            var scene = Path.GetFileNameWithoutExtension(file);
            if (EvtTimeline.ChoiceLines(File.ReadAllBytes(file)) is not { } lines)
            {
                error.WriteLine("an event timeline couldn't be read as an EVT");
                return 1;
            }
            commands += lines.Count;
            foreach (var (_, line) in lines)
            {
                // A Msg_ line index n names MES_<scene>_<n, three digits> (docs/findings/event-and-scene-data-static.md).
                var label = string.Create(CultureInfo.InvariantCulture, $"MES_{scene}_{line:D3}");
                IEnumerable<string> shown = choiceIds.Contains(label) ? [label]
                    : !labels.Contains(label) && variants.TryGetValue(label, out var forms) ? forms
                    : [];
                withoutMessage += labels.Contains(label) || shown.Any() ? 0 : 1;
                foreach (var id in shown)
                {
                    if (!inEvents.TryGetValue(id, out var set))
                    {
                        inEvents[id] = set = new(StringComparer.Ordinal);
                    }
                    set.Add(scene);
                }
            }
        }
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{read.Count} scripts, {inScripts.Sites.Count} choices named at a call; {commands} event choice commands, {inEvents.Count} choices put up by one"));
        var (sessionCount, seen) = sessions is null
            ? (previous?.Sessions, previous?.Choices.Where(c => c.Sessions > 0)
                .ToDictionary(c => c.Id, c => ((IReadOnlySet<ChoiceRoute>)c.Seen.ToHashSet(), c.Sessions), StringComparer.Ordinal))
            : Counted(sessions);
        catalogue = new Catalogue(1946, build, Path.GetFileName(messages), sessionCount, inScripts.SelectByIdCalls, withoutMessage,
        [
            .. found.OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => new Choice(
                c.Id, c.File, c.Options,
                inScripts.Sites.TryGetValue(c.Id, out var sites) ? sites : [],
                inEvents.TryGetValue(c.Id, out var scenes) ? [.. scenes] : [],
                inScripts.Constants.GetValueOrDefault(c.Id),
                seen is not null && seen.TryGetValue(c.Id, out var s) ? [.. s.Routes.Order()] : [],
                seen is not null && seen.TryGetValue(c.Id, out var n) ? n.Sessions : 0,
                ChoiceStatus.Unknown)),
        ], inScripts.SelectByIdScripts);
        return null;
    }

    private static (int?, IReadOnlyDictionary<string, (IReadOnlySet<ChoiceRoute> Routes, int Sessions)>?) Counted(string sessions)
    {
        var (count, seen) = SessionChoices.Count(sessions);
        return (count, seen);
    }

    // Every file under the folder with the pattern, by path relative to it with forward slashes, in ordinal order.
    private static IEnumerable<(string Relative, string File)> Files(string folder, string pattern)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var file in Directory.EnumerateFiles(folder, pattern, options).Order(StringComparer.Ordinal))
        {
            if (new FileInfo(file).Length > MaxFileSize)
            {
                throw new IOException("too large");
            }
            yield return (Path.GetRelativePath(folder, file).Replace('\\', '/'), file);
        }
    }

    /// <summary>The choices of a scene's message variants by the label its timeline names: a scene <c>S</c> whose lines
    /// are in files <c>S_vvv.msg</c> labels line <c>n</c> of variant <c>vvv</c> <c>MES_S_vvv_nnn</c>, while its timeline
    /// names <c>MES_S_nnn</c>, which no file declares (daily events on build 548ddc95,
    /// docs/findings/choice-catalogue.md). Which variant shows is <c>[NEEDS VERIFICATION]</c>, so each is listed.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> EventVariants(IEnumerable<string> choiceIds)
    {
        ArgumentNullException.ThrowIfNull(choiceIds);
        return choiceIds.Select(id => (Id: id, Match: Variant().Match(id))).Where(x => x.Match.Success)
            .GroupBy(x => x.Match.Groups["scene"].Value + "_" + x.Match.Groups["line"].Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.Select(x => x.Id).Order(StringComparer.Ordinal)], StringComparer.Ordinal);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^(?<scene>MES_.+)_\d{3}_(?<line>\d{3})$")]
    private static partial System.Text.RegularExpressions.Regex Variant();

    // Every message label a file declares, choice or not.
    private static IEnumerable<string> Labels(IEnumerable<string> lines) =>
        lines.Where(line => line.StartsWith('@'))
            .Select(line => line[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "")
            .Where(label => label.Length > 0);

    private static Dictionary<string, string>? Options(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--messages" or "--scripts" or "--events" or "--sessions" && i + 1 < args.Length
                && !options.ContainsKey(args[i]))
            {
                options[args[i]] = args[++i];
                continue;
            }
            return args is ["--page"] ? options : null;
        }
        return options;
    }

    private static int Count(Catalogue catalogue, ChoiceStatus status) => catalogue.Choices.Count(c => c.Status == status);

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
