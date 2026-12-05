using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Metaphor.Core.Messages;

namespace Metaphor.ScriptTable;

/// <summary>One line of a scene. <paramref name="Source"/> is <c>evt</c> (an in-engine scene with a timeline),
/// <c>movie</c> (a <c>.usm</c> with the same id) or <c>msg-only</c>; <paramref name="Order"/> counts from 1 in timeline
/// order, then the message file's order for lines the timeline doesn't show; <paramref name="StartFrame"/> is the
/// <c>Msg_</c> command's start frame, null for a line with no timeline.</summary>
public sealed record ScriptRow(
    string Scene, string Source, int Order, string? Label, string? SpeakerId, string? SpeakerName, string? Text,
    int? StartFrame, string? Voice);

/// <summary>One command of an <c>evt</c> scene's timeline (#1016): <paramref name="Order"/> counts from 1 in start-frame
/// order, <paramref name="Index"/> is the command's place in the file (from 0); <paramref name="Line"/> is a
/// <c>Msg_</c>'s line index, the <c>n</c> of the script table's label <c>MES_&lt;scene&gt;_&lt;n&gt;</c>. Frames, not
/// seconds; what the codes do is in docs/findings/event-and-scene-data-static.md.</summary>
public sealed record TimelineRow(
    string Scene, int Order, int Index, string Code, [property: JsonPropertyName("object")] int ObjectId,
    int StartFrame, int Duration, int? Line);

/// <summary>The counts the table's summary gives.</summary>
public sealed record ScriptSummary(
    IReadOnlyDictionary<string, int> ScenesBySource, int Lines, int WithTiming, int WithSpeaker, int WithVoice,
    int MessagesNotInTimeline, int TimelineLinesWithNoMessage, int UnreadableFiles, int TimelineCommands);

/// <summary>The table's rows, scene by scene in id order, the <c>evt</c> scenes' commands in the same scene order, and
/// the summary.</summary>
public sealed record ScriptTableResult(IReadOnlyList<ScriptRow> Rows, IReadOnlyList<TimelineRow> Timeline, ScriptSummary Summary);

/// <summary>Which scene ids to keep: comma-separated patterns where <c>*</c> is any run and <c>?</c> one character;
/// none keeps every scene.</summary>
public sealed class SceneFilter
{
    private readonly Regex[] patterns;

    private SceneFilter(Regex[] patterns) => this.patterns = patterns;

    public static SceneFilter Parse(string? patterns) => new(
        [.. (patterns ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => new Regex(
                "^" + Regex.Escape(p).Replace(@"\*", ".*", StringComparison.Ordinal).Replace(@"\?", ".", StringComparison.Ordinal) + "$",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))]);

    public bool Keeps(string scene) => patterns.Length == 0 || patterns.Any(p => p.IsMatch(scene));
}

/// <summary>Builds the cutscene script table (#1015) from the game's files: each scene's lines from
/// <c>&lt;lang&gt;/message/event/&lt;id&gt;.msg</c> (parsed by <see cref="MessageLibrary"/>), put in order by the
/// scene's <c>COMMON/event/**/&lt;id&gt;.EVT</c> timeline when there is one. A <c>Msg_</c> line index <c>n</c> names
/// <c>MES_&lt;id&gt;_&lt;n, three digits&gt;</c> (docs/findings/event-and-scene-data-static.md). Text is cleaned as
/// the mod cleans it for speech; speakers are named through <c>CharaID.bin</c> and <c>CharaName.msg</c> as
/// <see cref="GameNames"/> names them, with no story flag set and no typed name.</summary>
public static class ScriptTableBuilder
{
    private const string CharaIdPath = "COMMON/init/data/CharaID.bin";
    internal const string EventFolder = "COMMON/event/";
    private const string MovieFolder = "COMMON/movie/event/";

    public static ScriptTableResult Build(IGameFiles files, string language, SceneFilter scenes)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(scenes);
        var messageFolder = language + "/message/event/";
        var evts = new Dictionary<string, string>(StringComparer.Ordinal);
        var msgs = new Dictionary<string, string>(StringComparer.Ordinal);
        var movies = new HashSet<string>(StringComparer.Ordinal);
        // In path order, so which of two same-named files wins doesn't depend on how the source lists them.
        foreach (var path in files.Paths.Order(StringComparer.Ordinal))
        {
            if (path.StartsWith(EventFolder, StringComparison.Ordinal) && SceneOf(path, ".EVT") is { } evt)
            {
                evts.TryAdd(evt, path);
            }
            else if (path.StartsWith(messageFolder, StringComparison.Ordinal) && SceneOf(path, ".msg") is { } msg)
            {
                // Daily, follower and quest scenes keep their lines a folder down (daily/, follower/, quest/), like
                // their EVTs; no name repeats across the folders on build 548ddc95…, and the first one found wins.
                msgs.TryAdd(msg, path);
            }
            else if (path.StartsWith(MovieFolder, StringComparison.Ordinal) && SceneOf(path, ".usm") is { } movie)
            {
                movies.Add(movie);
            }
        }
        var ids = evts.Keys.Union(msgs.Keys).Where(scenes.Keeps).Order(StringComparer.Ordinal).ToList();
        var names = NameFiles(files, language);
        var read = files.Read([.. ids.SelectMany(id => new[] { evts.GetValueOrDefault(id), msgs.GetValueOrDefault(id) }).OfType<string>()]);
        var rows = new List<ScriptRow>();
        var timelineRows = new List<TimelineRow>();
        var bySource = new Dictionary<string, int>(StringComparer.Ordinal);
        int notInTimeline = 0, noMessage = 0, unreadable = 0;
        foreach (var id in ids)
        {
            var hasMsg = msgs.TryGetValue(id, out var msgPath);
            var messages = hasMsg && read.TryGetValue(msgPath!, out var msgBytes)
                ? MessageLibrary.Parse(Decode(msgBytes))
                : [];
            unreadable += hasMsg && !read.ContainsKey(msgPath!) ? 1 : 0;
            var hasEvt = evts.TryGetValue(id, out var evtPath);
            var commands = hasEvt && read.TryGetValue(evtPath!, out var evtBytes)
                ? EvtTimeline.Commands(evtBytes)
                : null;
            var timeline = commands?.Where(c => c.Line is not null).Select(c => new TimedLine(c.StartFrame, c.Line!.Value)).ToList();
            timelineRows.AddRange((commands ?? []).Select((c, n) =>
                new TimelineRow(id, n + 1, c.Index, c.Code, c.ObjectId, c.StartFrame, c.Duration, c.Line)));
            // A compressed or damaged EVT leaves its scene untimed; the summary says how many.
            unreadable += hasEvt && timeline is null ? 1 : 0;
            var source = timeline is not null ? "evt" : movies.Contains(id) ? "movie" : "msg-only";
            var before = rows.Count;
            if (timeline is not null)
            {
                var byLabel = messages.GroupBy(m => m.Label, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
                foreach (var line in timeline)
                {
                    var label = string.Create(CultureInfo.InvariantCulture, $"MES_{id}_{line.LineIndex:D3}");
                    var message = byLabel.GetValueOrDefault(label);
                    noMessage += message is null ? 1 : 0;
                    rows.Add(names.Row(id, source, rows.Count - before + 1, label, message, line.StartFrame));
                }
                var shown = timeline.Select(line => string.Create(CultureInfo.InvariantCulture, $"MES_{id}_{line.LineIndex:D3}"))
                    .ToHashSet(StringComparer.Ordinal);
                foreach (var message in messages.Where(m => !shown.Contains(m.Label)))
                {
                    notInTimeline++;
                    rows.Add(names.Row(id, source, rows.Count - before + 1, message.Label, message, null));
                }
            }
            else
            {
                foreach (var message in messages)
                {
                    rows.Add(names.Row(id, source, rows.Count - before + 1, message.Label, message, null));
                }
            }
            if (rows.Count > before)
            {
                bySource[source] = bySource.GetValueOrDefault(source) + 1;
            }
        }
        var summary = new ScriptSummary(
            bySource, rows.Count, rows.Count(r => r.StartFrame is not null), rows.Count(r => r.SpeakerName is not null),
            rows.Count(r => r.Voice is not null), notInTimeline, noMessage, unreadable, timelineRows.Count);
        return new(rows, timelineRows, summary);
    }

    // The scene id of a file named <id><extension> (extension in any case), or null.
    internal static string? SceneOf(string path, string extension)
    {
        var name = path[(path.LastIndexOf('/') + 1)..];
        return name.Length > extension.Length && name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? name[..^extension.Length]
            : null;
    }

    // Message files are UTF-8, some with a byte order mark.
    internal static string Decode(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static RowMaker NameFiles(IGameFiles files, string language)
    {
        var termFiles = GameTerms.Steam18330018.Select(shape => language + "/" + shape.File).ToList();
        var nameFile = language + "/message/CharaName.msg";
        var read = files.Read([CharaIdPath, nameFile, .. termFiles]);
        var library = new MessageLibrary();
        if (read.TryGetValue(nameFile, out var names))
        {
            library.Compiled(Decode(names));
        }
        var positions = new MessageFilePositions(GameTerms.Steam18330018);
        foreach (var file in termFiles.Where(read.ContainsKey))
        {
            positions.Observe(new MessageFileCompiled(file, 0, Decode(read[file])));
        }
        return new RowMaker(new GameNames(new CharacterTable(read.GetValueOrDefault(CharaIdPath)), library), positions);
    }
}
