using Metaphor.Core.Battle;

namespace Metaphor.Hooks;

/// <summary>The results screen's line fill (#1092), <c>0xb257b0</c>: <c>void (ResultLayout*, const rewards*)</c> in
/// <c>.ecode</c>, which the results setup <c>0xf1de90</c> reaches through <c>0xb24b10</c>'s tail call as it builds the
/// screen, before the player presses A. The record holds EXP, archetype EXP, money and MAG
/// (<see cref="BattleResultNumbers"/>) and the items shown (<see cref="BattleSpoils"/>), read before the original runs and handed to
/// <see cref="HookServices.BattleResults"/>. The function is whole in <c>.ecode</c>, with its own prologue, not a jump
/// stub into <c>.text1</c> (<c>--bytes 0xb257b0</c>). Our reading of the exe on build 548ddc95…, Steam build 18330018
/// (docs/findings/battle-results-screen-numbers-static.md); not yet heard in play. Only reads: the loader's adapter
/// guards Observe and calls the original unchanged (rule 14); the arguments are observed pointer-sized (rule 9).
/// </summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class BattleResultsHook : IGameHook, IObserves3
{
    private readonly IBattleResultsObserver? results;

    public BattleResultsHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        results = services.BattleResults;
    }

    public string SignatureName => "BattleResultLinesFill";

    /// <summary><paramref name="layout"/> and <paramref name="third"/> are passed on unread; <paramref name="record"/>
    /// is the rewards record.</summary>
    public void Observe(nint layout, nint record, nint third)
    {
        if (results is null || record == 0)
        {
            return;
        }
        // The record's items follow the four numbers (#166), in the same stack record, which runs on through its
        // member array to +0xb8 (docs/findings/battle-results-screen-spoils-static.md).
        var bytes = new byte[BattleSpoils.Length];
        if (ModuleMemoryReader.ReadBytes(record, bytes) && BattleResultNumbers.Read(bytes) is { } numbers)
        {
            results.Opened(numbers, BattleSpoils.Read(bytes));
        }
    }
}
