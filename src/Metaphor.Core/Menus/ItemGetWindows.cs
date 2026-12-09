namespace Metaphor.Core.Menus;

/// <summary>What the item window hook calls on <see cref="ItemGetWindows"/>: a port the recording decorates (#1872).
/// </summary>
public interface IItemGetWindows
{
    /// <inheritdoc cref="ItemGetWindows.Opened"/>
    void Opened();
}

/// <summary>A feature that hears the item-get window open (#542).</summary>
public interface IItemGetWindowObserver
{
    /// <summary>The item-get window (<c>UUIC_Common_EventItemGet</c>) was handed its items.</summary>
    void ItemWindowOpened();
}

/// <summary>Hands the item-get window's opens to the features that hear it (#542): a chest's, a scripted event's or a
/// won battle's items, opened through <c>EventItemGetOpen</c>, which fetches each item's name in the same millisecond
/// (docs/findings/item-get-banner-two-routes.md). Observers join on the start-up thread before any hook goes in; after
/// that it is only read, from any game thread.</summary>
public sealed class ItemGetWindows : IItemGetWindows
{
    private readonly List<IItemGetWindowObserver> observers = [];

    /// <summary>Adds an observer of the window's open.</summary>
    public void Observe(IItemGetWindowObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        observers.Add(observer);
    }

    /// <summary>The window opened: each observer hears it.</summary>
    public void Opened()
    {
        foreach (var observer in observers)
        {
            observer.ItemWindowOpened();
        }
    }
}
