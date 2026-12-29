using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Knows the question of a yes/no dialog the game opens without a select window, such as the settings pages'
/// (#562).</summary>
public interface IYesNoQuestion
{
    /// <summary>The label of the message the yes/no dialog now opening asks, or null when it's unknown; given once.
    /// </summary>
    string? TakeQuestion();
}

/// <summary>Speaks a yes/no dialog (#549), such as the name-entry confirmation: on entering it and on each focus move,
/// "choice, n of 2", each cutting off the last. The choice's text is the line of the game's yes/no choice message at the
/// cursor's index, looked up at run time (<see cref="MessageLibrary"/>), or the position alone when it's missing. A
/// dialog the game opens outside its scripts' choices, such as the name entry's and the difficulty list's, says its
/// text first, once, in the same announcement as the first focus (#569), as does one whose question
/// <see cref="IYesNoQuestion"/> knows (#562). The game shows its other system choices on the same screen, such as the one
/// after a lost battle (#2098, docs/findings/mine-questions-and-prompts-static.md): their rows are the lines of their own
/// message that the screen's row numbers give (<see cref="ChoiceIdRows.SystemChoice"/>), or the position alone when the
/// line can't be told, never "Yes" or "No". Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 the name-entry confirmation takes its choices from <c>System_Choice_YESNO</c>, Yes then
/// No, and index 0 accepted the name (docs/raw-sources/yes-no-dialog-labels-2026-11-20.md). The settings confirmations
/// (#562) were heard as "Yes" and "No" too (#562's comments, 2026-11-21); whether every dialog of this class uses that
/// message is <c>[NEEDS VERIFICATION]</c>. The name entry and
/// the difficulty list open theirs through the select window call with their prompt's label, and the scripts' choices
/// go through the same call (docs/raw-sources/yes-no-dialog-text-2026-11-20.md).</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.Menus)]
public sealed partial class YesNoDialogFocus : IScreenObserver, IChoiceRequestObserver, ISelectRequestObserver
{
    /// <summary>A yes/no dialog: its choice's class on build 548ddc95, from its run-time type information
    /// (docs/raw-sources/screen-class-session-2026-11-17.md, yes-no-dialog-labels-2026-11-20.md). The game shows it
    /// outside the menus too, in conversations (docs/raw-sources/menus-open-session6-2026-11-17.md) and after New
    /// Game's difficulty list (docs/findings/difficulty-select-shared-cursor.md).</summary>
    public static Screen Screen { get; } = new("Yes or no", CursorScreens.YesNoDialogClass, OutsideMenus: true);

    /// <summary>The Equipment screen's "strongest equipment" confirmation, a yes/no of its own class that opens with no
    /// select window (#1452 quotes the log; 2026-12-03 by-ear session, game build 548ddc95, Steam 18330018: the log resolved
    /// <c>MainMenu_Equip_24</c> "Change equipment?" at 2491604 ms, then the cursor on this class with count 2). Its
    /// choices are spoken as the yes/no dialog's are; whether they are <c>System_Choice_YESNO</c>'s is
    /// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public static Screen ClassChange { get; } = new("Change equipment", CursorScreens.EquipClassChangeConfirmClass);

    // The label of that dialog's question, fetched as it opens.
    private const string ClassChangeQuestion = "MainMenu_Equip_24";

    // The message whose lines are the choices in cursor order, and how many there are, on build 548ddc95
    // (docs/raw-sources/yes-no-dialog-labels-2026-11-20.md).
    private const string ChoicesLabel = "System_Choice_YESNO";
    private const int ChoiceCount = 2;

    // The kind of select window that shows on this screen; a reply choice's is 0 (SelectWindowChoices).
    private const int SystemKind = 1;

    // A line of the dialog's text that starts with this marks a note: the name confirmation's "*You will name the
    // protagonist later." is read "Note: You will name the protagonist later." (the maintainer's wording, #569,
    // 2026-11-20). Only the dialog texts read here are changed this way, not the game's other text.
    private const char NoteMarker = '*';
    private const string NoteWord = "Note: ";

    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly IYesNoQuestion? questions;
    private readonly Lock gate = new();

    // The scripts' last choice, whose select window call comes next and whose prompt they already speak.
    private ChoiceRequested? scripted;

    // The label of the text the next yes/no dialog to open shows, until it opens or another screen does.
    private string? pendingText;

    // The next dialog opened from a scripts' choice, whose prompt is being spoken: its first focus waits its turn.
    private bool afterScriptsPrompt;

    // The message of the next dialog's choices, when its window said one, and of the open one's.
    private string? pendingChoices;
    private string? openChoices;

    // The open dialog's question as said (null when none or private), its focused answer and its last line said.
    private string? openQuestion;
    private string? lastAnswer;
    private string? lastSaid;

    // The cursor can tell an answer again just after a dialog opens: 4 ms after for the difficulty list's, 270 and
    // then 279 ms for the name entry's (docs/findings/yes-no-dialog-tells-its-answer-again.md). Said again, the answer
    // cut the question off (#2520), so one told this soon after the last is dropped.
    private const long SameOpeningMilliseconds = 500;

    // The answer last said with a question, always with its "of total" (#664), and when the cursor last told it; null
    // once another line is said.
    private (string Answer, long At)? asked;

    /// <summary>The mod's clock, in milliseconds, which times how soon the same answer is told again; without one, no
    /// answer counts as told again.</summary>
    public Func<long>? Clock { get; init; }

    public YesNoDialogFocus(IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner)
        : this(messages, announcer, cleaner, null)
    {
    }

    /// <summary>A focus that asks <paramref name="questions"/>, when given, for the question of a dialog opened without
    /// a select window.</summary>
    public YesNoDialogFocus(
        IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, IYesNoQuestion? questions)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.questions = questions;
    }

    /// <summary>Notes a choice the game's scripts opened, so its select window isn't given the prompt again.</summary>
    public void Observe(ChoiceRequested choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        lock (gate)
        {
            scripted = choice;
        }
    }

    /// <summary>Keeps the prompt's label of a yes/no select window opened outside the scripts' choices, for when the
    /// dialog opens.</summary>
    public void Observe(SelectRequested window)
    {
        ArgumentNullException.ThrowIfNull(window);
        lock (gate)
        {
            var fromScripts = scripted is { } choice &&
                choice.PromptLabel == window.PromptLabel && choice.ChoiceLabel == window.ChoiceLabel;
            scripted = null;
            var other = window.Kind == SystemKind && window.ChoiceLabel != ChoicesLabel ? window.ChoiceLabel : null;
            var shownHere = other is not null || window.ChoiceLabel == ChoicesLabel;
            pendingText = !fromScripts && shownHere ? window.PromptLabel : null;
            afterScriptsPrompt = fromScripts && shownHere;
            pendingChoices = shownHere ? window.ChoiceLabel : null;
        }
    }

    /// <summary>Speaks the focus when a yes/no dialog is entered or its focus moves, after the dialog's text when it is
    /// entered and the text is known.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        string? textLabel = null;
        string? choices;
        var newWindow = false;
        var waitsItsTurn = false;
        if (change.Change == ScreenChange.Entered)
        {
            lock (gate)
            {
                textLabel = change.Screen == Screen ? pendingText : change.Screen == ClassChange ? ClassChangeQuestion : null;
                waitsItsTurn = change.Screen == Screen && afterScriptsPrompt;
                newWindow = pendingChoices is not null;
                // Told again with no new window, it is still the same choice.
                openChoices = change.Screen != Screen ? null : pendingChoices ?? (JustAsked() ? openChoices : null);
                pendingText = null;
                pendingChoices = null;
                afterScriptsPrompt = false;
            }
            // Asked even for a scripts' choice, so no source keeps a question past the dialog; that choice's prompt is
            // spoken already (DialogueChoices), so it takes none (#1578).
            if (change.Screen == Screen && questions?.TakeQuestion() is { } question && !waitsItsTurn)
            {
                textLabel ??= question;
            }
        }
        lock (gate)
        {
            choices = change.Screen == Screen ? openChoices : null;
        }
        var named = false;
        var heading = textLabel is null ? null : Text(textLabel, out named);
        var answer = Answer(change, choices);
        // A move can leave out the "of total" the first focus had (#664), so the two are compared with it.
        var whole = Answer(change with { SayPositions = true }, choices)?.Text;
        if (heading is null && !newWindow && ToldAgain(whole))
        {
            return;
        }
        var said = answer is not null && change.Change == ScreenChange.Entered
            ? answer with { Text = ListFocus.Headed(heading, answer.Text) }
            : answer;
        Remember(change, answer?.Text, said?.Text, named ? null : heading, heading is null ? null : whole);
        if (said is not null)
        {
            // The typed name is personal: spoken, recorded by its length only (#585).
            said = named && change.Change == ScreenChange.Entered ? said with { Private = true } : said;
            // After a scripts' choice spoke the prompt and "Choice, N options" (DialogueChoices, #82), the first focus queues
            // behind them instead of cutting them off (the save prompt, heard 2026-11-21); later moves cut off as usual.
            announcer.Announce(waitsItsTurn ? said with { Interrupt = false } : said);
        }
    }

    // The focused answer and its position. With no window seen, more rows than Yes and No have is some other choice.
    private Announcement? Answer(ScreenEvent change, string? choices) =>
        change.Screen == Screen && (choices is null ? change.Total > ChoiceCount : choices != ChoicesLabel)
            ? SystemRow(change, choices)
            : ListFocus.Of(
                change, change.Screen == ClassChange ? ClassChange : Screen, null, ChoiceCount,
                index => MessageLines.Line(messages, cleaner, ChoicesLabel, index));

    // A row of a system choice that isn't Yes and No: its line of the message, when known, and its position.
    private Announcement? SystemRow(ScreenEvent change, string? choices)
    {
        if (change.Change == ScreenChange.Left || change.Index < 0)
        {
            return null;
        }
        var lines = choices is null ? [] : MessageLines.All(messages, cleaner, choices);
        var row = ChoiceIdRows.LineOf(change.Index, change.RowId, change.Total ?? 0, lines.Count) is { } line && line < lines.Count
            ? lines[line] : null;
        return new Announcement(change.Positioned(row), Interrupt: true) { Kind = SpeechKind.Navigation };
    }

    /// <summary>What the repeat binding says for <paramref name="row"/>, the focused row's last line (#1578): while that
    /// line is this dialog's, its question and then the focused answer; else <paramref name="row"/> as it is. A question
    /// holding the typed name is never given (#585).</summary>
    public string? Repeat(string? row)
    {
        lock (gate)
        {
            return row is not null && openQuestion is { } question && row == lastSaid
                ? ListFocus.Headed(question, lastAnswer!)
                : row;
        }
    }

    // Whether this is only the answer just said with its question, told again. The wait starts over.
    private bool ToldAgain(string? answer)
    {
        lock (gate)
        {
            if (answer is null || asked?.Answer != answer || !JustAsked())
            {
                return false;
            }
            asked = (answer, Clock?.Invoke() ?? 0);
            return true;
        }
    }

    // Whether a question was said, or its answer told again, just now. Called inside the gate.
    private bool JustAsked() => asked is { } last && Clock is not null && Clock() - last.At <= SameOpeningMilliseconds;

    // Keeps the open dialog's question, its last line said and its focused answer, for Repeat.
    private void Remember(ScreenEvent change, string? answer, string? said, string? heading, string? askedAnswer)
    {
        if (change.Screen != Screen && change.Screen != ClassChange)
        {
            return;
        }
        lock (gate)
        {
            // A dialog left, or a focus outside its two answers, has no question to repeat.
            openQuestion = answer is null ? null : change.Change == ScreenChange.Entered ? heading : openQuestion;
            lastAnswer = answer;
            lastSaid = said;
            asked = askedAnswer is null ? null : (askedAnswer, Clock?.Invoke() ?? 0);
        }
    }

    // The message's lines cleaned and joined, a note line starting "Note:", or null when it has no text.
    // The name confirmation's <V 0> is the name just typed (#850); the game fills it in protected code, so the mod says
    // the name the name entry read. Any other dialog's <V n> keeps the cleaner's stand-in.
    private string? Text(string label, out bool namedByTyped)
    {
        var name = label.StartsWith(NameEntryPrefix, StringComparison.Ordinal) ? TypedName?.Invoke() : null;
        var filled = false;
        string Clean(string line)
        {
            if (name is null || !NameTag().IsMatch(line))
            {
                return cleaner.Clean(line);
            }
            filled = true;
            return string.Join($" {name} ", NameTag().Split(line).Select(cleaner.Clean)).Trim();
        }
        var lines = (messages.Find(label)?.Text ?? "").Split('\n')
            .Select(Clean)
            .Where(line => line.Length > 0)
            .Select(line => line[0] == NoteMarker ? NoteWord + line[1..].TrimStart() : line);
        var text = SpaceBeforePunctuation().Replace(string.Join(" ", lines), "$1");
        namedByTyped = filled;
        return text.Length > 0 ? text : null;
    }

    /// <summary>The name last typed on the name entry screen, or null when none is known (#850); said in place of
    /// <c>&lt;V 0&gt;</c> in the name confirmation's question.</summary>
    public Func<string?>? TypedName { get; init; }

    // The labels of the name entry's messages, such as the confirmation's System_NameEntry_08 (as seen in the dialog's
    // text lookups, docs/raw-sources/yes-no-dialog-text-2026-11-20.md).
    private const string NameEntryPrefix = "System_NameEntry_";

    [GeneratedRegex(@"<V\s+0\s*>")]
    private static partial Regex NameTag();

    // A space left before punctuation where a dropped tag stood ("Is the name <V 0>?").
    [GeneratedRegex(@"\s+([?!.,])")]
    private static partial Regex SpaceBeforePunctuation();
}
