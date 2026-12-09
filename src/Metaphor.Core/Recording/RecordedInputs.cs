using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Recording;

/// <summary>Records each hook event the composition hears (#1872): the message events and the cursor's inputs. It
/// observes first, before the stores and features, so each event's entry comes before the reads its handling makes.
/// It never asks for serial fetches itself (<see cref="Listening"/>), so it adds no work to that hook.</summary>
public sealed class RecordedEvents(IRecorder recorder)
    : IMessageFileObserver, ILineRequestObserver, ILineShownObserver, IChoiceRequestObserver, ISelectRequestObserver,
        ISerialResolveObserver, ICursorObserver
{
    /// <summary>The names the entries carry, one per event, which a replay raises by.</summary>
    public const string Compiled = "Compiled";

    /// <inheritdoc cref="Compiled"/>
    public const string Requested = "Requested";

    /// <inheritdoc cref="Compiled"/>
    public const string Shown = "Shown";

    /// <inheritdoc cref="Compiled"/>
    public const string ChoiceOpened = "ChoiceOpened";

    /// <inheritdoc cref="Compiled"/>
    public const string SelectOpened = "SelectOpened";

    /// <inheritdoc cref="Compiled"/>
    public const string Resolved = "Resolved";

    /// <inheritdoc cref="Compiled"/>
    public const string Cursor = "Cursor";

    /// <summary>Joins <paramref name="events"/> and <paramref name="cursors"/> as their first observer.</summary>
    public static void Observe(IRecorder recorder, MessageEvents events, CursorEvents cursors)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(cursors);
        if (!recorder.IsOn)
        {
            return;
        }
        var observer = new RecordedEvents(recorder);
        events.ObserveFiles(observer);
        events.ObserveLines(observer);
        events.ObserveShownLines(observer);
        events.ObserveChoices(observer);
        events.ObserveSelects(observer);
        events.ObserveSerials(observer);
        cursors.Observe(observer);
    }

    /// <inheritdoc/>
    public bool Listening => false;

    /// <summary>A compiled file is kept for the whole recording, by its path.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        recorder.Note(RecordKind.File, Compiled, file, RecordJson.Args(file.Path));
    }

    /// <inheritdoc/>
    public void Observe(LineRequested line) => recorder.Note(RecordKind.Event, Requested, line);

    /// <inheritdoc/>
    public void Observe(LineShown line) => recorder.Note(RecordKind.Event, Shown, line);

    /// <inheritdoc/>
    public void Observe(ChoiceRequested choice) => recorder.Note(RecordKind.Event, ChoiceOpened, choice);

    /// <inheritdoc/>
    public void Observe(SelectRequested window) => recorder.Note(RecordKind.Event, SelectOpened, window);

    /// <inheritdoc/>
    public void Observe(SerialResolved resolve) => recorder.Note(RecordKind.Event, Resolved, resolve);

    /// <inheritdoc/>
    public void Observe(CursorInput input) => recorder.Note(RecordKind.Event, Cursor, input);
}

/// <summary>The game state the input frame reads on each input (#1872), through the read boundary like any other read.
/// </summary>
public sealed class RecordedGameInputState(IGameInputState inner, IReadBoundary boundary) : IGameInputState
{
    /// <inheritdoc/>
    public long? DialogueWindow() => boundary.Read("Input.DialogueWindow", null, inner.DialogueWindow);

    /// <inheritdoc/>
    public bool MenusOpen() => boundary.Read("Input.MenusOpen", null, inner.MenusOpen);
}
