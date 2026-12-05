using System.Globalization;
using Metaphor.Core.Battle;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle;

/// <summary>Debug builds only (#1586): each battle for the field's trail, from what the battle features already hear.
/// The start wipe is a <c>battle</c> event, <c>ambush</c> for <see cref="BattleStartLine.AmbushAnimation"/> and
/// <c>not-ambush</c> for <see cref="BattleBeginsLine"/>'s two, with the wipe's number; what tells a first strike, a
/// noticed start or a Squad Battle apart isn't read, so it isn't logged. A new battle package's enemy list is an
/// <c>enemies</c> event naming each enemy's <c>Enemy.TBL</c> row (<see cref="IBattleUnits.TableId"/>, <c>?</c> when
/// unread). The results screen's numbers and items (<see cref="IBattleResultsObserver"/>) are a <c>results</c> event.
/// Speaks nothing; safe from any game thread.</summary>
public sealed class EncounterLog(PlaythroughEvents events, IBattleUnits? units, Func<int, string?> itemName)
    : ILayoutAnimationObserver, IBattleEnemyObserver, IBattleResultsObserver
{
    private readonly PlaythroughEvents events = events ?? throw new ArgumentNullException(nameof(events));
    private readonly Func<int, string?> itemName = itemName ?? throw new ArgumentNullException(nameof(itemName));
    private readonly Lock gate = new();
    private long lastPackage;

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleStartLine.Layout];

    /// <summary>A start wipe is a <c>battle</c> event.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout != BattleStartLine.Layout)
        {
            return;
        }
        var start = played.Animation switch
        {
            BattleStartLine.AmbushAnimation => "ambush",
            BattleBeginsLine.FirstAnimation or BattleBeginsLine.SecondAnimation => "not-ambush",
            _ => null,
        };
        if (start is not null)
        {
            events.Raise(new("battle", start,
                [new("wipe", played.Animation.ToString(CultureInfo.InvariantCulture))]));
        }
    }

    /// <summary>A package's first enemy list is an <c>enemies</c> event; later changes to it are not.</summary>
    public void Enemies(long package, IReadOnlyList<long> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        lock (gate)
        {
            if (package == lastPackage || records.Count == 0)
            {
                return;
            }
            lastPackage = package;
        }
        var rows = string.Join(",", records.Select(record =>
            units?.TableId(record)?.ToString(CultureInfo.InvariantCulture) ?? "?"));
        events.Raise(new("enemies", null, [
            new("count", records.Count.ToString(CultureInfo.InvariantCulture)), new("rows", rows)]));
    }

    /// <summary>The results screen's numbers and items are a <c>results</c> event.</summary>
    public void Opened(BattleResultNumbers numbers, IReadOnlyList<BattleSpoil>? spoils = null)
    {
        var items = string.Join("; ", (spoils ?? []).Select(spoil =>
            $"{itemName(spoil.ItemId) ?? "item " + spoil.ItemId.ToString(CultureInfo.InvariantCulture)} x{spoil.Count.ToString(CultureInfo.InvariantCulture)}"));
        events.Raise(new("results", null, [
            new("exp", numbers.Exp.ToString(CultureInfo.InvariantCulture)),
            new("archetypeExp", numbers.ArchetypeExp.ToString(CultureInfo.InvariantCulture)),
            new("money", numbers.Money.ToString(CultureInfo.InvariantCulture)),
            new("mag", numbers.Mag.ToString(CultureInfo.InvariantCulture)),
            new("items", items)]));
    }
}
