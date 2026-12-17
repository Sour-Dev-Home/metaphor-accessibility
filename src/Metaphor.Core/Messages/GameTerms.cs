using System.Globalization;
using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Messages;

/// <summary>The game-term and icon tags (#108, #109), filled under #83's rule: a value the mod can find replaces the
/// tag, and any other says a stand-in for its kind ("item", "button") and is reported. A term tag's arguments are a
/// number and a form: form 2 shows the name; an item's or a skill's form 1 is an icon the text names after it, so it says
/// nothing. Which
/// numbers are pinned is docs/findings/placeholder-tags-name-file-positions.md: a skill's and a condition's number is
/// its position in its file on game build 548ddc95… (Steam build 18330018), and, by the lines around them, a class's
/// (counted from 1), an enemy's and a Royal Virtue's (<c>CHAR_PARAM</c>), which say their names only with "more term
/// names" on, as they wait for a by-ear check. An item's number is its item ID, named through the item tables
/// (docs/findings/item-tag-numbers-are-item-ids.md), also only with "more term names" on. An item or attribute numbered
/// 65535 or 65534 is message variable slot 0 or 1's value, an item ID or a position in the attribute file
/// (docs/findings/item-and-attribute-tags-read-message-variables-static.md), the same; read off the writers, with the
/// attribute position and the slot being set before the line is cleaned <c>[NEEDS VERIFICATION]</c>. Values and icons
/// are <c>[NEEDS VERIFICATION]</c>, so they say their stand-in, but for the button icons heard on a controller
/// (<see cref="XboxButtons"/>, #109). The names are behind the dialogue's
/// <c>speech.termNames</c> setting, which the text cleaner reads before asking this (#784).</summary>
public sealed partial class GameTerms
{
    /// <summary>The files a pinned tag's number is a position in, as game build 548ddc95… (Steam build 18330018)
    /// compiles them: the counts are the messages each file held in play, and match the exe's message-file table for
    /// the skill and virtue files (docs/findings/placeholder-tags-name-file-positions.md).</summary>
    public static IReadOnlyList<MessageFileShape> Steam18330018 { get; } =
    [
        new(SkillFile, 1086),
        new(ConditionFile, 14),
        new(ClassFile, 60),
        new(EnemyFile, 421),
        new(VirtueFile, 40),
        // 22 in the 2026-11-23 session's message log (docs/findings/class-name-and-battle-item-tab-serials.md).
        new(AttributeFile, 22),
    ];

    /// <summary>The attributes' names, by position: an <c>&lt;ATTRIBUTE&gt;</c> tag's value's file (Slash first, in
    /// the order of an affinity row; that the value is that position is <c>[NEEDS VERIFICATION]</c>,
    /// docs/findings/item-and-attribute-tags-read-message-variables-static.md).</summary>
    public const string AttributeFile = "message/system/Attribute_Message.msg";

    // An ITEM or ATTRIBUTE tag numbered 65535 or 65534 takes its value from message variable slot 0 or 1 as the line
    // shows (docs/findings/item-and-attribute-tags-read-message-variables-static.md).
    private const int FirstSlotNumber = 0xffff;
    private const int SlotNumbers = 2;

    private const string SkillFile = "message/system/Skill_Message_1.msg";
    /// <summary>The conditions' names, by position: <c>&lt;CONDITION n 2&gt;</c>'s file.</summary>
    public const string ConditionFile = "message/system/BadStatus_Message_1.msg";
    private const string ClassFile = "message/ClassName.msg";
    private const string EnemyFile = "message/EnemyName.msg";
    private const string VirtueFile = "message/system/PcParam_Message.msg";
    private const int NameForm = 2;
    private const int IconForm = 1;

    // The five Royal Virtues are the virtue file's first positions; its later ones are their levels' names.
    private const int Virtues = 5;

    // The tags that say anything only with "more term names" on (#108, #83): off, a class says its stand-in and the
    // others are dropped, as before.
    private static readonly HashSet<string> MoreTerms = new(StringComparer.Ordinal)
    {
        "ENEMY_NAME", "CHAR_PARAM", "CHAR_PARAM_LEVEL",
    };

    // Tag name to its stand-in, which is also its placeholder key. Tag counts and forms:
    // docs/raw-sources/message-listening-run-2026-11-16.md.
    private static readonly Dictionary<string, string> StandIns = new(StringComparer.Ordinal)
    {
        ["ITEM"] = "item",
        ["SKILL"] = "skill",
        ["CONDITION"] = "condition",
        ["CLASS"] = "class",
        ["ATTRIBUTE"] = "attribute",
        ["ENEMY_NAME"] = "enemy",
        ["CHAR_PARAM"] = "virtue",
        ["CHAR_PARAM_LEVEL"] = "virtue level",
        ["V"] = "value",
        ["PAD_ICON"] = "button",
        ["SELECT_ICON"] = "icon",
        ["SHOP_ICON"] = "shop",
        ["FOLLOWER_ICON"] = "follower",
        ["MONEY_ICON"] = "money",
        ["WEATHER_ICON"] = "weather",
    };

    private static readonly Dictionary<string, string> TagsByKey =
        StandIns.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    // The terms whose form 1 is seen followed by the word it stands for ("[<SKILL 173 1> Strike]"); an attribute's only
    // form 1, in System_ATTRIBUTE_01, is followed by an item's name.
    private static readonly HashSet<string> IconFormTerms = new(StringComparer.Ordinal) { "ITEM", "SKILL", "ATTRIBUTE" };

    // Icons sit against the text beside them ("<PAD_ICON 10>Licenses"), so their stand-in is spaced off.
    private static readonly HashSet<string> Icons = new(StringComparer.Ordinal)
    {
        "PAD_ICON", "SELECT_ICON", "FOLLOWER_ICON", "MONEY_ICON", "WEATHER_ICON",
    };

    private static readonly TextCleaner Plain = new(TextCleanerRules.None);

    // The button a <PAD_ICON n> draws on a controller with Xbox glyphs, by ear on game build 548ddc95… (Steam build
    // 18330018) with default bindings: docs/raw-sources/pad-icon-buttons-by-ear-2026-11-22.md (6, 7, 12, glyphs seen)
    // and docs/raw-sources/button-defaults-by-ear-2026-11-30.md (9, 10, named by the maintainer from the tutorial's
    // actions), and docs/raw-sources/pad-icon-buttons-by-ear-2026-12-01c.md (0, 1, 2, 5, 8, 13, 14, 15). The number
    // follows the default button in one fixed order (docs/findings/pad-icon-number-is-a-default-button.md); it
    // follows a rebind (2026-12-01d, Lock On to RB), but the numbers 3, 4, 11, 16 and 18, and the PlayStation and
    // Switch glyphs are [NEEDS VERIFICATION] (#1229). Spellings are BindingNames.SaidButtons'.
    // The numbers name default buttons (pad masks); the button said is the one now bound to the action whose default
    // it is, PadIconButtons.Current (#1229, by ear 2026-12-01d), else the default itself.
    private static readonly Dictionary<string, int> XboxButtons = new(StringComparer.Ordinal)
    {
        ["0"] = 0x0002, // L3
        ["1"] = 0x0004, // R3
        ["2"] = 0x0010, // D-pad up
        ["5"] = 0x0080, // D-pad left
        ["6"] = 0x0100, // LT
        ["7"] = 0x0200, // RT
        ["8"] = 0x0400, // LB
        ["9"] = 0x0800, // RB
        ["10"] = 0x1000, // Y
        ["12"] = 0x2000, // B
        ["13"] = 0x8000, // X
        ["14"] = 0x0001, // View
        ["15"] = 0x0008, // Menu
    };

    // On the keyboard a button icon draws the key bound to its action, which the mod can't read yet
    // (docs/findings/pad-icon-glyph-tables-static.md), so it says this kind instead of "button".
    private const string KeyStandIn = "key";

    private readonly MessageFilePositions files;
    private readonly Action<string, string>? missing;
    private readonly UnknownValues unknowns;
    private readonly Func<InputDevice?> buttons;
    private readonly Func<bool> moreTerms;
    private readonly Action<string>? padIcon;
    private readonly Func<IReadOnlyDictionary<int, ActionBinding>?> bindings;
    private readonly Func<int, string?> items;
    private readonly Func<int, int?> variables;

    /// <param name="files">The compiled files a pinned tag's number is a position in.</param>
    /// <param name="missing">Told the tag and its arguments each time one says its stand-in (dev mode's log).</param>
    /// <param name="unknowns">Told each tag and arguments said as a stand-in, as an <c>icon</c> or a <c>tag</c>, which
    /// it writes once a session (#824).</param>
    /// <param name="buttons">The device the game draws button icons for, asked at each button icon (#109): on a
    /// controller a pinned icon says its button, on the keyboard an icon says "key"; null, or none given, says
    /// "button" as before.</param>
    /// <param name="moreTerms">Whether class, enemy and virtue tags say their names, asked at each such tag (#108).
    /// Off, or none given, a class says "Archetype" and the others say nothing, as before.
    /// </param>
    /// <param name="padIcon">Told each button icon's arguments, pinned or not (dev mode's binding probe, #1229).
    /// </param>
    /// <param name="bindings">The game's live action bindings, asked at each pinned button icon (#1229): the icon says
    /// the button now bound to the action whose default it is. Null, or none given or unreadable, says the default.
    /// </param>
    /// <param name="items">The text of item ID n's name message, asked at each item tag's name form while "more term
    /// names" is on (#83): null, or none given, says "item" as before.</param>
    /// <param name="variables">The int message variable slot n holds now, or null when it holds none or can't be read,
    /// asked at an item or attribute tag numbered 65535 (slot 0) or 65534 (slot 1) while "more term names" is on
    /// (#108). None given says the stand-in, as before.</param>
    public GameTerms(
        MessageFilePositions files, Action<string, string>? missing = null, UnknownValues? unknowns = null,
        Func<InputDevice?>? buttons = null, Func<bool>? moreTerms = null, Action<string>? padIcon = null,
        Func<IReadOnlyDictionary<int, ActionBinding>?>? bindings = null, Func<int, string?>? items = null,
        Func<int, int?>? variables = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        this.files = files;
        this.missing = missing;
        this.unknowns = unknowns ?? UnknownValues.None;
        this.buttons = buttons ?? (() => null);
        this.moreTerms = moreTerms ?? (() => false);
        this.padIcon = padIcon;
        this.bindings = bindings ?? (() => null);
        this.items = items ?? (_ => null);
        this.variables = variables ?? (_ => null);
    }

    /// <summary>The tags, as placeholders keyed by their stand-in. The dialogue fills a line's values before cleaning it
    /// (<see cref="MessageValues"/>, #1974); one left over can't be read, so the words around it say it: an amount after
    /// "by" goes with its "by" (#108), any other value is "some", "something" or nothing, and an archetype is "Archetype",
    /// said once.</summary>
    public static TextCleanerRules Rules { get; } = new()
    {
        Placeholders = StandIns,
        Unsaid = [AmountAfterBy()],
        Reworded =
        [
            (ButtonBeforeItsName(), ""),
            (ButtonMarks(), ""),
            (ValueAfterArticle(), ""),
            (ValueAsAmount(), "some"),
            (AnyValue(), "something"),
            (ArchetypeBeforeItsWord(), ""),
            (AnyArchetype(), "Archetype"),
        ],
    };

    // Private-use characters, which no message text has, standing for a value and an archetype that can't be read until
    // Rules.Reworded replaces them; DescriptionText has its own.
    private const string ValueMark = "\uE1F0";
    private const string ArchetypeMark = "\uE1F1";

    // Around a button icon's name, so Rules.Reworded can drop one the next words name ("the <PAD_ICON 15> Main Menu",
    // the Menu button's icon before its menu, #2134), then the marks.
    private const string ButtonStart = "\uE1F2";
    private const string ButtonEnd = "\uE1F3";

    // "the Menu Main Menu": the button's name again as the next word or the one after; not further on, where it may be
    // the action ("press Menu to open Menu")
    [GeneratedRegex(ButtonStart + "(?<name>[^" + ButtonEnd + "]+)" + ButtonEnd + @"\s+(?=(?:\S+\s+)?\k<name>\b)")]
    private static partial Regex ButtonBeforeItsName();

    [GeneratedRegex("[" + ButtonStart + ButtonEnd + "]")]
    private static partial Regex ButtonMarks();

    // "the <V 0> inn", "another <V 0>, making 12"
    [GeneratedRegex(@"(?<=\b(?:the|another))\s+" + ValueMark, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ValueAfterArticle();

    // "you have <V 0>.", "<V 1> MAG is", but not "in <V 0> and <V 1>" or "<V 0> is"
    [GeneratedRegex(
        @"(?<=\b(?:have|got)\s)" + ValueMark + "|" + ValueMark + @"(?=\s(?!(?:and|or|is|was)\b)\w)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ValueAsAmount();

    [GeneratedRegex(ValueMark)]
    private static partial Regex AnyValue();

    [GeneratedRegex(ArchetypeMark + @"\s(?=Archetypes?\b)")]
    private static partial Regex ArchetypeBeforeItsWord();

    [GeneratedRegex(ArchetypeMark)]
    private static partial Regex AnyArchetype();

    [GeneratedRegex(@"\s+by\s+<V\s+\d+\s*>")]
    private static partial Regex AmountAfterBy();

    /// <summary>A placeholder's value for <see cref="Rules"/>: the name found, nothing for an icon form, else the
    /// stand-in, reported. Null for a key that isn't one of these tags.</summary>
    public string? Placeholder(string key, string arguments)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(arguments);
        if (!TagsByKey.TryGetValue(key, out var tag))
        {
            return null;
        }
        var more = moreTerms();
        if (!more && MoreTerms.Contains(tag))
        {
            return null;
        }
        if (tag is ShopIcon or SelectIcon)
        {
            // Said by the text beside it: the facility's name ("shop Weapon Shop", by ear 2026-12-01c) and the choice's
            // own line ("Let's go in. icon, 1 of 2", 2026-12-01d), #108. Follower, money and weather icons stay: nothing
            // by ear shows their neighbours saying the same.
            return "";
        }
        var parts = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (IconFormTerms.Contains(tag) && parts.Length == 2 && Number(parts[1]) == IconForm)
        {
            return "";
        }
        if (Found(tag, parts, more) is { } name)
        {
            return name;
        }
        if (tag == PadIcon)
        {
            padIcon?.Invoke(arguments);
        }
        var device = tag == PadIcon ? buttons() : null;
        if (device == InputDevice.Controller && XboxButtons.TryGetValue(arguments, out var defaultMask))
        {
            var mask = PadIconButtons.Current(defaultMask, bindings());
            return $" {ButtonStart}{BindingNames.SpokenButtons(mask)}{ButtonEnd} ";
        }
        missing?.Invoke(tag, arguments);
        var icon = Icons.Contains(tag);
        unknowns.Report(icon ? "icon" : "tag", $"{tag} {arguments}".TrimEnd());
        var standIn = tag switch
        {
            Value => ValueMark,
            Class => ArchetypeMark,
            _ => device == InputDevice.Keyboard ? KeyStandIn : key,
        };
        return icon ? $" {standIn} " : standIn;
    }

    private const string Value = "V";
    private const string Class = "CLASS";
    private const string PadIcon = "PAD_ICON";
    private const string ShopIcon = "SHOP_ICON";
    private const string SelectIcon = "SELECT_ICON";

    private string? Found(string tag, string[] parts, bool more)
    {
        string? text;
        if (tag == Item)
        {
            // Forms 0 and 2 both show the name ("I used the <ITEM 20482 0>."); form 1 is said by the text after it.
            text = more && parts.Length == 2 && Number(parts[0]) is { } n && Number(parts[1]) is 0 or NameForm
                && (Slot(n) is { } slot ? variables(slot) : n) is { } id
                ? items(id)
                : null;
        }
        else if (tag == Attribute)
        {
            // Only the run-time numbers appear in the message files; forms 0 and 2 are taken to show the name.
            text = more && parts.Length == 2 && Number(parts[0]) is { } n && Number(parts[1]) is 0 or NameForm
                && Slot(n) is { } slot && variables(slot) is { } position and >= 0
                ? files.Find(AttributeFile, position)?.Text
                : null;
        }
        else
        {
            var place = Place(tag, parts, more);
            text = place is var (file, position) ? files.Find(file, position)?.Text : null;
        }
        if (text is null)
        {
            return null;
        }
        var name = Plain.Clean(text);
        return name.Length == 0 ? null : name;
    }

    private const string Item = "ITEM";
    private const string Attribute = "ATTRIBUTE";

    // The message variable slot a run-time number names: 65535 slot 0, 65534 slot 1; null for any other number.
    private static int? Slot(int number) =>
        number <= FirstSlotNumber && number > FirstSlotNumber - SlotNumbers ? FirstSlotNumber - number : null;

    // The file and position a tag's arguments name, or null when its number isn't pinned
    // (docs/findings/placeholder-tags-name-file-positions.md).
    private static (string File, int Position)? Place(string tag, string[] parts, bool more)
    {
        var number = parts.Length > 0 ? Number(parts[0]) : null;
        var form = parts.Length == 2 ? Number(parts[1]) : null;
        if (number is not { } n)
        {
            return null;
        }
        (string File, int Position)? place = (tag, form, parts.Length) switch
        {
            ("SKILL", NameForm, _) => (SkillFile, n),
            ("CONDITION", NameForm, _) => (ConditionFile, n),
            ("CLASS", NameForm, _) when more && n >= 1 => (ClassFile, n - 1),
            ("ENEMY_NAME", null, 1) when more => (EnemyFile, n),
            ("CHAR_PARAM", 0 or NameForm, _) when more && n < Virtues => (VirtueFile, n),
            _ => null,
        };
        return place;
    }

    private static int? Number(string text) =>
        text.Length is > 0 and <= 5 && text.All(char.IsAsciiDigit) &&
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n
            : null;
}
