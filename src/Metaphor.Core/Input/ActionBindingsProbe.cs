namespace Metaphor.Core.Input;

/// <summary>A dev-mode probe for #1229: each <c>&lt;PAD_ICON n&gt;</c> the mod cleans logs its number with the game's live action
/// bindings (<see cref="ActionBindings"/>), in full when they changed since the last line and as <c>same</c> otherwise.
/// Read beside a remap in Key Configuration and the glyph the tutorial then draws, it shows whether an icon number
/// follows an action's binding and which one. Any of the game's threads may call it.</summary>
public sealed class ActionBindingsProbe
{
    private readonly Func<IReadOnlyDictionary<int, ActionBinding>?> bindings;
    private readonly Action<string> write;
    private readonly Lock gate = new();
    private string? last;

    /// <param name="bindings">The live map, or null when it can't be read.</param>
    /// <param name="write">Writes one line to the dev-mode log.</param>
    public ActionBindingsProbe(Func<IReadOnlyDictionary<int, ActionBinding>?> bindings, Action<string> write)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(write);
        this.bindings = bindings;
        this.write = write;
    }

    /// <summary>Logs a <c>PAD_ICON</c> cleaned with <paramref name="icon"/>, its arguments.</summary>
    public void Seen(string icon)
    {
        var now = bindings() is { } map ? ActionBindings.ProbeLine(map) : "unreadable";
        string said;
        lock (gate)
        {
            said = now == last && now != "unreadable" ? "same" : now;
            last = now;
        }
        write($"pad-icon n={icon} bindings={said}");
    }
}
