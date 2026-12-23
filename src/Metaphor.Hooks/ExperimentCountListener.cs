using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>Issue #2124: hands Special Experiments' how many to make (recipe, count and limit) to
/// <see cref="HookServices.ExperimentCount"/> to be spoken after each press, and in dev mode logs them (the message log
/// is null without dev mode). <c>0xe5aa90</c>, a whole <c>.ecode</c> function which
/// <c>AcademiaPurchaseNumSelectChoicePersona</c>'s event function jumps to with <c>rcx</c> the slot holding the choice
/// and <c>rdx</c> the event, as the cooking count's step is (<see cref="CookingQuantityListener"/>); it steps the shown
/// count. Our reading of game build 548ddc95… (Steam build 18330018) in
/// docs/findings/special-experiments-rows-and-recipes-static.md; live values <c>[NEEDS VERIFICATION]</c>. Observed after
/// the original, so the count is the stepped one. Only reads and logs: the loader's adapter guards Observe and calls the
/// original unchanged (rule 14); every argument is observed pointer-sized (rule 9).</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class ExperimentCountListener : IGameHook, IObserves4WithResult
{
    private readonly MessageLog? log;
    private readonly IExperimentCountObserver? made;
    private readonly ClassNames names = new();

    public ExperimentCountListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        made = services.ExperimentCount;
    }

    public string SignatureName => "ExperimentCountStep";

    /// <summary>Observed after the step; <paramref name="first"/> holds the choice's address, the rest are passed on
    /// unread.</summary>
    public void Observe(nint first, nint second, nint third, nint fourth, nint result)
    {
        if ((log is null && made is null) || ModuleMemoryReader.ReadPointer(first) is not { } choice || choice == 0)
        {
            return;
        }
        var recipe = ModuleMemoryReader.ReadInt32(choice + SpecialExperiments.CountRecipeOffset);
        var count = ModuleMemoryReader.ReadInt32(choice + SpecialExperiments.CountOffset);
        var most = ModuleMemoryReader.ReadInt32(choice + SpecialExperiments.MostOffset);
        var type = names.Of(choice);
        log?.MenuNote(string.Create(CultureInfo.InvariantCulture,
            $"experiment count this=0x{choice:x} class={type ?? "?"} recipe={Text(recipe)} count={Text(count)} most={Text(most)}"));
        // Only the step's own fields are spoken: another class at this slot would mean a misread.
        if (CursorScreens.IdOf(type) == CursorScreenId.ExperimentCount)
        {
            made?.Stepped(recipe ?? -1, count ?? -1, most ?? -1);
        }
    }

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";
}
