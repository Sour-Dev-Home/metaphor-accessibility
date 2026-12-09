using System.Text.RegularExpressions;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Says the subtitles of animated cutscenes (#888), which reach none of the dialogue hooks: the lines of the
/// event file compiled last, in file order, one more each time the subtitle layout fades a line out. The first fade
/// says the first two lines, the one fading and the one coming in, so every line is said once. Queued, with no speaker,
/// through the dialogue's speech and history.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018), from the Debug logs of 2026-11-22 and 23
/// (docs/findings/anime-movie-subtitles-skip-dialogue-hooks.md): the opening movie's file, <c>e01_001_001.msg</c> (25
/// lines), compiled before the movie, and <c>AnimeMovieSubtitleMessageLayout</c> played animation 1032 as each line
/// faded out, 24 times. Still <c>[NEEDS VERIFICATION]</c>, for its by-ear session: that the layout shows a file's lines
/// in order with none skipped, that no other event file compiles while a movie plays, whether the layout shows a
/// speaker, and how the lines line up with the movie's voice. A skipped movie plays no more fades; the next event file
/// to compile starts from its first line.</remarks>
[FeatureSetting<DialogueFeature>(DialogueFeature.MovieSubtitles)]
public sealed partial class MovieSubtitles : ILayoutAnimationObserver, IMessageFileObserver
{
    /// <summary>The animated cutscenes' subtitle layout class.</summary>
    public const string Layout = "AnimeMovieSubtitleMessageLayout@ui@app";

    /// <summary>The animation the layout plays as a line fades out.</summary>
    public const int LineFadesOut = 1032;

    private readonly DialogueAnnouncer dialogue;
    private readonly Func<bool> on;
    private readonly Func<VoiceLanguage> voiceLanguage;
    private readonly Func<TextLanguage> textLanguage;
    private readonly Action<string>? note;
    private readonly Lock gate = new();
    private List<GameMessage>? lines;
    private int next;

    /// <param name="dialogue">Where the lines are said and recorded.</param>
    /// <param name="on">Whether the lines are said now; off, they still count, so the place in the movie is kept.</param>
    /// <param name="voiceLanguage">The voice language now.</param>
    /// <param name="textLanguage">The text language now, which the subtitles are in (#1178); unknown counts as English.
    /// The lines are said only when the voice speaks another language (#1150); with the voice in the text's language, or
    /// an unknown voice, they are not.</param>
    /// <param name="note">Where each movie's first fade notes the two languages and whether its lines are said, for a
    /// session's log; null writes nothing.</param>
    public MovieSubtitles(
        DialogueAnnouncer dialogue, Func<bool> on, Func<VoiceLanguage> voiceLanguage, Func<TextLanguage> textLanguage,
        Action<string>? note = null)
    {
        this.dialogue = dialogue ?? throw new ArgumentNullException(nameof(dialogue));
        this.on = on ?? throw new ArgumentNullException(nameof(on));
        this.voiceLanguage = voiceLanguage ?? throw new ArgumentNullException(nameof(voiceLanguage));
        this.textLanguage = textLanguage ?? throw new ArgumentNullException(nameof(textLanguage));
        this.note = note;
    }

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [Layout];

    // The three movies' files are event scenes named like e01_001_001.msg; so are the event scenes the dialogue
    // window shows, which play no subtitle fades.
    [GeneratedRegex(@"^e\d+_\d+_\d+\.msg$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EventScene();

    /// <summary>An event scene's file becomes the one the next fades read, from its first line; any other file is
    /// ignored.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var name = file.Path.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        if (!EventScene().IsMatch(name))
        {
            return;
        }
        var parsed = MessageLibrary.Parse(file.Source);
        lock (gate)
        {
            lines = parsed;
            next = 0;
        }
    }

    /// <summary>A line fading out says the line coming in, and on the first fade the one going out before it.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout != Layout || played.Animation != LineFadesOut)
        {
            return;
        }
        var due = new List<GameMessage>(2);
        bool first;
        lock (gate)
        {
            if (lines is null)
            {
                return;
            }
            first = next == 0;
            var end = Math.Min(lines.Count, first ? 2 : next + 1);
            for (; next < end; next++)
            {
                due.Add(lines[next]);
            }
        }
        var voice = voiceLanguage();
        var text = textLanguage();
        var differ = voice != VoiceLanguage.Unknown && !voice.Speaks(text);
        if (first)
        {
            note?.Invoke($"voice={voice} text={text} said={(differ ? 1 : 0)}");
        }
        // Off, or the voice in the text's language (or unknown): they still count, so the place in the movie is kept.
        if (!on() || !differ)
        {
            return;
        }
        foreach (var line in due)
        {
            dialogue.Show(null, line.Text, interrupt: false);
        }
    }
}
