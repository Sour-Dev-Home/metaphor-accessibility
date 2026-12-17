using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>Issue #2124: hands the cooking quantity step's dish, count and limit to
/// <see cref="HookServices.CookingQuantity"/> to be spoken after each press, and in dev mode logs them (the message log
/// is null without dev mode). <c>0xe667d0</c>, which <c>CookingNumberSelectChoice</c>'s event handler calls with
/// <c>rcx</c> the slot holding the choice and <c>rdx</c> the event, as the shop's quantity step does
/// (<see cref="ShopQuantityListener"/>); it steps the count and copies it to the shown one
/// (<see cref="CookingQuantity"/>). Our reading of game build 548ddc95… (Steam build 18330018) in
/// docs/findings/fourteen-unnamed-screens-static.md; live values <c>[NEEDS VERIFICATION]</c>. Observed after the
/// original, so the count is the stepped one. Only reads and logs: the loader's adapter guards Observe and calls the
/// original unchanged (rule 14); every argument is observed pointer-sized (rule 9).</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class CookingQuantityListener : IGameHook, IObserves4WithResult
{
    private readonly MessageLog? log;
    private readonly ICookingQuantityObserver? quantity;
    private readonly ClassNames names = new();

    public CookingQuantityListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        quantity = services.CookingQuantity;
    }

    public string SignatureName => "CookingCountStep";

    /// <summary>Observed after the step; <paramref name="first"/> holds the choice's address, the rest are passed on
    /// unread.</summary>
    public void Observe(nint first, nint second, nint third, nint fourth, nint result)
    {
        if ((log is null && quantity is null) || ModuleMemoryReader.ReadPointer(first) is not { } choice || choice == 0)
        {
            return;
        }
        var dish = ModuleMemoryReader.ReadInt32(choice + CookingQuantity.DishOffset);
        var count = ModuleMemoryReader.ReadInt32(choice + CookingQuantity.CountOffset);
        var most = ModuleMemoryReader.ReadInt32(choice + CookingQuantity.MostOffset);
        var type = names.Of(choice);
        log?.MenuNote(string.Create(CultureInfo.InvariantCulture,
            $"cooking quantity this=0x{choice:x} class={type ?? "?"} dish={Text(dish)} count={Text(count)} most={Text(most)}"));
        // Only the step's own fields are spoken: another class at this slot would mean a misread.
        if (CursorScreens.IdOf(type) == CursorScreenId.CookingQuantity)
        {
            quantity?.Stepped(dish ?? -1, count ?? -1, most ?? -1);
        }
    }

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";
}
