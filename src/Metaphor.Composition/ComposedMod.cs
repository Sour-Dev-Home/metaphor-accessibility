using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Features.Field;

namespace Metaphor.Composition;

/// <summary>What the composition hands back to the hook layer: the stores and event sources the hooks feed, and the
/// context whose ports the modules provided.</summary>
public sealed record ComposedMod
{
    /// <summary>What the message hooks report (#86).</summary>
    public required MessageEvents Events { get; init; }

    /// <summary>Each input a menu's cursor handled (#94).</summary>
    public required CursorEvents Cursors { get; init; }

    /// <summary>The menu screens (#211).</summary>
    public required MenuScreens Screens { get; init; }

    /// <summary>The messages the game fetches by serial (#584).</summary>
    public required MessageSerials Serials { get; init; }

    /// <summary>The last dialogue lines (#126).</summary>
    public required DialogueHistory History { get; init; }

    /// <summary>Which device the last input came from (#623).</summary>
    public required LastInputDevice LastDevice { get; init; }

    /// <summary>The game's tutorial table, once loaded (#118).</summary>
    public required TutorialTableSource Tutorials { get; init; }

    /// <summary>The field reads made over the composition's names.</summary>
    public required IFieldReads Field { get; init; }

    /// <summary>The context the modules registered into: its controls, holds, layouts and ports.</summary>
    public required FeatureContext Context { get; init; }

    /// <summary>The ports the hooks call into the modules through, recorded in dev mode (#1872).</summary>
    public required ModPorts Ports { get; init; }

    /// <summary>The speech timing log (#1462); it lives as long as the game.</summary>
    public SpeechTiming SpeechTiming { get; init; } = SpeechTiming.None;
}
