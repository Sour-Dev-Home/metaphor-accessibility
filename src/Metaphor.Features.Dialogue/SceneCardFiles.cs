using System.Collections.Concurrent;
using System.Text.Json;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The scene cards on disk, kept current (#2494): every card is read once at start-up, and when a scene's event
/// file compiles, that scene's card file is looked at and read again if it changed, so an edited description is heard the
/// next time its scene starts, with no restart. It is added before the cards' other readers, so they all see the new
/// card; a scene already playing keeps the one it started with. A file that is gone, can't be read, isn't JSON (such as
/// one half written), has no entries or names another scene keeps the last good card, and is said to <c>problem</c> once
/// until the file changes again. A scene with no card yet gets one when its folder has the scene's name. Thread-safe.
/// </summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SceneDescriptions)]
public sealed class SceneCardFiles : IMessageFileObserver
{
    private readonly string folder;
    private readonly Action<string> problem;
    private readonly Func<string, string> readText;
    private readonly Lock gate = new();
    private readonly ConcurrentDictionary<string, SceneCard> cards = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Source> sources = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Reads every card under <paramref name="folder"/>; none when it is missing.</summary>
    /// <param name="folder">The scene cards folder.</param>
    /// <param name="problem">Told each file that can't be used, and why, with no local path.</param>
    /// <param name="readText">Reads a file's text; the disk's when omitted.</param>
    public SceneCardFiles(string folder, Action<string> problem, Func<string, string>? readText = null)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(problem);
        this.folder = folder;
        this.problem = problem;
        this.readText = readText ?? File.ReadAllText;
        if (!Directory.Exists(folder))
        {
            return;
        }
        // A folder named after its scene comes before a copy of it, whose name is longer.
        foreach (var scene in Directory.EnumerateDirectories(folder).OrderBy(path => path.Length).ThenBy(path => path, StringComparer.Ordinal))
        {
            var file = Path.Combine(scene, SceneCards.FileName);
            if (Stamp.Of(file) is not { } stamp)
            {
                continue;
            }
            var (card, bad, locked) = Read(file);
            var name = Path.GetFileName(scene);
            if (card is null)
            {
                // Under the folder's name, which is the scene's, so the file isn't said again until it changes.
                sources[name] = new(file, locked ? null : stamp, (stamp, bad!));
                Say(file, bad!);
            }
            else if (sources.ContainsKey(card.Scene) && !string.Equals(card.Scene, name, StringComparison.OrdinalIgnoreCase))
            {
                // A copy, such as an editor's backup: the folder with the scene's name is the one edits are read from.
                Say(file, "another folder has this scene's card");
            }
            else
            {
                cards[card.Scene] = card;
                sources[card.Scene] = new(file, stamp, null);
            }
        }
    }

    /// <summary>The cards by scene, live.</summary>
    public IReadOnlyDictionary<string, SceneCard> Cards => cards;

    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Path.Replace('\\', '/').Contains("event/", StringComparison.OrdinalIgnoreCase))
        {
            Refresh(Path.GetFileNameWithoutExtension(file.Path));
        }
    }

    private void Refresh(string scene)
    {
        lock (gate)
        {
            var known = sources.GetValueOrDefault(scene);
            var path = known?.File ?? Path.Combine(folder, scene, SceneCards.FileName);
            if (Stamp.Of(path) is not { } stamp || stamp == known?.Read)
            {
                return;
            }
            var (card, bad, locked) = Read(path);
            if (card is not null && card.Entries.Count == 0)
            {
                bad = "no entries";
            }
            else if (card is not null && !string.Equals(card.Scene, scene, StringComparison.OrdinalIgnoreCase))
            {
                bad = "it names another scene";
            }
            // A file that couldn't be read, such as one an editor holds open, is tried again at the next start.
            sources[scene] = new(path, locked ? known?.Read : stamp, bad is null ? null : (stamp, bad));
            if (bad is null)
            {
                cards[scene] = card!;
            }
            else if (known?.Said != (stamp, bad))
            {
                Say(path, bad);
            }
        }
    }

    private void Say(string file, string bad) =>
        problem($"{Path.GetFileName(Path.GetDirectoryName(file))}/{SceneCards.FileName}: {bad}");

    // The card, or what is wrong with the file. An I/O error is named by its type, since its message holds the full path.
    private (SceneCard? Card, string? Bad, bool Locked) Read(string file)
    {
        try
        {
            var card = SceneCards.Parse(readText(file), Path.GetFileName(Path.GetDirectoryName(file))!);
            return (card, card is null ? "not a JSON object" : null, false);
        }
        catch (JsonException exception)
        {
            return (null, exception.Message, false);
        }
        catch (InvalidOperationException)
        {
            return (null, "a field holds the wrong kind of value", false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, $"can't be read ({exception.GetType().Name})", true);
        }
    }

    // A card's file, the version of it last read, and the version last said to be wrong, with why.
    private sealed record Source(string File, Stamp? Read, (Stamp Version, string Why)? Said);

    // What a changed file is told by: its last write and its length.
    private readonly record struct Stamp(DateTime Written, long Length)
    {
        public static Stamp? Of(string file)
        {
            try
            {
                var info = new FileInfo(file);
                return info.Exists ? new(info.LastWriteTimeUtc, info.Length) : null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
