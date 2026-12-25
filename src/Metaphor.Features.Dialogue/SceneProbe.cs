using System.Globalization;

namespace Metaphor.Features.Dialogue;

/// <summary>The scene descriptions' capture probe lines (#1019, dev mode: the message log's <c>capture</c> lines):
/// ids, line indexes and anchors only, never text, so a play-through shows every anchor firing. The report log already
/// has each line's label (<c>request kind=0 label=MES_e01_007_001_005</c>); these add which card was chosen and which
/// anchor each line of its scene put in effect.</summary>
public static class SceneProbe
{
    /// <summary>An entry's anchor: <c>box:&lt;label&gt;:&lt;showing&gt;</c> for a box, else its type
    /// (<c>orientation</c>, <c>card</c>, <c>recap</c>).</summary>
    public static string Anchor(SceneEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Type == "box" && entry.Label is { } label
            ? $"box:{SceneCards.Plain(label)}:{entry.Occurrence}"
            : entry.Type;
    }

    /// <summary>Where <paramref name="entries"/> are, for a flag's line (#2494): their anchors, then their ids in the card
    /// (<c>entry=cue:3</c>), which tell one of a movie's cues from another, and the time when one has it (<c>at=12.5</c>). An
    /// entry whose id is missing, or holds anything but letters, digits and <c>_ : . -</c>, goes by its anchor.</summary>
    public static string Places(IReadOnlyList<SceneEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var at = entries.Select(entry => entry.At).FirstOrDefault(time => time is not null);
        return $"anchor={string.Join(',', entries.Select(Anchor))} entry={string.Join(',', entries.Select(EntryId))}" +
               (at is { } seconds ? string.Create(CultureInfo.InvariantCulture, $" at={seconds:0.###}") : "");
    }

    /// <summary>The id <see cref="Places"/> writes for an entry.</summary>
    public static string EntryId(SceneEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Id is { Length: > 0 } id && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or ':' or '.' or '-')
            ? id
            : Anchor(entry);
    }

    /// <summary>What became of a scene's silent opening (#2495): <c>scene-opening scene=e01_007_001 summary=said</c>;
    /// <c>no-room</c> when the silence is too short for it, <c>voice</c> when a line or a voice came before it was said, and
    /// <c>cut</c> when one stopped it.</summary>
    public static string Opening(string scene, string summary) => $"scene-opening scene={scene} summary={summary}";

    /// <summary>A card was chosen as its scene's file compiled: <c>scene-card scene=e01_007_001 kind=evt
    /// anchors=orientation,box:MES_e01_007_001_005:1</c>.</summary>
    public static string Card(SceneCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        var kind = card.Kind == SceneKind.Movie ? "movie" : "evt";
        var anchors = card.Entries.Count == 0 ? "-" : string.Join(',', card.Entries.Select(Anchor));
        return $"scene-card scene={card.Scene} kind={kind} anchors={anchors}";
    }

    /// <summary>An event scene's message file compiled with no card: <c>scene-file scene=e01_001_001 card=none</c>. Without it the
    /// probe is silent for every scene that has no card, so a play-through could not list the scenes still to describe
    /// (#1019).</summary>
    public static string NoCard(string scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return $"scene-file scene={scene} card=none";
    }

    /// <summary>A line of the scene played: <c>scene-line scene=e01_007_001 line=005 showing=1
    /// anchor=box:MES_e01_007_001_005:1</c>, the anchor the line put in effect or <c>-</c>. The line index is what the
    /// label holds after the scene's name: <c>@MES_e01_007_001_001</c> to <c>_018</c> match the EVT's <c>Msg_</c>
    /// indices (docs/findings/event-and-scene-data-static.md, "Dialogue order").</summary>
    public static string Line(string scene, string label, int showing, SceneEntry? anchor)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(label);
        return $"scene-line scene={scene} line={LineIndex(scene, label)} showing={showing} " +
               $"anchor={(anchor is null ? "-" : Anchor(anchor))}";
    }

    /// <summary>A movie is over and its recap is in effect: <c>scene-movie-over scene=e01_002_001m anchor=recap</c>, or
    /// <c>anchor=-</c> when the card has none.</summary>
    public static string MovieOver(string scene, SceneEntry? recap) =>
        $"scene-movie-over scene={scene} anchor={(recap is null ? "-" : Anchor(recap))}";

    /// <summary>What <paramref name="label"/> holds after <paramref name="scene"/> and its underscore
    /// (<c>MES_e01_007_001_005</c> is <c>005</c>); <c>-</c> when nothing.</summary>
    public static string LineIndex(string scene, string label)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(label);
        var at = label.IndexOf(scene, StringComparison.OrdinalIgnoreCase);
        var rest = at < 0 ? "" : label[(at + scene.Length)..].TrimStart('_');
        return rest.Length == 0 ? "-" : rest;
    }
}
