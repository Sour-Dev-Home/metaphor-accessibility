using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>The rows of one settings page in cursor order (#560): <paramref name="Page"/> is the page's
/// <see cref="SettingsPage.Row"/> on the category list (<see cref="SettingsPages.All"/>), <paramref name="Total"/> the
/// row count these rows are for, and <paramref name="NameLabels"/> each row's name as a message label, or null for a row whose name isn't known. A
/// page showing another count isn't in this order: System has 20 rows from the title and 24 in play
/// (docs/findings/settings-screens-inventory-static.md).</summary>
public sealed record SettingsPageRows(int Page, int Total, IReadOnlyList<string?> NameLabels)
{
    /// <summary>Each row's setting ID in the page's values (<see cref="Core.Menus.SettingValues"/>, #96), or null for a
    /// row whose value isn't known; empty when none was given.</summary>
    public IReadOnlyList<int?> ValueIds { get; init; } = [];

    /// <summary>Each row's choices in value order (value 0 first), or null for a row whose values are said as numbers
    /// (#734); empty when none was given. A value outside its row's choices is said as its number.</summary>
    public IReadOnlyList<IReadOnlyList<ValueName>?> ValueChoices { get; init; } = [];

    /// <summary>Whether a row with no pinned ID learns one from a change (#770). Off where a lone moving dword isn't
    /// known to be the row's setting, such as Sound's device list. On unless set.</summary>
    public bool LearnsRowIds { get; init; } = true;

    /// <summary>The rows known on game build 548ddc95… (Steam build 18330018): only those pinned by a row-by-row walk,
    /// where each move resolves the focused row's name and then its help line
    /// (docs/raw-sources/settings-ok-and-rows-by-ear-2026-11-21.md). The order a page fetches its labels in as it is
    /// built doesn't give the rows' order (docs/raw-sources/settings-pages-resolves-by-ear-2026-11-20.md), so a row only
    /// seen that way is left unnamed and says its position. Whether these names are the text drawn on screen is
    /// <c>[NEEDS VERIFICATION]</c>. A row's value ID is pinned by the one dword that moved as the row was changed
    /// (docs/raw-sources/settings-values-sessions-2026-11-21.md and, #1087,
    /// docs/raw-sources/settings-values-sessions-2026-11-22-to-29.md, and for #2463 and #2464
    /// docs/raw-sources/settings-values-session-2026-12-21.md); on System every other row says no value until it is
    /// changed (#770). Sound, Graphics and Display don't scroll, so no walk pins their rows: their names are the
    /// order each page fetches its labels in (#1087, docs/raw-sources/settings-page-names-sessions-2026-11-24-to-30.md),
    /// which on the title's System page matched the walk, and which agrees with each row's pinned setting. That this
    /// order is the rows' is <c>[NEEDS VERIFICATION]</c> by ear, so they are said only while tested
    /// (<see cref="NamesTested"/>); their rows learn no ID.</summary>
    /// <remarks>Named by fetch order only, so said only while tested (<see cref="TestedNameRows"/>,
    /// <c>[NEEDS VERIFICATION]</c>), with O_ for System_Option_: in-play System rows 0–6 (O_14, O_16, O_17, O_18, O_19,
    /// O_20, O_103).</remarks>
    public static IReadOnlyList<SettingsPageRows> Steam18330018 { get; } =
    [
        // System from the title: rows 0–6 by the up walk, 7–19 by both walks.
        new(Page: SettingsPages.SystemPage.Row, Total: 20, NameLabels:
            ["System_Option_14", "System_Option_16", "System_Option_17", "System_Option_103", .. SharedSystemRows])
        {
            ValueIds = [3, 5, 6, 10, .. SharedSystemValues],
            TestedIds = Pinned1087,
            ValueChoices = [OnOff, OnOff, OnOff, OnOff, .. SharedSystemChoices],
        },

        // System in play: rows 7–23 by the down walk, the title's rows 4–19 with System_Option_28 at row 18. Rows 0
        // and 1 move the title's first two settings, 3 and 5, so they take those rows' On and Off ([NEEDS VERIFICATION]
        // by ear, as there). Rows 0–6 sit on the first screen, so moving among them fetches nothing; their names are
        // the order the page fetches them as it opens (session 2026-12-01b, 2231293 and 2235080 ms, #1087), which
        // keeps the title page's walked order (O_14, O_16, O_17, O_103) with the three battle rows before O_103. Said
        // only while tested. Rows 2-6 each moved one setting alone, 6 to 10 in row order, only between 0 and 1, and rows
        // 1 and 9 moved 5 and 13 as pinned (session 2026-12-21, build 548ddc95, #2463); 6 and 10 are the title's
        // Anime Subtitles and Confirmations. They say Off and On as the title's on/off rows; that 0 is Off is
        // [NEEDS VERIFICATION] by ear. Row 18 (O_28, Change Difficulty) has never moved a setting, so it isn't pinned.
        new(Page: SettingsPages.SystemPage.Row, Total: 24, NameLabels:
        [
            "System_Option_14", "System_Option_16", "System_Option_17", "System_Option_18", "System_Option_19",
            "System_Option_20", "System_Option_103", .. SharedSystemRows[..11], "System_Option_28",
            .. SharedSystemRows[11..],
        ])
        {
            TestedNameRows = new HashSet<int> { 0, 1, 2, 3, 4, 5, 6 },
            TestedIds = Pinned1087.Union([7, 8, 9]).ToHashSet(),
            ValueIds =
            [
                3, 5, 6, 7, 8, 9, 10, .. SharedSystemValues[..11], null, .. SharedSystemValues[11..],
            ],
            ValueChoices =
            [
                OnOff, OnOff, OnOff, OnOff, OnOff, OnOff, OnOff, .. SharedSystemChoices[..11], null,
                .. SharedSystemChoices[11..],
            ],
        },

        // Sound: BGM, Sound Effects and Voice Volume (0, 1, 2), Voice Selection (23), Master Volume (35) and Audio
        // Output. The console labels and IDs (S_29–S_31 with O_ help lines, O_93) come first and the PC-only ones (S_28,
        // S_32; IDs from 27 up) last, both in the fetch and in the pinned IDs. Row 5 moved 36 from a large number to -1,
        // not a value to say, so it isn't pinned. Voice Selection's two languages are System_Other_01 (Japanese) and _02
        // (English); value 0 is English and 1 Japanese, the reverse of the game's language list (System_Option_98), by
        // ear in session 2026-12-01b (Debug, game build 548ddc95…, Steam 18330018; #1087).
        new(Page: SettingsPages.SoundPage.Row, Total: 6, NameLabels:
        [
            "System_subject_name_PC_29", "System_subject_name_PC_30", "System_subject_name_PC_31", "System_Option_93",
            "System_subject_name_PC_28", "System_subject_name_PC_32",
        ])
        {
            ValueIds = [0, 1, 2, 23, 35, null],
            TestedIds = Pinned1087,
            ValueChoices = [null, null, null, [new("System_Other_02"), new("System_Other_01")], null, null],
            LearnsRowIds = false,
            NamesTested = true,
        },

        // Graphics at 6 rows (V-Sync on): row 0, Screen Brightness, opens the Brightness screen, where 21 moved (that
        // 21 is the level is our reading, [NEEDS VERIFICATION] by ear). Rows 1-5 are 38, 39, 40, 41 and 49: in session
        // 2026-12-01b row 1 moved 38 (its presets also 40, 41 and 49) and rows 2-5 each moved only their own, and
        // changing row 2 set 38 to 0, Custom (docs/raw-sources/graphics-rows-presses-by-ear-2026-12-01.md). Their value
        // names are the game's own lists (GraphicsChoices).
        new(Page: SettingsPages.GraphicsPage.Row, Total: 6, NameLabels: [.. GraphicsRows[..5], GraphicsRows[6]])
        {
            ValueIds = [21, .. GraphicsValues],
            TestedIds = Pinned1087,
            ValueChoices = [null, .. GraphicsChoices],
            LearnsRowIds = false,
            NamesTested = true,
        },

        // Graphics at 7 rows (V-Sync off) adds Frame Rate Limit before Anti-Aliasing: fetch order from PR #648's comment
        // only, and the 6-row page's settings carried over, both [NEEDS VERIFICATION], so all are said only while
        // tested. Frame Rate Limit's ID isn't pinned.
        new(Page: SettingsPages.GraphicsPage.Row, Total: 7, NameLabels: GraphicsRows)
        {
            ValueIds = [21, .. GraphicsValues[..4], null, GraphicsValues[4]],
            TestedIds = Pinned1087.Union(GraphicsValues.OfType<int>()).ToHashSet(),
            ValueChoices = [null, .. GraphicsChoices[..4], null, GraphicsChoices[4]],
            LearnsRowIds = false,
            NamesTested = true,
        },

        // Display: Resolution, Screen Mode, Monitor, V-Sync. Row 3 is a 0-or-1 row (47); that 0 is Off is
        // [NEEDS VERIFICATION] by ear. In session 2026-12-21 (build 548ddc95, #2464) row 0 alone moved 44, an index
        // into a list of resolutions the game builds at run time (no message names them), and row 1 moved 45 between
        // 0 and 1 and set 44 to 0 and back, so 45 is Screen Mode. Its words are case 0x2d's list in the value-widget
        // switch (0xc18a90, docs/findings/graphics-value-names-static.md), entry n for value n: serials 11631, 11630,
        // 11629, System_select_name_PC_13, _12, _11; heard by ear is [NEEDS VERIFICATION]. Resolution (44) indexes a
        // list the game builds at run time (case 0x2c), read from memory (DisplayModeIds,
        // docs/findings/display-mode-list-static.md). Monitor (no dword moved) isn't pinned: its setting isn't known.
        new(Page: SettingsPages.DisplayPage.Row, Total: 4, NameLabels:
        [
            "System_subject_name_PC_42", "System_subject_name_PC_43", "System_subject_name_PC_44",
            "System_subject_name_PC_45",
        ])
        {
            ValueIds = [44, 45, null, 47],
            TestedIds = Pinned1087.Union([44, 45]).ToHashSet(),
            DisplayModeIds = new HashSet<int> { 44 },
            ValueChoices =
            [
                null,
                [new("System_select_name_PC_13"), new("System_select_name_PC_12"), new("System_select_name_PC_11")],
                null, OnOff,
            ],
            LearnsRowIds = false,
            NamesTested = true,
        },
    ];

    // Graphics at 7 rows: Screen Brightness, Graphics Quality, Rendering Scale, Ambient Occlusion, Texture Quality,
    // Frame Rate Limit, Anti-Aliasing.
    private static string[] GraphicsRows =>
    [
        "System_Option_26", "System_subject_name_PC_35", "System_subject_name_PC_36", "System_subject_name_PC_63",
        "System_subject_name_PC_60", "System_subject_name_PC_39", "System_subject_name_PC_40",
    ];

    // The settings of Graphics Quality, Rendering Scale, Ambient Occlusion, Texture Quality and Anti-Aliasing.
    private static int?[] GraphicsValues => [38, 39, 40, 41, 49];

    // Those rows' choices, from the game's own value lists (docs/findings/graphics-value-names-static.md): 38 Custom,
    // Low, Intermediate, High; 39 the seven percentages the screen draws; 49 SMAA, FXAA, Off. 41's two words are Normal
    // and High, but which is 0 isn't read from the code, and 40 uses the on/off toggle the System on/off rows use, whose
    // Off and On are by ear; both orders are [NEEDS VERIFICATION], so 40 and 41 are said only while tested.
    private static IReadOnlyList<ValueName>?[] GraphicsChoices =>
    [
        [
            new("System_subject_name_PC_62"), new("System_select_name_PC_07"), new("System_select_name_PC_08"),
            new("System_subject_name_PC_61"),
        ],
        [
            new(null, "50%"), new(null, "75%"), new(null, "100%"), new(null, "125%"), new(null, "150%"),
            new(null, "175%"), new(null, "200%"),
        ],
        OnOff,
        [new("System_tips_message_PC_73"), new("System_select_name_PC_09")],
        [new("System_tips_message_PC_75"), new("System_tips_message_PC_76"), new("System_select_name_PC_10")],
    ];

    // The System rows both pages show in the same order: the title's rows 4–19.
    private static string[] SharedSystemRows =>
    [
        "System_Option_89", "System_Option_21", "System_Option_22", "System_Option_71", "System_Option_27",
        "System_Option_23", "System_Option_112", "System_Option_72", "System_Option_24", "System_Option_73",
        "System_Option_25", "System_Option_91", "System_subject_name_PC_04", "System_subject_name_PC_05",
        "System_subject_name_PC_07", "System_subject_name_PC_64",
    ];

    // Those rows' setting IDs: Message Speed (O_72) 17, Skip Selections (O_24) 18, Mouse Sensitivity (S_04) 27 and
    // Controller Sensitivity (S_05) 28 from the 2026-11-21 runs; the rest from the 2026-11-22 to 11-29 runs (#1087),
    // each seen in two or more sessions but Dash (43). Language Selection (O_91) never moved, so it isn't pinned.
    private static int?[] SharedSystemValues =>
        [11, 12, 13, 14, 15, 16, 50, 17, 18, 19, 20, null, 27, 28, 29, 43];

    // Those rows' choices, in the same order as SharedSystemValues. Message Speed 0, 1, 2 are Normal, Fast, Display All,
    // the messages System_Option_82, _83, _84 that resolve together with the page (the log of the 2026-11-22 session,
    // build 548ddc95); Skip Selections 0 is Off and 1 is On, with no message found for them. Both orders were confirmed
    // by the maintainer on 2026-11-22 (issue #734, comment 7083706421; docs/findings/settings-value-names.md).
    // The other rows' words are the maintainer's, by ear on 2026-11-22 (issue #770's latest comments): the on/off rows
    // (Toggle Autolock, both Invert Camera rows, Camera Assist, Camera Shake, Dash Effects, Skip Special Animations and
    // Network Functions; on the title page also Vibration, Auto Advance, Anime Subtitles and Confirmations, the rows
    // whose learned values were only 0 and 1 that session) say Off and On, and Button Display Auto and Type 1 to 4. That
    // 0 is Off on every on/off row, as on Skip Selections, and that Button Display's values run in that order, are
    // [NEEDS VERIFICATION] by ear. Camera Speed, Language Selection and both sensitivities keep their numbers. Dash is
    // Off and On by ear on 2026-12-01 (session 2026-12-01b, #957): On makes RT toggle running, Off means holding RT.
    private static IReadOnlyList<ValueName>?[] SharedSystemChoices =>
    [
        OnOff, OnOff, OnOff, OnOff, null, OnOff, OnOff,
        [new("System_Option_82"), new("System_Option_83"), new("System_Option_84")],
        OnOff, OnOff, OnOff, null, null, null,
        [new(null, "Auto"), new(null, "Type 1"), new(null, "Type 2"), new(null, "Type 3"), new(null, "Type 4")],
        OnOff,
    ];

    private static IReadOnlyList<ValueName> OnOff => [new(null, "Off"), new(null, "On")];

    /// <summary>Whether <see cref="NameLabels"/> are said only while their speech is tested
    /// (<see cref="MenusFeature.SettingsValues"/>, #1087). Off unless set.</summary>
    public bool NamesTested { get; init; }

    /// <summary>The rows whose names alone are said only while tested, on a page whose other names aren't: names known
    /// by fetch order beside names pinned by a walk. None unless set.</summary>
    public IReadOnlySet<int> TestedNameRows { get; init; } = new HashSet<int>();

    /// <summary>The name label of the row at <paramref name="index"/>, or null when it isn't known, or when it is
    /// tested (<see cref="NamesTested"/> or one of <see cref="TestedNameRows"/>) and <paramref name="tested"/> is
    /// false.</summary>
    public string? NameLabel(int index, bool tested = true) =>
        (tested || !(NamesTested || TestedNameRows.Contains(index))) && index >= 0 && index < NameLabels.Count
            ? NameLabels[index]
            : null;

    /// <summary>The setting ID of the row at <paramref name="index"/>, or null when it isn't known, or when it is one of
    /// <see cref="TestedIds"/> and <paramref name="tested"/> is false.</summary>
    public int? ValueId(int index, bool tested = true) =>
        index >= 0 && index < ValueIds.Count && ValueIds[index] is { } id && (tested || !TestedIds.Contains(id))
            ? id
            : null;

    /// <summary>Whether <paramref name="id"/> is pinned to one of these rows, counting <see cref="TestedIds"/> only when
    /// <paramref name="tested"/>.</summary>
    public bool Pins(int id, bool tested) => ValueIds.Contains(id) && (tested || !TestedIds.Contains(id));

    /// <summary>The setting IDs in <see cref="ValueIds"/> whose value is an index into the game's display-mode list
    /// (<see cref="Core.Menus.DisplayMode"/>, #2464), said as the mode it picks; empty when none was given.</summary>
    public IReadOnlySet<int> DisplayModeIds { get; init; } = new HashSet<int>();

    /// <summary>The setting IDs in <see cref="ValueIds"/> said only while their speech is tested
    /// (<see cref="MenusFeature.SettingsValues"/>); empty when none was given.</summary>
    public IReadOnlySet<int> TestedIds { get; init; } = new HashSet<int>();

    // The IDs pinned for #1087: their On and Off, or other value words, aren't confirmed by ear yet.
    private static HashSet<int> Pinned1087 =>
        [0, 1, 2, 3, 5, 6, 10, 11, 12, 13, 14, 15, 16, 19, 20, 21, 23, 29, 35, 40, 41, 43, 47, 50];

    /// <summary>The choice the row at <paramref name="index"/> names for <paramref name="value"/>, or null when the row
    /// has no named choices or the value is outside them.</summary>
    public ValueName? Choice(int index, int value) =>
        index >= 0 && index < ValueChoices.Count && ValueChoices[index] is { } choices && value >= 0
            && value < choices.Count
            ? choices[value]
            : null;
}

/// <summary>One choice's name (#734): a message <paramref name="Label"/> the game's own text is read from, or fixed
/// <paramref name="Text"/> where no message is known. The label wins; the text is the fallback.</summary>
public sealed record ValueName(string? Label, string? Text = null);
