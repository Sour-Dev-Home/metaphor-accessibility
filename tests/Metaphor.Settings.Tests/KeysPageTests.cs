using System.Text.RegularExpressions;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The keys page (docs/players/reference/keys-and-speech.md, #2064) names, for every row whose action has a
/// default binding, the keyboard key and pad chord the code gives it, and marks the row "(testing)" only when its
/// setting is a testing feature. Each table row is mapped here to the code's actions by their description; a row with
/// no mapping fails, and so does an action with a default key that no row names (unless listed with its reason). The
/// page's wording is hand-written, so the test compares the names, not the sentence.</summary>
[Trait("Category", "Unit")]
public sealed class KeysPageTests
{
    private static readonly string[] Page = File.ReadAllLines(Path.Combine(
        RepositoryRoot(), "docs", "players", "reference", "keys-and-speech.md"));

    private static IEnumerable<KeyEntry> Entries =>
        [.. MenuKeys.All, .. DialogueKeys.All, .. FieldKeys.All, .. BattleKeys.All];

    // Each page row (by its start) and the actions, by their description in the code, whose default keys and chords it
    // names. A row may name several, such as the next and previous keys. CheckMark is false for a row whose "(testing"
    // mark belongs to another setting than its actions' (the reason is beside it).
    private static readonly (string Row, string[] Does, bool CheckMark)[] Rows =
    [
        ("Repeat the last dialogue line", ["Repeat the last line"], true),
        ("Stop the speech", ["Stop the speech"], true),
        ("Say who is speaking", ["Say who is speaking"], true),
        ("Say the line on screen", ["Say the line on screen"], true),
        ("Describe what is on screen", ["Describe the scene"], true),
        ("Turn automatic speech on or off", ["Turn automatic speech on or off"], true),
        ("Say what is near", ["Say the whole nearby list"], true),
        ("Guide you to the current objective", ["Guide me to the objective"], true),
        ("Say the nearest thing ahead", ["Say the nearest thing ahead, left, right and behind"], true),
        ("Step to the next thing", ["Next thing nearby"], true),
        ("Step to the previous thing", ["Thing before"], true),
        ("Say where you are", ["Where am I"], true),
        ("Describe the area", ["Describe the area"], true),
        ("Say what the whole area holds", ["Say an overview of the whole area"], true),
        ("Tell me more: describe the area, then", ["Tell me more: describe the area, then its doors and exits"], true),
        ("Guide you to the nearest chest not yet opened", ["Guide me to the nearest unopened chest or item in the area"], true),
        ("Say the chests and items left in the whole area", ["Say the chests and items left in the area"], true),
        ("Say the nearest enemy's fight", ["Say the nearest enemy's level and weaknesses"], true),
        ("Guide you to a nearby thing", ["Start or stop the guidance beep"], true),
        ("Walk you to the thing you picked", ["Start or stop auto-walk toward the guidance beep"], true),
        ("Next or previous nearby category", ["Next nearby category", "Category before"], true),
        ("Hold to hear the sonar", ["Hold to hear the sonar in held mode"], true),
        ("Turn the sonar on or off", ["Turn the sonar on or off"], true),
        ("Send a scan pulse", ["Send a scan pulse: what is around pings in turn, nearest first"], true),
        ("Reload the navigation sound files", ["Reload the navigation sound files"], true),
        ("Move the map cursor", ["Hold to move the map cursor with the arrows or the right stick"], true),
        ("With the map cursor out: bookmark",
            ["With the map cursor out, bookmark its spot", "Next thing nearby", "Thing before",
                "Start or stop the guidance beep"], true),
        ("With the map cursor out and", ["Start or stop auto-walk toward the guidance beep"], false), // "(testing)" is the cursorWalk setting's, not autoWalk's
        ("Read more of the focused menu entry", ["Read the focused item's details"], true),
        ("Read back the name you typed", ["On the name entry screen, read back the name typed"], true),
        ("Jump the pin to the next or previous place", ["On the travel map, jump to the next place",
            "On the travel map, jump to the place before"], true),
        ("Jump the pin to the objective's place", ["On the travel map, jump to the objective's place"], true),
        ("Follow the highlighted quest", ["On the quest list, follow the highlighted quest with the objective key, or go back to the story"], true),
        ("Jump the cursor to the next or previous archetype", ["On the Archetype Tree, jump to the next archetype",
            "On the Archetype Tree, jump to the archetype before"], true),
        ("Say each party member's HP and the enemies", ["Say each party member's HP and the enemies hit so far"], true),
        ("Step to the next enemy", ["Targeted enemy's HP and affinities, or the next enemy"], true),
        ("Step to the previous enemy", ["Enemy before"], true),
        ("Say every enemy's HP", ["Every enemy's HP"], true),
        ("Say the party's HP and MP", ["Say each party member's HP and MP"], true),
        ("Say what the enemy looks like", ["What the enemy looks like", "Tell me more: what the enemy looks like"],
            true),
        ("Say party member 1",
            ["Say party member 1", "Say party member 2", "Say party member 3", "Say party member 4"], true),
        ("Change what the party member keys say",
            ["Party member keys: next detail", "Party member keys: detail before"], true),
        ("Say the command wheel's commands", ["Say the command wheel's commands and their keys",
            "Hold to say the command wheel's commands and their buttons"], true),
        ("Let a movie paused for its description go on", ["Read the focused item's details"], false), // "(testing" is the movieCuePauses setting's; Enter and A are the game's
        ("Pause a movie and hear its latest minor detail", ["Describe the scene"], false), // "(testing" is the movieCuePauses setting's
        ("Flag the last scene description", ["Flag the last description"], true),
        ("Note a moment for your report", ["Write a marker to the report log (pad: hold for 1 second)"], true),
        ("Open or close the mod's settings", ["Open the mod's settings"], true),
        ("Say the mod's keys that work here", ["Say the keys for where you are"], true),
        ("Say the game's keys for this screen", ["Say the game's keys for this screen, then the mod's"], true),
    ];

    // Actions with a default key that no row names, each with why.
    private static readonly Dictionary<string, string> NoRow = new()
    {
        ["Say what the setting does"] = "the settings menu's own key: same binding as the details key row",
    };

    [Fact]
    public void EveryRowOfTheTableIsMapped()
    {
        var unmapped = TableRows()
            .Where(row => !Rows.Any(spec => row.StartsWith("| " + spec.Row, StringComparison.Ordinal))).ToList();

        Assert.True(unmapped.Count == 0, "rows with no mapping: " + string.Join(" // ", unmapped));
    }

    [Fact]
    public void EveryMappedRowIsOnThePage()
    {
        var missing = Rows
            .Where(spec => !TableRows().Any(row => row.StartsWith("| " + spec.Row, StringComparison.Ordinal)))
            .Select(spec => spec.Row).ToList();

        Assert.True(missing.Count == 0, "mapped rows not on the page: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryActionWithADefaultKeyIsOnARowOrListedWithAReason()
    {
        var named = Rows.SelectMany(spec => spec.Does).ToHashSet();
        // A second key (#2407) is named on its F-key action's row, checked there.
        var left = Entries.Where(entry => !entry.Key.Hidden && entry.Key.Fixed is null && !entry.Key.IsSecondKey)
            .Where(entry => entry.Key.Key?.Default > 0 || entry.Key.Button?.Default > 0)
            .Select(entry => entry.Key.Does).Distinct()
            .Where(does => !named.Contains(does) && !NoRow.ContainsKey(does)).ToList();

        Assert.True(left.Count == 0, "actions on no row: " + string.Join("; ", left));
    }

    [Fact]
    public void EveryRowNamesItsActionsKeysChordsAndTestingMark()
    {
        var wrong = new List<string>();
        foreach (var (rowStart, does, checkMark) in Rows)
        {
            var cells = TableRows().Single(line => line.StartsWith("| " + rowStart, StringComparison.Ordinal))
                .Split(" | ");
            var keyboard = cells[1].Replace("`", string.Empty, StringComparison.Ordinal);
            var pad = cells[2].Replace("`", string.Empty, StringComparison.Ordinal);
            foreach (var name in does)
            {
                var entries = Entries.Where(entry => entry.Key.Does == name).ToList();
                if (entries.Count == 0)
                {
                    wrong.Add($"{rowStart}: no action \"{name}\"");
                    continue;
                }
                foreach (var entry in entries)
                {
                    if (entry.Key.Key is { Default: > 0 } key && !Names(keyboard, KeyOnPage(key.Default)))
                    {
                        wrong.Add($"{rowStart}: keyboard cell lacks {KeyOnPage(key.Default)} ({name})");
                    }
                    if (entry.Key.KeySecond is { } second && !Names(keyboard, KeyOnPage(second.Default)))
                    {
                        wrong.Add($"{rowStart}: keyboard cell lacks {KeyOnPage(second.Default)} ({name}, second key)");
                    }
                    var chord = (entry.Key.Hold?.Default ?? 0) | (entry.Key.Button?.Default ?? 0);
                    if (entry.Key.Button is { Default: > 0 })
                    {
                        foreach (var button in BindingNames.SpokenButtons(chord)!.Split(" and "))
                        {
                            // The page writes "D-pad `Down` and `Up`": the direction is what it must name.
                            if (!Names(pad, button.StartsWith("D-pad ", StringComparison.Ordinal) ? button[6..] : button))
                            {
                                wrong.Add($"{rowStart}: controller cell lacks {button} ({name})");
                            }
                        }
                    }
                    if (checkMark && SettingKey.Of(entry.Feature).Testing !=
                        cells[0].Contains("(testing", StringComparison.Ordinal))
                    {
                        wrong.Add($"{rowStart}: testing mark differs from {name}'s setting");
                    }
                }
            }
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    // The code names for the apostrophe and semicolon keys are hex; the page writes the characters.
    private static string KeyOnPage(int code) => code switch
    {
        0xDE => "'",
        0xBA => ";",
        0xBC => ",",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "backtick",
        0xDC => "\\",
        _ => BindingNames.KeyName(code),
    };

    private static IEnumerable<string> TableRows() =>
        Page.Where(line => line.StartsWith("| ", StringComparison.Ordinal) &&
            !line.StartsWith("| What it does", StringComparison.Ordinal));

    // A name as a whole word (or symbol) in a cell, ignoring case: "X" is not in "RT".
    private static bool Names(string cell, string name) => Regex.IsMatch(
        cell, $@"(?<![A-Za-z0-9]){Regex.Escape(name)}(?![A-Za-z0-9])", RegexOptions.IgnoreCase);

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

    [Fact]
    public void TheDialogueAndMenuKeysShareOneNameForTheSpeechSwitch()
    {
        Assert.Contains(DialogueKeys.All, entry => entry.Key.Does == Metaphor.Features.Menus.ReaderSwitchWords.Does);
    }
}
